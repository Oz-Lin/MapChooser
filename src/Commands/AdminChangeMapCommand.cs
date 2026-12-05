using System;
using System.Linq;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Menu;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class AdminChangeMapCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly ChangeMapManager _changeMapManager;

	private readonly MapChooserMenus _menus;

	public AdminChangeMapCommand(ISwiftlyCore core, PluginState state, MapLister mapLister, ChangeMapManager changeMapManager, MapChooserMenus menus)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_changeMapManager = changeMapManager;
		_menus = menus;
	}

	public void Execute(ICommandContext context)
	{
		IPlayer sender = context.Sender;
		string map = ((context.Args.Length != 0) ? string.Join(" ", context.Args) : null);
		if (string.IsNullOrEmpty(map))
		{
			if (!context.IsSentByPlayer)
			{
				context.Reply("This command can only be used by players.");
			}
			else
			{
				_menus.Open(sender, BuildMenu(sender));
			}
			return;
		}
		Map map2 = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Contains(map, StringComparison.OrdinalIgnoreCase) || (m.Id != null && m.Id.Equals(map, StringComparison.OrdinalIgnoreCase)));
		if (!context.IsSentByPlayer)
		{
			if (map2 == null)
			{
				context.Reply("Map not found: " + map);
				return;
			}
			_state.NextMap = map2.Name;
			_changeMapManager.ChangeMap();
			context.Reply("Changing map to " + map2.Name + "...");
			return;
		}
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
		if (map2 == null)
		{
			context.Reply(playerLocalizer["map_chooser.change_map.not_found", new object[1] { map }]);
		}
		else
		{
			_state.NextMap = map2.Name;
			_changeMapManager.ChangeMap();
		}
	}

	public IMenu BuildMenu(IPlayer player)
	{
		return new AdminChangeMapMenu(_core, _mapLister).Build(player, HandleChangeMap);
	}

	private void HandleChangeMap(IPlayer player, string mapName)
	{
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(mapName, StringComparison.OrdinalIgnoreCase) || (m.Id != null && m.Id.Equals(mapName, StringComparison.OrdinalIgnoreCase)));
		if (map == null)
		{
			ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
			player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.general.validation.map_not_found"]);
		}
		else
		{
			_state.NextMap = map.Name;
			_changeMapManager.ChangeMap();
		}
	}
}
