using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Menu;

public sealed class NumericMenuCompatibility : IDisposable
{
	private sealed class NumericInputFrame
	{
		public int Page { get; set; }

		public IReadOnlyList<IMenuComponent> Choices { get; set; } = Array.Empty<IMenuComponent>();
	}

	private readonly ISwiftlyCore core;

	private readonly ConditionalWeakTable<IMenu, NumericMenuOptions> menus = new ConditionalWeakTable<IMenu, NumericMenuOptions>();

	private readonly Dictionary<int, IMenuSession> sessions = new Dictionary<int, IMenuSession>();

	private readonly ConditionalWeakTable<IMenuSession, NumericInputFrame> frames = new ConditionalWeakTable<IMenuSession, NumericInputFrame>();

	private IDisposable? rendererRegistration;

	private Guid? commandHook;

	private Guid? diagnosticCommand;

	private bool attached;

	private bool mapLoadSubscribed;

	private bool mapUnloadSubscribed;

	private bool disconnectSubscribed;

	private readonly bool enabled;

	private bool disposed;

	internal IPlayerManagerService Players => core.PlayerManager;

	public NumericMenuCompatibility(ISwiftlyCore core, bool enabled)
	{
		this.core = core;
		this.enabled = enabled;
		if (!enabled)
		{
			return;
		}
		try
		{
			if (!core.Menu.Renderers.TryGet("centerhtml", out IMenuRenderer renderer))
			{
				throw new InvalidOperationException("Core center HTML renderer is unavailable.");
			}
			rendererRegistration = core.Menu.Renderers.Register(new NumericMenuRenderer(renderer));
			commandHook = core.Command.HookClientCommand(OnCommand);
			diagnosticCommand = core.Command.RegisterCommand("css_mc_keytest", OpenDiagnostic, registerRaw: true);
			core.Event.OnMapLoad += OnMapLoad;
			mapLoadSubscribed = true;
			core.Event.OnMapUnload += OnMapUnload;
			mapUnloadSubscribed = true;
			core.Event.OnClientDisconnected += OnDisconnected;
			disconnectSubscribed = true;
			MapChooserMenuFactory.Attach(core, this);
			attached = true;
		}
		catch
		{
			Dispose();
			throw;
		}
	}

	internal IMenuBuilder CreateMenu(string id)
	{
		ObjectDisposedException.ThrowIf(disposed, this);
		return new NumericMenuBuilder(core.Menu.CreateMenu(id), id, this);
	}

	internal IReadOnlyList<MenuActionDescriptor> CoreActions()
	{
		return core.Menu.Actions.GetScope("core.menu");
	}

	internal void Track(IMenu menu, NumericMenuOptions options)
	{
		menus.Add(menu, options);
		menu.Opened += delegate(IMenuSession session)
		{
			if (disposed)
			{
				session.Dismiss();
			}
			else
			{
				sessions[session.Player.PlayerID] = session;
			}
		};
		menu.Closed += delegate(IMenuSession session)
		{
			if (sessions.TryGetValue(session.Player.PlayerID, out IMenuSession value) && value == session)
			{
				sessions.Remove(session.Player.PlayerID);
			}
		};
	}

	internal static IReadOnlyList<IMenuComponent> VisibleBody(IMenuSession session, MenuRowContext rowContext)
	{
		List<IMenuComponent> list = new List<IMenuComponent>();
		foreach (IMenuComponent component in session.Menu.GetComponents(MenuRegion.Body))
		{
			IReadOnlyList<IMenuComponent> readOnlyList2;
			if (!(component is IMenuRowSource menuRowSource))
			{
				IReadOnlyList<IMenuComponent> readOnlyList = new IMenuComponent[1] { component };
				readOnlyList2 = readOnlyList;
			}
			else
			{
				readOnlyList2 = menuRowSource.GetRows(session, rowContext);
			}
			IReadOnlyList<IMenuComponent> source = readOnlyList2;
			list.AddRange(source.Where((IMenuComponent row) => row.IsVisible(session)));
		}
		return list;
	}

	internal static IReadOnlyList<IMenuComponent> Choices(IMenuSession session, MenuRowContext context)
	{
		return (from component in VisibleBody(session, context)
			where component.IsFocusable
			select component).ToArray();
	}

	internal void RememberFrame(IMenuSession session, int page, IReadOnlyList<IMenuComponent> choices)
	{
		NumericInputFrame orCreateValue = frames.GetOrCreateValue(session);
		orCreateValue.Page = page;
		orCreateValue.Choices = choices;
	}

