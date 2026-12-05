using System;
using System.Threading.Tasks;
using SwiftlyS2.Shared.Menu;

namespace MapChooser.Menu;

internal sealed class NumericMenuBuilder(IMenuBuilder inner, string id, NumericMenuCompatibility owner) : IMenuBuilder
{
	private bool allowClose = true;

	public IMenuBuilder WithRenderer(string rendererId)
	{
		return this;
	}

	public IMenuBuilder WithInputMethod(MenuInputMethod method)
	{
		return this;
	}

	public IMenuBuilder WithInputMethodSource(IMenuInputMethodSource source)
	{
		return this;
	}

	public IMenuBuilder WithRendererSource(IMenuRendererSource source)
	{
		return this;
	}

	public IMenuBuilder WithKeybindSource(IMenuKeybindSource source)
	{
		return this;
	}

	public IMenuBuilder WithItemsPerPage(int count)
	{
		return this;
	}

	public IMenuBuilder WithParent(IMenu parent)
	{
		inner.WithParent(parent);
		return this;
	}

	public IMenuBuilder WithAutoClose(TimeSpan? delay)
	{
		inner.WithAutoClose(delay);
		return this;
	}

	public IMenuBuilder WithTitle(string title)
	{
		inner.WithTitle(title);
		return this;
	}

	public IMenuBuilder AddHeader(IMenuComponent component)
	{
		inner.AddHeader(component);
		return this;
	}

	public IMenuBuilder Add(IMenuComponent component)
	{
		inner.Add(component);
		return this;
	}

	public IMenuBuilder AddFooter(IMenuComponent component)
	{
		inner.AddFooter(component);
		return this;
	}

	public IMenuBuilder WithAction(MenuActionDescriptor action)
	{
		if (action.Id.Name.Equals(MenuActions.Close.Name, StringComparison.OrdinalIgnoreCase))
		{
			allowClose = action.DefaultKey != MenuKey.None;
		}
		inner.WithAction(action with
		{
			Id = new MenuActionId(id, action.Id.Name),
			DefaultKey = MenuKey.None,
			ShowInFooter = false
		});
		return this;
	}

	public IMenuBuilder WithAction(string name, MenuKey key, string? label = null)
	{
		return WithAction(new MenuActionDescriptor
		{
			Id = new MenuActionId(id, name),
			DefaultKey = key,
			Label = label
		});
	}

	public IMenuBuilder WithAction(string name, MenuKey key, Func<MenuActionContext, ValueTask> handler, string? label = null)
	{
		WithAction(name, key, label);
		inner.WithAction(name, MenuKey.None, handler, label);
		return this;
	}

	public IMenu Build()
	{
		NumericMenuSources source = new NumericMenuSources(id, owner.ResolveScopedNumericRenderer(id));
		inner.WithRendererSource(source).WithInputMethodSource(source).WithItemsPerPage(6);
		foreach (MenuActionDescriptor item in owner.CoreActions())
		{
			inner.WithAction(item with
			{
				Id = new MenuActionId(id, item.Id.Name),
				DefaultKey = MenuKey.None,
				ShowInFooter = false
			});
		}
		NumericMenuOptions options = new NumericMenuOptions(allowClose);
		inner.AddHeader(new NumericFrameComponent(owner, options));
		IMenu menu = inner.Build();
		if (menu.InputMethod != MenuInputMethod.Buttons || IsUnsupportedNumericRenderer(menu.Renderer.Id) || NumericMenuPolicy.HasPhysicalBindings(menu))
		{
			throw new InvalidOperationException("Numeric compatibility could not isolate menu '" + id + "'. Remove conflicting per-menu overrides; global core.menu defaults need no change.");
		}
		owner.Track(menu, options);
		return menu;
	}

	internal static bool IsUnsupportedNumericRenderer(string id)
	{
		if (!(id == "mapchooser.compat.numeric-html") && !(id == "ozlin.mapchooser.worldtext"))
		{
			return true;
		}
		return false;
	}
}
