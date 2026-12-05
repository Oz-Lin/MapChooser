using System.Collections.Generic;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Commands;

public class MapListCommand
{
	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	private readonly MapCooldown _mapCooldown;

	public MapListCommand(ISwiftlyCore core, MapLister mapLister, MapCooldown mapCooldown)
	{
		_core = core;
		_mapLister = mapLister;
		_mapCooldown = mapCooldown;
	}

	public void Execute(ICommandContext context)
	{
		if (!context.IsSentByPlayer)
		{
			return;
		}
		IPlayer sender = context.Sender;
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(sender);
		IReadOnlyList<Map> maps = _mapLister.Maps;
		if (maps.Count == 0)
		{
			sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.maplist.empty"]);
			return;
		}
		sender.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.maplist.check_console"]);
		sender.SendConsole(playerLocalizer["map_chooser.maplist.header", new object[1] { maps.Count }]);
		for (int i = 0; i < maps.Count; i++)
		{
			Map map = maps[i];
			string text = (_mapCooldown.IsMapInCooldown(map) ? playerLocalizer["map_chooser.maplist.status_cooldown"] : playerLocalizer["map_chooser.maplist.status_available"]);
			sender.SendConsole(playerLocalizer["map_chooser.maplist.entry", new object[3]
			{
				i + 1,
				map.Name,
				text
			}]);
		}
		sender.SendConsole(playerLocalizer["map_chooser.maplist.footer"]);
	}
}