	private HookResult OnCommand(int playerId, string commandLine)
	{
		if (disposed || !NumericMenuPolicy.TryParseCommand(commandLine, out var key) || !sessions.TryGetValue(playerId, out IMenuSession value) || !value.IsOpen || !value.Player.IsValid || core.Menu.GetSession(value.Player) != value || !menus.TryGetValue(value.Menu, out NumericMenuOptions value2))
		{
			return HookResult.Continue;
		}
		try
		{
			if (NumericMenuPolicy.HasPhysicalBindings(value.Menu))
			{
				value.Dismiss();
				core.Logger.LogError("Numeric menu '{Menu}' closed because it acquired a physical key binding.", value.Menu.Id);
				return HookResult.Stop;
			}
			if (key == 9)
			{
				if (value2.AllowClose)
				{
					value.Dismiss();
				}
				return HookResult.Stop;
			}
			ILocalizer localizer = core.Translation.GetPlayerLocalizer(value.Player);
			Func<string, string> translate = (string name) => localizer[name];
			IReadOnlyList<IMenuComponent> readOnlyList = Choices(value, new MenuRowContext
			{
				Translate = translate,
				Players = core.PlayerManager
			});
			int num = NumericMenuPolicy.PageForFocus(value.FocusedIndex, readOnlyList.Count);
			if ((uint)(key - 7) <= 1u)
			{
				int num2 = NumericMenuPolicy.Navigate(num, key, readOnlyList.Count);
				if (num2 != num)
				{
					value.SetFocus(num2 * 6);
				}
				return HookResult.Stop;
			}
			if (!frames.TryGetValue(value, out NumericInputFrame value3) || value3.Page != num || !value3.Choices.SequenceEqual(readOnlyList, ReferenceEqualityComparer.Instance))
			{
				value.Invalidate();
				return HookResult.Stop;
			}
			int num3 = NumericMenuPolicy.SelectionIndex(num, key, readOnlyList.Count);
			if (num3 < 0)
			{
				return HookResult.Stop;
			}
			value.SetFocus(num3);
			if (!readOnlyList[num3].IsEnabled(value))
			{
				value.Invalidate();
				return HookResult.Stop;
			}
			ValueTask<bool> action = readOnlyList[num3].HandleActionAsync(new MenuActionContext
			{
				Action = MenuActions.Select,
				Key = MenuKey.None,
				Session = value,
				Translate = translate
			});
			if (!action.IsCompletedSuccessfully)
			{
				Observe(action, value);
			}
			value.Invalidate();
		}
		catch (Exception exception)
		{
			core.Logger.LogError(exception, "Numeric menu input failed for {Menu}.", value.Menu.Id);
			if (value.IsOpen && core.Menu.GetSession(value.Player) == value)
			{
				value.Dismiss();
			}
		}
		return HookResult.Stop;
	}

	private async Task Observe(ValueTask<bool> action, IMenuSession session)
	{
		try
		{
			await action;
		}
		catch (Exception exception)
		{
			core.Logger.LogError(exception, "Numeric menu component failed for {Menu}.", session.Menu.Id);
		}
	}

	private void OpenDiagnostic(ICommandContext command)
	{
		if (!command.IsSentByPlayer)
		{
			return;
		}
		IPlayer sender = command.Sender;
		if (sender == null || !sender.IsValid)
		{
			return;
		}
		IMenuBuilder menuBuilder = CreateMenu("mapchooser.compat.keytest").WithTitle("MapChooser numeric key test (no game changes)");
		for (int i = 1; i <= 14; i++)
		{
			int captured = i;
			menuBuilder.Add(new ButtonComponent($"Test item {i:00}", delegate(MenuActionContext ctx)
			{
				ctx.Player.SendChat($"[MapChooser key test] Item {captured:00} selected. No game setting changed.");
				return ValueTask.CompletedTask;
			}));
		}
		menuBuilder.Build().Open(sender);
	}

	private void OnMapLoad(IOnMapLoadEvent _)
	{
		CloseOwned();
	}

	private void OnMapUnload(IOnMapUnloadEvent _)
	{
		CloseOwned();
	}

	private void OnDisconnected(IOnClientDisconnectedEvent e)
	{
		sessions.Remove(e.PlayerId);
	}

	private void CloseOwned()
	{
		IMenuSession[] array = sessions.Values.ToArray();
		foreach (IMenuSession menuSession in array)
		{
			if (menuSession.IsOpen && menuSession.Player.IsValid && core.Menu.GetSession(menuSession.Player) == menuSession)
			{
				menuSession.Dismiss();
			}
		}
		sessions.Clear();
	}

	public void Dispose()
	{
		if (disposed)
		{
			return;
		}
		disposed = true;
		if (enabled)
		{
			if (attached)
			{
				MapChooserMenuFactory.Detach(core);
				attached = false;
			}
			if (mapLoadSubscribed)
			{
				core.Event.OnMapLoad -= OnMapLoad;
			}
			if (mapUnloadSubscribed)
			{
				core.Event.OnMapUnload -= OnMapUnload;
			}
			if (disconnectSubscribed)
			{
				core.Event.OnClientDisconnected -= OnDisconnected;
			}
			mapLoadSubscribed = (mapUnloadSubscribed = (disconnectSubscribed = false));
			Guid? guid = commandHook;
			if (guid.HasValue)
			{
				Guid valueOrDefault = guid.GetValueOrDefault();
				core.Command.UnhookClientCommand(valueOrDefault);
			}
			guid = diagnosticCommand;
			if (guid.HasValue)
			{
				Guid valueOrDefault2 = guid.GetValueOrDefault();
				core.Command.UnregisterCommand(valueOrDefault2);
			}
			commandHook = (diagnosticCommand = null);
			CloseOwned();
			rendererRegistration?.Dispose();
			rendererRegistration = null;
		}
	}

	internal string LocalizeNumericFooter(IPlayer player, string key, string fallback)
	{
		string text = core.Translation.GetPlayerLocalizer(player)[key];
		if (text == key || string.IsNullOrWhiteSpace(text))
		{
			text = fallback;
		}
		return text;
	}

	internal string ResolveScopedNumericRenderer(string menuId)
	{
		switch (menuId)
		{
		case "mapchooser.compat.keytest":
		case "mapchooser.eof-vote":
		case "mapchooser.eof-vote.locked":
		case "mapchooser.nominate":
			try
			{
				if (core.Menu.CreateMenu(menuId).Build().Renderer.Id == "ozlin.mapchooser.worldtext")
				{
					return "ozlin.mapchooser.worldtext";
				}
			}
			catch (InvalidOperationException)
			{
			}
			break;
		}
		return "mapchooser.compat.numeric-html";
	}
}
