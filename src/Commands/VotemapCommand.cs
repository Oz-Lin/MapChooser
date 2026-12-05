using System;
using System.Collections.Generic;
using System.Linq;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Menu;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class VotemapCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly MapCooldown _mapCooldown;

	private readonly ChangeMapManager _changeMapManager;

	private readonly MapChooserConfig _config;

	private readonly Dictionary<string, VoteManager> _mapVotes = new Dictionary<string, VoteManager>();

	private bool VotingBusy
	{
		get
		{
			if (!_state.ExtensionVoteHappening && !_state.EofVoteHappening && !_state.MapChangeScheduled && !_state.MapSwitchInFlight)
			{
				return _state.MatchEnded;
			}
			return true;
		}
	}

	public VotemapCommand(ISwiftlyCore core, PluginState state, MapLister mapLister, MapCooldown mapCooldown, ChangeMapManager changeMapManager, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_mapCooldown = mapCooldown;
		_changeMapManager = changeMapManager;
		_config = config;
	}

	public void Execute(ICommandContext context)
	{
		if (!_config.Votemap.Enabled || !context.IsSentByPlayer)
		{
			return;
		}
		if (VotingBusy)
		{
			context.Reply(_core.Localizer["map_chooser.extension.busy"]);
			return;
		}
		IPlayer sender = context.Sender;
		if (!_config.AllowSpectatorsToVote)
		{
			CCSPlayerController controller = sender.Controller;
			if (((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) == 1)
			{
				ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
				sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.spectator"]);
				return;
			}
		}
		if (_config.Votemap.MinPlayers > 0 && _core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient) < _config.Votemap.MinPlayers)
		{
			ILocalizer playerLocalizer2 = _core.Translation.GetPlayerLocalizer(sender);
			sender.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.general.validation.min_players", new object[1] { _config.Votemap.MinPlayers }]);
			return;
		}
		string text = ((context.Args.Length != 0) ? context.Args[0] : null);
		if (string.IsNullOrEmpty(text))
		{
			OpenVotemapMenu(sender);
		}
		else
		{
			HandleVotemap(sender, text);
		}
	}

	private void OpenVotemapMenu(IPlayer player)
	{
		new VotemapMenu(_core, _mapLister, _mapCooldown).Show(player, HandleVotemap);
	}

	private void HandleVotemap(IPlayer player, string mapName)
	{
		if (!_config.Votemap.Enabled || !player.IsValid || player.IsFakeClient || VotingBusy)
		{
			return;
		}
		if (!_config.AllowSpectatorsToVote)
		{
			CCSPlayerController controller = player.Controller;
			if (((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) == 1)
			{
				ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
				player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.spectator"]);
				return;
			}
		}
		ILocalizer playerLocalizer2 = _core.Translation.GetPlayerLocalizer(player);
		string value = _core.ConVar.FindAsString("mapname")?.ValueAsString;
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Contains(mapName, StringComparison.OrdinalIgnoreCase) || (m.Id != null && m.Id.Equals(mapName, StringComparison.OrdinalIgnoreCase)));
		if (map == null)
		{
			player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.nominate.not_found", new object[1] { mapName }]);
			return;
		}
		if (!string.IsNullOrEmpty(value) && map.Id != null && map.Id.Equals(value, StringComparison.OrdinalIgnoreCase))
		{
			player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.nominate.current_map"]);
			return;
		}
		if (_mapCooldown.IsMapInCooldown(map))
		{
			player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.votemap.cooldown", new object[1] { map.Name }]);
			return;
		}
		int playerCount = _core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient);
		if (!map.IsValidForPlayerCount(playerCount))
		{
			player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.general.validation.player_count", new object[1] { map.Name }]);
			return;
		}
		if (!_mapVotes.ContainsKey(map.Name))
		{
			_mapVotes[map.Name] = new VoteManager(_config.Votemap.VotePercentage);
		}
		VoteManager voteManager = _mapVotes[map.Name];
		if (voteManager.AddVote(player.Slot))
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
			int requiredVotes = voteManager.GetRequiredVotes(count);
			if (_config.AnnounceVotes)
			{
				_core.PlayerManager.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.votemap.voted", new object[4]
				{
					player.Controller?.PlayerName ?? "Unknown",
					map.Name,
					voteManager.VoteCount,
					requiredVotes
				}]);
			}
			if (voteManager.HasReached(count))
			{
				_mapVotes.Clear();
				_changeMapManager.ScheduleMapChange(map.Name, _config.Votemap.ChangeMapImmediately);
			}
		}
		else
		{
			player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.votemap.already_voted", new object[1] { map.Name }]);
		}
	}

	public void Clear()
	{
		_mapVotes.Clear();
	}

	public void RemovePlayer(int slot)
	{
		foreach (VoteManager value in _mapVotes.Values)
		{
			value.RemoveVote(slot);
		}
	}
}
