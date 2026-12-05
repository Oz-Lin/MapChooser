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

public class AdminMapsVoteMenu
{
	private sealed class StartButton : ButtonComponent
	{
		private readonly Func<IMenuSession, string> _hint;

		private string? _drawn;

		public StartButton(Func<IMenuSession, string> hint, Func<MenuActionContext, ValueTask> onSelect) : base("", onSelect)
		{
			_hint = hint;
		}

		public override string? GetHint(IMenuSession session, Func<string, string> translate)
		{
			return _hint(session);
		}

		public override bool NeedsRedraw(IMenuSession session, DateTime now)
		{
			if (!base.NeedsRedraw(session, now))
			{
				return State(session) != _drawn;
			}
			return true;
		}

		public override MenuNode Render(IMenuComponentRenderContext context)
		{
			_drawn = State(context.Session);
			return base.Render(context);
		}

		private string State(IMenuSession session)
		{
			return $"{IsEnabled(session)}|{_hint(session)}";
		}
	}

	private readonly ISwiftlyCore _core;

	private readonly MapLister _mapLister;

	private readonly EndOfMapVoteManager _eofManager;

	public AdminMapsVoteMenu(ISwiftlyCore core, MapLister mapLister, EndOfMapVoteManager eofManager)
	{
		_core = core;
		_mapLister = mapLister;
		_eofManager = eofManager;
	}

	public IMenu Build(IPlayer player, Func<List<string>, bool> startVote)
	{
		ILocalizer localizer = _core.Translation.GetPlayerLocalizer(player);
		IMenuBuilder menuBuilder = _core.CreateMapChooserMenu("mapchooser.admin-maps-vote");
		menuBuilder.AddHeader(new TitleComponent(localizer["map_chooser.admin_vote.title"])
		{
			Overflow = MenuTextOverflow.None
		});
		List<ToggleComponent> toggles = _mapLister.Maps.Select((Map map) => new ToggleComponent(map.Name)
		{
			Tag = map.Name
		}).ToList();
		string startText = localizer["map_chooser.admin_vote.start"];
		StartButton startButton = new StartButton((IMenuSession _) => Blocked(localizer) ?? localizer["map_chooser.admin_vote.description"], delegate(MenuActionContext ctx)
		{
			List<string> maps = Ticked(ctx.Session);
			_core.Scheduler.NextTick(delegate
			{
				if (maps.Count != 0)
				{
					if (!startVote(maps))
					{
						ctx.Player.SendChat(localizer["map_chooser.prefix"] + " " + (Blocked(localizer) ?? localizer["map_chooser.admin_vote.running"]));
					}
					else
					{
						ctx.Session.Dismiss();
					}
				}
			});
			return ValueTask.CompletedTask;
		})
		{
			TextProvider = delegate(IMenuSession session)
			{
				int count = Ticked(session).Count;
				return (count > 0) ? $"{startText} ({count})" : startText;
			},
			EnabledWhen = (IMenuSession session) => Blocked(localizer) == null && toggles.Any((ToggleComponent t) => t.GetValue(session))
		};
		startButton.Style = startButton.Style.WithColor("#FFA500");
		menuBuilder.Add(startButton);
		foreach (ToggleComponent item in toggles)
		{
			menuBuilder.Add(item);
		}
		return menuBuilder.Build();
		List<string> Ticked(IMenuSession session)
		{
			return (from t in toggles
				where t.GetValue(session)
				select (string)t.Tag).ToList();
		}
	}

	private string? Blocked(ILocalizer localizer)
	{
		if (!_eofManager.IsVoteActive)
		{
			if (!_eofManager.IsVoteScheduled)
			{
				return null;
			}
			return localizer["map_chooser.admin_vote.scheduled"];
		}
		return localizer["map_chooser.admin_vote.running"];
	}
}
