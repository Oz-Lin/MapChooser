using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using MapChooser.Helpers;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Menu;

public class EndOfMapVoteMenu
{
	private readonly ISwiftlyCore _core;

	private readonly MapCooldown _mapCooldown;

	public EndOfMapVoteMenu(ISwiftlyCore core, MapCooldown mapCooldown)
	{
		_core = core;
		_mapCooldown = mapCooldown;
	}

	public IMenu Build(IPlayer player, List<string> mapsInVote, Action<IPlayer, string> onVote, bool disableExit = false)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu(disableExit ? "mapchooser.eof-vote.locked" : "mapchooser.eof-vote");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.vote.title"] ?? "Vote for the next map:")
		{
			Overflow = MenuTextOverflow.None
		});
		if (disableExit)
		{
			menuBuilder.WithAction(MenuActions.Close.Name, MenuKey.None);
		}
		foreach (string map in mapsInVote)
		{
			string text = map;
			bool flag = map == "map_chooser.extend_option";
			if (flag)
			{
				text = playerLocalizer["map_chooser.extend_option"];
			}
			Func<MenuActionContext, ValueTask> onSelect = delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					onVote(ctx.Player, map);
				});
				return ValueTask.CompletedTask;
			};
			ButtonComponent buttonComponent = new ButtonComponent(text, onSelect)
			{
				Tag = map
			};
			buttonComponent.Style = buttonComponent.Style.WithColor(flag ? "#FFA500" : "#90EE90");
			buttonComponent.Enabled = flag || !_mapCooldown.IsMapInCooldown(map);
			menuBuilder.Add(buttonComponent);
		}
		IMenu menu = menuBuilder.Build().WithDefaultOption();
		menu.Tag = "EofVoteMenu";
		return menu;
	}
}
