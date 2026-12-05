using System;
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

public class VotemapMenu
{
	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	private readonly MapCooldown _mapCooldown;

	public VotemapMenu(ISwiftlyCore core, MapLister mapLister, MapCooldown mapCooldown)
	{
		_core = core;
		_mapLister = mapLister;
		_mapCooldown = mapCooldown;
	}

	public void Show(IPlayer player, Action<IPlayer, string> onVote)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		string value = _core.ConVar.FindAsString("mapname")?.ValueAsString;
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.votemap");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.votemap.title"] ?? "Vote for the next map:")
		{
			Overflow = MenuTextOverflow.None
		});
		int playerCount = _core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient);
		foreach (Map map in _mapLister.Maps)
		{
			if ((!string.IsNullOrEmpty(value) && map.Id != null && map.Id.Equals(value, StringComparison.OrdinalIgnoreCase)) || _mapCooldown.IsMapInCooldown(map) || !map.IsValidForPlayerCount(playerCount))
			{
				continue;
			}
			ButtonComponent buttonComponent = new ButtonComponent(map.Name, delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					onVote(ctx.Player, map.Name);
					ctx.Session.Close();
				});
				return ValueTask.CompletedTask;
			});
			buttonComponent.Style = buttonComponent.Style.WithColor("#90EE90");
			buttonComponent.Tag = map.Name;
			menuBuilder.Add(buttonComponent);
		}
		menuBuilder.Build().WithDefaultOption().Open(player);
	}
}
