using System;
using System.Threading.Tasks;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Menu;

public class SetNextMapMenu
{
	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	public SetNextMapMenu(ISwiftlyCore core, MapLister mapLister)
	{
		_core = core;
		_mapLister = mapLister;
	}

	public IMenu Build(IPlayer player, Action<IPlayer, string> onSelect)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		string value = _core.ConVar.FindAsString("mapname")?.ValueAsString;
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.set-next-map");
		string title = "Set Next Map:";
		try
		{
			title = playerLocalizer["map_chooser.setnextmap.title"] ?? "Set Next Map:";
		}
		catch
		{
		}
		menuBuilder.AddHeader(new TitleComponent(title)
		{
			Overflow = MenuTextOverflow.None
		});
		foreach (Map map in _mapLister.Maps)
		{
			if (!string.IsNullOrEmpty(value) && map.Name.Equals(value, StringComparison.OrdinalIgnoreCase))
			{
				continue;
			}
			ButtonComponent buttonComponent = new ButtonComponent(map.Name, delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					onSelect(ctx.Player, map.Name);
					ctx.Session.Dismiss();
				});
				return ValueTask.CompletedTask;
			});
			buttonComponent.Style = buttonComponent.Style.WithColor("#90EE90");
			buttonComponent.Tag = map.Name;
			menuBuilder.Add(buttonComponent);
		}
		return menuBuilder.Build().WithDefaultOption();
	}
}
