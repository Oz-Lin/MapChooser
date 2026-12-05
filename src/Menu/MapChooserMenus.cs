using System;
using System.Collections.Generic;
using MapChooser.Helpers;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Menu;

public sealed class MapChooserMenus
{
	private readonly ISwiftlyCore _core;

	private readonly MapChooserConfig _config;

	private readonly EndOfMapVoteManager _eofManager;

	private readonly Dictionary<string, Func<IPlayer, IMenu?>> _pages = new Dictionary<string, Func<IPlayer, IMenu>>(StringComparer.Ordinal);

	public MapChooserMenus(ISwiftlyCore core, MapChooserConfig config, EndOfMapVoteManager eofManager)
	{
		_core = core;
		_config = config;
		_eofManager = eofManager;
	}

	public void SetPage(string pageId, Func<IPlayer, IMenu?> build)
	{
		_pages[pageId] = build;
	}

	public IMenu? BuildHub(IPlayer player)
	{
		ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
		List<IMenuComponent> list = new List<IMenuComponent>();
		if (_eofManager.IsVoteActive && !_config.DisableVoteMenuExit && _eofManager.CanVote(player))
		{
			list.Add(Entry(playerLocalizer["map_chooser.hub.vote"], "mapchooser.eof-vote"));
		}
		if (_config.Rtv.NominationEnabled)
		{
			list.Add(Entry(playerLocalizer["map_chooser.hub.nominate"], "mapchooser.nominate"));
		}
		List<IMenuComponent> list2 = new List<IMenuComponent>();
		AddAdminEntry(list2, player, playerLocalizer["map_chooser.hub.change_map"], "mapchooser.admin-change-map", _config.ChangeMapPermission);
		AddAdminEntry(list2, player, playerLocalizer["map_chooser.hub.set_next_map"], "mapchooser.set-next-map", _config.SetNextMapPermission);
		AddAdminEntry(list2, player, playerLocalizer["map_chooser.hub.start_vote"], "mapchooser.admin-maps-vote", _config.MapsVotePermission);
		AddAdminEntry(list2, player, playerLocalizer["map_chooser.hub.cycle"], "mapchooser.cycle", _config.Cycle.CycleMenuPermission);
		if (list.Count > 0 && list2.Count > 0)
		{
			list.Add(new DividerComponent());
		}
		list.AddRange(list2);
		if (list.Count == 0)
		{
			return null;
		}
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.hub");
		menuBuilder.AddHeader(new TitleComponent(playerLocalizer["map_chooser.hub.title"])
		{
			Overflow = MenuTextOverflow.None
		});
		foreach (IMenuComponent item in list)
		{
			menuBuilder.Add(item);
		}
		return menuBuilder.Build();
	}

	public IMenuSession Open(IPlayer player, IMenu page)
	{
		page.Parent = BuildHub(player);
		return page.Open(player);
	}

	private void AddAdminEntry(List<IMenuComponent> entries, IPlayer player, string text, string pageId, string permission)
	{
		if (HasPermission(player, permission))
		{
			entries.Add(Entry(text, pageId, permission));
		}
	}

	private SubmenuComponent Entry(string text, string pageId, string? permission = null)
	{
		return new SubmenuComponent(text, (IMenuSession session) => BuildPage(session.Player, pageId, permission), pageId);
	}

	private IMenu? BuildPage(IPlayer player, string pageId, string? permission)
	{
		if (permission != null && !HasPermission(player, permission))
		{
			return null;
		}
		if (!_pages.TryGetValue(pageId, out Func<IPlayer, IMenu> value))
		{
			return null;
		}
		return value(player);
	}

	private bool HasPermission(IPlayer player, string permission)
	{
		if (!string.IsNullOrWhiteSpace(permission))
		{
			return _core.Permission.PlayerHasPermission(player.SteamID, permission);
		}
		return true;
	}
}
