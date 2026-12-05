using System;
using System.Collections.Generic;
using System.Linq;
using MapChooser.Contract;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Menu;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class NominateCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly MapCooldown _mapCooldown;

	private readonly MapChooserConfig _config;

	private readonly MapChooserMenus _menus;

	public NominateCommand(ISwiftlyCore core, PluginState state, MapLister mapLister, MapCooldown mapCooldown, MapChooserConfig config, MapChooserMenus menus)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_mapCooldown = mapCooldown;
		_config = config;
		_menus = menus;
	}

	public void Execute(ICommandContext context)
	{
		if (!context.IsSentByPlayer)
		{
			return;
		}
		IPlayer sender = context.Sender;
		if (CanNominate(sender))
		{
			string text = ((context.Args.Length != 0) ? context.Args[0] : null);
			if (string.IsNullOrEmpty(text))
			{
				_menus.Open(sender, BuildPage(sender));
			}
			else
			{
				OzlinHandleNominationQuery(sender, text);
			}
		}
	}

	public IMenu? BuildMenu(IPlayer player)
	{
		if (!CanNominate(player))
		{
			return null;
		}
		return BuildPage(player);
	}

	private IMenu BuildPage(IPlayer player)
	{
		return new NominateMenu(_core, _mapLister, _mapCooldown).Build(player, HandleNomination);
	}

	private bool CanNominate(IPlayer player)
	{
		if (!_config.Rtv.NominationEnabled)
		{
			return false;
		}
		if (_state.WarmupRunning)
		{
			ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
			player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.warmup"]);
			return false;
		}
		if (!_config.AllowSpectatorsToVote)
		{
			CCSPlayerController controller = player.Controller;
			if (((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) == 1)
			{
				ILocalizer playerLocalizer2 = _core.Translation.GetPlayerLocalizer(player);
				player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.general.validation.spectator"]);
				return false;
			}
		}
		return true;
	}

	private void HandleNomination(IPlayer player, string mapName)
	{
		if (!CanNominate(player))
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
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(mapName, StringComparison.OrdinalIgnoreCase) || (m.Id != null && m.Id.Equals(mapName, StringComparison.OrdinalIgnoreCase)));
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
		_state.Nominate(player.Slot, map.Name);
		_core.PlayerManager.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.nominate.success", new object[2]
		{
			player.Controller?.PlayerName ?? "Unknown",
			map.Name
		}]);
	}

	public List<string> GetNominations()
	{
		return _state.Nominations.Values.Distinct().ToList();
	}

	public void Clear()
	{
		_state.ClearNominations();
	}

	private static void OzlinSearchNomination(ISwiftlyCore core, MapLister lister, MapCooldown cooldown, MapChooserMenus menus, IPlayer player, string input, Action<IPlayer, string> nominate)
	{
		string text = input.Trim();
		core.TryGetEngineSnapshot(out string mapName, out string workshopId, out float _);
		int humans = MapAvailability.CountHumans(core);
		List<Map> list = new List<Map>();
		List<Map> list2 = new List<Map>();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (Map map in lister.Maps)
		{
			if (text.Equals(map.Name, StringComparison.OrdinalIgnoreCase) || text.Equals(map.Id, StringComparison.OrdinalIgnoreCase))
			{
				if (MapAvailability.IsCurrentMap(map, mapName, workshopId))
				{
					ILocalizer playerLocalizer = core.Translation.GetPlayerLocalizer(player);
					player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.nominate.current_map"]);
				}
				else
				{
					nominate(player, map.Name);
				}
				return;
			}
			if (text.Length != 0 && map.Name.Contains(text, StringComparison.OrdinalIgnoreCase) && MapAvailability.Of(map, mapName, workshopId, cooldown, humans) == MapChooserAvailability.Available && hashSet.Add(map.Name))
			{
				(map.Name.StartsWith(text, StringComparison.OrdinalIgnoreCase) ? list : list2).Add(map);
			}
		}
		list.AddRange(list2);
		if (list.Count == 1)
		{
			nominate(player, list[0].Name);
		}
		else if (list.Count > 1)
		{
			MapLister mapLister = new MapLister();
			mapLister.UpdateMaps(list);
			menus.Open(player, new NominateMenu(core, mapLister, cooldown).Build(player, nominate));
		}
		else
		{
			ILocalizer playerLocalizer2 = core.Translation.GetPlayerLocalizer(player);
			player.SendChat(playerLocalizer2["map_chooser.prefix"] + " " + playerLocalizer2["map_chooser.nominate.not_found", new object[1] { text }]);
		}
	}

	private void OzlinHandleNominationQuery(IPlayer player, string mapName)
	{
		OzlinSearchNomination(_core, _mapLister, _mapCooldown, _menus, player, mapName, HandleNomination);
	}
}
