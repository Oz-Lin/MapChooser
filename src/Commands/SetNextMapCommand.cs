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

namespace MapChooser.Commands;

public class SetNextMapCommand
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly ChangeMapManager _changeMapManager;

	private readonly MapChooserMenus _menus;

	public SetNextMapCommand(ISwiftlyCore core, PluginState state, MapLister mapLister, ChangeMapManager changeMapManager, MapChooserMenus menus)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_changeMapManager = changeMapManager;
		_menus = menus;
	}

	public void Execute(ICommandContext context)
	{
		string mapNameArg = ((context.Args.Length != 0) ? context.Args[0] : null);
		if (context.IsSentByPlayer)
		{
			IPlayer sender = context.Sender;
			if (string.IsNullOrEmpty(mapNameArg))
			{
				_menus.Open(sender, BuildMenu(sender));
				return;
			}
		}
		else if (string.IsNullOrEmpty(mapNameArg))
		{
			context.Reply("Usage: setnextmap <mapname>");
			return;
		}
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(mapNameArg, StringComparison.OrdinalIgnoreCase));
		if (map == null)
		{
			map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Contains(mapNameArg, StringComparison.OrdinalIgnoreCase));
		}
		if (map == null)
		{
			string text = _core.Localizer["map_chooser.nominate.not_found", new object[1] { mapNameArg }] ?? ("Map '" + mapNameArg + "' not found.");
			if (context.IsSentByPlayer)
			{
				context.Sender.SendChat(_core.Localizer["map_chooser.prefix"] + " " + text);
			}
			else
			{
				context.Reply(text);
			}
		}
		else
		{
			_changeMapManager.ScheduleMapChange(map.Name);
		}
	}

	public IMenu BuildMenu(IPlayer player)
	{
		return new SetNextMapMenu(_core, _mapLister).Build(player, delegate(IPlayer p, string selectedMap)
		{
			_changeMapManager.ScheduleMapChange(selectedMap);
		});
	}
}
