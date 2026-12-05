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

public class AdminChangeMapMenu
{
	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	public AdminChangeMapMenu(ISwiftlyCore core, MapLister mapLister)
	{
		_core = core;
		_mapLister = mapLister;
	}

	public IMenu Build(IPlayer player, Action<IPlayer, string> onChangeMap)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.admin-change-map");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.change_map.title"] ?? "Change map to:")
		{
			Overflow = MenuTextOverflow.None
		});
		foreach (Map map in _mapLister.Maps)
		{
			ButtonComponent buttonComponent = new ButtonComponent(map.Name, delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					onChangeMap(ctx.Player, map.Name);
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
