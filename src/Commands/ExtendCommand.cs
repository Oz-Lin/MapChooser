using System;
using System.Linq;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class ExtendCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly VoteManager _voteManager;

	private readonly ExtendManager _extendManager;

	private readonly MapChooserConfig _config;

	public ExtendCommand(ISwiftlyCore core, PluginState state, VoteManager voteManager, ExtendManager extendManager, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_voteManager = voteManager;
		_extendManager = extendManager;
		_config = config;
	}

	public void Execute(ICommandContext context)
	{
		if (!_config.ExtendMap.Enabled || !context.IsSentByPlayer)
		{
			return;
		}
		IPlayer sender = context.Sender;
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
		if (!sender.IsValid || sender.IsFakeClient)
		{
			return;
		}
		if (_state.ExtensionVoteHappening || _state.EofVoteHappening || _state.MapChangeScheduled || _state.MapSwitchInFlight || _state.MatchEnded)
		{
			sender.SendChat(playerLocalizer["map_chooser.extension.busy"]);
			return;
		}
		if (_state.WarmupRunning && !_config.ExtendMap.EnabledInWarmup)
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.warmup"]);
			return;
		}
		if (_config.ExtendMap.MinPlayers > 0 && _core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient) < _config.ExtendMap.MinPlayers)
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.min_players", new object[1] { _config.ExtendMap.MinPlayers }]);
			return;
		}
		if (_config.ExtendMap.MinRounds > 0)
		{
			int num;
			try
			{
				num = _core.Game.MatchData.TerroristScoreTotal + _core.Game.MatchData.CTScoreTotal;
			}
			catch (InvalidOperationException exception)
			{
				_core.Logger.LogWarning(exception, "GameRules not available in ExtendCommand - rejecting extension");
				return;
			}
			if (num < _config.ExtendMap.MinRounds)
			{
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.min_rounds", new object[1] { _config.ExtendMap.MinRounds - num }]);
				return;
			}
		}
		if (!_extendManager.HasQuota(ExtensionQuota.Regular))
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.extend.no_extends_left"]);
			return;
		}
		if (!_config.AllowSpectatorsToVote)
		{
			CCSPlayerController controller = sender.Controller;
			if (!(((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) > 1))
			{
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.spectator"]);
				return;
			}
		}
		int votePercentage = _config.ExtendMap.VotePercentage;
		bool flag = ((votePercentage < 1 || votePercentage > 100) ? true : false);
		if (flag || !_extendManager.CanExtend(_config.ExtendMap.ExtendTimeStep, _config.ExtendMap.ExtendRoundStep, _config.ExtendMap.RoundBased))
		{
			sender.SendChat(playerLocalizer["map_chooser.extension.unavailable"]);
		}
		else if (_voteManager.AddVote(sender.Slot))
		{
			int count = _core.PlayerManager.GetAllPlayers().Where(delegate(IPlayer p)
			{
				if (p.IsValid && !p.IsFakeClient)
				{
					if (!_config.AllowSpectatorsToVote)
					{
						CCSPlayerController controller2 = p.Controller;
						return ((controller2 != null) ? new byte?(controller2.TeamNum) : ((byte?)null)) > 1;
					}
					return true;
				}
				return false;
			}).ToList()
				.Count;
			int requiredVotes = _voteManager.GetRequiredVotes(count, _config.ExtendMap.VotePercentage);
			_core.PlayerManager.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.extend.voted", new object[3]
			{
				sender.Controller?.PlayerName ?? "Unknown",
				_voteManager.VoteCount,
				requiredVotes
			}]);
			if (_voteManager.HasReached(count, _config.ExtendMap.VotePercentage))
			{
				_voteManager.Clear();
				_extendManager.ExtendMap(_config.ExtendMap.ExtendTimeStep, _config.ExtendMap.ExtendRoundStep, _config.ExtendMap.RoundBased);
			}
		}
		else
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.extend.already_voted"]);
		}
	}
}
