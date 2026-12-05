using System;
using System.Linq;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using Ozlin.MapChooser.Notice;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class RtvCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly VoteManager _voteManager;

	private readonly EndOfMapVoteManager _eofManager;

	private readonly MapChooserConfig _config;

	public RtvCommand(ISwiftlyCore core, PluginState state, VoteManager voteManager, EndOfMapVoteManager eofManager, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_voteManager = voteManager;
		_eofManager = eofManager;
		_config = config;
	}

	public void Execute(ICommandContext context)
	{
		if (!_config.Rtv.Enabled || !context.IsSentByPlayer)
		{
			return;
		}
		IPlayer sender = context.Sender;
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
		if (_state.ExtensionVoteHappening)
		{
			sender.SendChat(playerLocalizer["map_chooser.extension.busy"]);
			return;
		}
		if (_state.WarmupRunning && !_config.Rtv.EnabledInWarmup)
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.warmup"]);
			return;
		}
		if (_config.Rtv.MinPlayers > 0 && _core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient) < _config.Rtv.MinPlayers)
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.min_players", new object[1] { _config.Rtv.MinPlayers }]);
			return;
		}
		if (_config.Rtv.MinRounds > 0)
		{
			int num;
			try
			{
				num = _core.Game.MatchData.TerroristScoreTotal + _core.Game.MatchData.CTScoreTotal;
			}
			catch (InvalidOperationException exception)
			{
				_core.Logger.LogWarning(exception, "GameRules not available in RtvCommand - skipping MinRounds check");
				num = _config.Rtv.MinRounds;
			}
			if (num < _config.Rtv.MinRounds)
			{
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.min_rounds", new object[1] { _config.Rtv.MinRounds - num }]);
				return;
			}
		}
		if (!_config.AllowSpectatorsToVote)
		{
			CCSPlayerController controller = sender.Controller;
			if (((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) == 1)
			{
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.spectator"]);
				return;
			}
		}
		if (OzlinRtvAlreadyScheduled(_state, this))
		{
			WorkshopNotice.SendScheduled(sender, playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.rtv.change_scheduled"], _eofManager.OzlinGetChangeMapManager().OzlinGetScheduledMapName());
			return;
		}
		if (_state.EofVoteHappening)
		{
			if (!_eofManager.HasPlayerVoted(sender.Slot))
			{
				_eofManager.OpenVoteMenu(sender);
			}
			else
			{
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.rtv.already_voted"]);
			}
			return;
		}
		if (_state.RtvCooldownEndTime.HasValue)
		{
			double totalSeconds = (_state.RtvCooldownEndTime.Value - DateTime.Now).TotalSeconds;
			if (totalSeconds > 0.0)
			{
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.rtv.cooldown", new object[1] { (int)totalSeconds }]);
				return;
			}
			_state.RtvCooldownEndTime = null;
		}
		if (_voteManager.AddVote(sender.Slot))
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
			int requiredVotes = _voteManager.GetRequiredVotes(count, _config.Rtv.VotePercentage);
			if (_config.AnnounceVotes)
			{
				OzlinAnnounceVotePerRecipient(_core, new object[3]
				{
					sender.Controller?.PlayerName ?? "Unknown",
					_voteManager.VoteCount,
					requiredVotes
				});
			}
			if (_voteManager.HasReached(count, _config.Rtv.VotePercentage))
			{
				OzlinRtvDispatch(_eofManager, _config.Rtv.VoteDuration, _config.Rtv.MapsToShow, _config.Rtv.ChangeMapImmediately, true, null, this);
			}
		}
		else
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.rtv.already_voted"]);
		}
	}

	private static void OzlinAnnounceVotePerRecipient(ISwiftlyCore core, object[] voteArguments)
	{
		IPlayer[] array = core.PlayerManager.GetAllPlayers().ToArray();
		foreach (IPlayer player in array)
		{
			if (player.IsValid && !player.IsFakeClient)
			{
				ILocalizer playerLocalizer = core.Translation.GetPlayerLocalizer(player);
				player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.rtv.voted", voteArguments]);
			}
		}
	}

	internal static bool OzlinRtvConfirmationPending(PluginState P_0, RtvCommand P_1)
	{
		if (P_1._config.Rtv.TwoStage && P_0.MapChangeScheduled && P_0.IsRtv && !P_0.MatchEnded && !P_0.MapSwitchInFlight && !P_0.EofVoteHappening)
		{
			return !string.IsNullOrWhiteSpace(P_0.NextMap);
		}
		return false;
	}

	internal static bool OzlinRtvAlreadyScheduled(PluginState P_0, RtvCommand P_1)
	{
		if (!P_0.MapSwitchInFlight)
		{
			bool num = P_0.MapChangeScheduled;
			if (num)
			{
				num = !OzlinRtvConfirmationPending(P_0, P_1);
			}
			return num;
		}
		return true;
	}

	internal static void OzlinRtvDispatch(EndOfMapVoteManager P_0, int P_1, int P_2, bool P_3, bool P_4, string P_5, RtvCommand P_6)
	{
		if (OzlinRtvConfirmationPending(P_6._state, P_6))
		{
			P_6._voteManager.Clear();
			P_0.OzlinGetChangeMapManager().ChangeMap();
		}
		else
		{
			P_0.StartVote(P_1, P_2, P_3 & !P_6._config.Rtv.TwoStage, P_4, P_5);
		}
	}
}
