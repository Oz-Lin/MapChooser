using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Menu;

public class CycleMenu
{
	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	private readonly MapCycleManager _cycleManager;

	private readonly MapChooserConfig _config;

	public CycleMenu(ISwiftlyCore core, MapLister mapLister, MapCycleManager cycleManager, MapChooserConfig config)
	{
		_core = core;
		_mapLister = mapLister;
		_cycleManager = cycleManager;
		_config = config;
	}

	public IMenu Build(IPlayer player)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		IReadOnlyList<Map> maps = _mapLister.Maps;
		string value = _core.Engine?.GlobalVars.MapName.ToString() ?? "";
		string value2 = _core.Engine?.WorkshopId ?? "";
		string key = (_config.Cycle.RandomOrder ? "map_chooser.cycle.mode_random" : "map_chooser.cycle.mode_sequential");
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.cycle");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.cycle.menu_title"] + " — " + playerLocalizer[key])
		{
			Overflow = MenuTextOverflow.None
		});
		if (maps.Count == 0)
		{
			ButtonComponent component = new ButtonComponent(playerLocalizer["map_chooser.cycle.no_maps"]);
			menuBuilder.Add(component);
		}
		else
		{
			for (int i = 0; i < maps.Count; i++)
			{
				Map map = maps[i];
				bool flag = map.Name.Equals(value, StringComparison.OrdinalIgnoreCase) || (!string.IsNullOrEmpty(map.Id) && map.Id.Equals(value, StringComparison.OrdinalIgnoreCase)) || (!string.IsNullOrEmpty(map.Id) && !string.IsNullOrEmpty(value2) && map.Id.Equals(value2, StringComparison.OrdinalIgnoreCase));
				bool flag2 = !_config.Cycle.RandomOrder && i == (_cycleManager.CycleIndex + 1) % maps.Count;
				string text = $"{i + 1}. {map.Name}";
				if (flag)
				{
					text += " ◄";
				}
				else if (flag2)
				{
					text += " →";
				}
				Map mapCapture = map;
				ButtonComponent buttonComponent = new ButtonComponent(text, delegate(MenuActionContext ctx)
				{
					IMenu listParent = ctx.Menu.Parent;
					_core.Scheduler.NextTick(delegate
					{
						ShowMapActions(ctx.Player, mapCapture, listParent);
					});
					return ValueTask.CompletedTask;
				});
				buttonComponent.Style = buttonComponent.Style.WithColor(flag ? "#FFFF00" : (flag2 ? "#90EE90" : "#FFFFFF"));
				buttonComponent.Tag = map.Name;
				menuBuilder.Add(buttonComponent);
			}
		}
		return menuBuilder.Build();
	}

	private void ShowList(IPlayer player, IMenu? parent)
	{
		IMenu menu = Build(player);
		menu.Parent = parent;
		menu.Open(player);
	}

	private void ShowMapActions(IPlayer player, Map map, IMenu? listParent)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		IReadOnlyList<Map> maps = _mapLister.Maps;
		int num = maps.ToList().FindIndex((Map m) => m.Name.Equals(map.Name, StringComparison.OrdinalIgnoreCase));
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.cycle-map-actions");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.cycle.actions_title", new object[1] { map.Name }])
		{
			Overflow = MenuTextOverflow.None
		});
		if (num > 0)
		{
			ButtonComponent buttonComponent = new ButtonComponent(playerLocalizer["map_chooser.cycle.action_move_up"], delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					_cycleManager.MoveMapUp(map.Name);
					ShowList(ctx.Player, listParent);
				});
				return ValueTask.CompletedTask;
			});
			buttonComponent.Style = buttonComponent.Style.WithColor("#ADD8E6");
			menuBuilder.Add(buttonComponent);
		}
		if (num >= 0 && num < maps.Count - 1)
		{
			ButtonComponent buttonComponent2 = new ButtonComponent(playerLocalizer["map_chooser.cycle.action_move_down"], delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					_cycleManager.MoveMapDown(map.Name);
					ShowList(ctx.Player, listParent);
				});
				return ValueTask.CompletedTask;
			});
			buttonComponent2.Style = buttonComponent2.Style.WithColor("#ADD8E6");
			menuBuilder.Add(buttonComponent2);
		}
		ButtonComponent buttonComponent3 = new ButtonComponent(playerLocalizer["map_chooser.cycle.action_remove"], delegate(MenuActionContext ctx)
		{
			_core.Scheduler.NextTick(delegate
			{
				ShowRemoveConfirm(ctx.Player, map, listParent);
			});
			return ValueTask.CompletedTask;
		});
		buttonComponent3.Style = buttonComponent3.Style.WithColor("#FF0000");
		menuBuilder.Add(buttonComponent3);
		ButtonComponent buttonComponent4 = new ButtonComponent(playerLocalizer["map_chooser.cycle.action_back"], delegate(MenuActionContext ctx)
		{
			_core.Scheduler.NextTick(delegate
			{
				ShowList(ctx.Player, listParent);
			});
			return ValueTask.CompletedTask;
		});
		buttonComponent4.Style = buttonComponent4.Style.WithColor("#808080");
		menuBuilder.Add(buttonComponent4);
		menuBuilder.Build().Open(player);
	}

	private void ShowRemoveConfirm(IPlayer player, Map map, IMenu? listParent)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.cycle-remove-confirm");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.cycle.remove_confirm_title", new object[1] { map.Name }])
		{
			Overflow = MenuTextOverflow.None
		});
		ButtonComponent buttonComponent = new ButtonComponent(playerLocalizer["map_chooser.cycle.remove_confirm_yes"], delegate(MenuActionContext ctx)
		{
			_core.Scheduler.NextTick(delegate
			{
				ctx.Session.Close();
				if (_cycleManager.RemoveMap(map.Name))
				{
					_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.cycle.map_removed", new object[1] { map.Name }]);
				}
			});
			return ValueTask.CompletedTask;
		});
		buttonComponent.Style = buttonComponent.Style.WithColor("#FF0000");
		ButtonComponent buttonComponent2 = new ButtonComponent(playerLocalizer["map_chooser.cycle.remove_cancel"], delegate(MenuActionContext ctx)
		{
			_core.Scheduler.NextTick(delegate
			{
				ShowList(ctx.Player, listParent);
			});
			return ValueTask.CompletedTask;
		});
		buttonComponent2.Style = buttonComponent2.Style.WithColor("#90EE90");
		menuBuilder.Add(buttonComponent);
		menuBuilder.Add(buttonComponent2);
		menuBuilder.Build().Open(player);
	}
}
