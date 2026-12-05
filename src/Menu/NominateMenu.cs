using System;
using System.Threading.Tasks;
using MapChooser.Contract;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Menu;

public class NominateMenu
{
	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	private readonly MapCooldown _mapCooldown;

	public NominateMenu(ISwiftlyCore core, MapLister mapLister, MapCooldown mapCooldown)
	{
		_core = core;
		_mapLister = mapLister;
		_mapCooldown = mapCooldown;
	}

	public IMenu Build(IPlayer player, Action<IPlayer, string> onNominate)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		_core.TryGetEngineSnapshot(out string mapName, out string workshopId, out float _);
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.nominate");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.nominate.title"] ?? "Nominate a map:")
		{
			Overflow = MenuTextOverflow.None
		});
		int humans = MapAvailability.CountHumans(_core);
		foreach (Map map in _mapLister.Maps)
		{
			MapChooserAvailability mapChooserAvailability = MapAvailability.Of(map, mapName, workshopId, _mapCooldown, humans);
			if (mapChooserAvailability == MapChooserAvailability.CurrentMap)
			{
				continue;
			}
			ButtonComponent buttonComponent = new ButtonComponent(map.Name, delegate(MenuActionContext ctx)
			{
				_core.Scheduler.NextTick(delegate
				{
					onNominate(ctx.Player, map.Name);
					ctx.Session.Dismiss();
				});
				return ValueTask.CompletedTask;
			});
			buttonComponent.Style = buttonComponent.Style.WithColor("#90EE90");
			buttonComponent.Tag = map.Name;
			string text = Reason(playerLocalizer, map, mapChooserAvailability);
			if (text != null)
			{
				buttonComponent.Enabled = false;
				buttonComponent.Comment = text;
			}
			menuBuilder.Add(buttonComponent);
		}
		return menuBuilder.Build().WithDefaultOption();
	}

	private static string? Reason(ILocalizer localizer, Map map, MapChooserAvailability availability)
	{
		return availability switch
		{
			MapChooserAvailability.Cooldown => localizer["map_chooser.nominate.reason.cooldown"],
			MapChooserAvailability.TooFewPlayers => localizer["map_chooser.nominate.reason.too_few", new object[1] { map.MinPlayers }],
			MapChooserAvailability.TooManyPlayers => localizer["map_chooser.nominate.reason.too_many", new object[1] { map.MaxPlayers }],
			_ => null,
		};
	}
}
