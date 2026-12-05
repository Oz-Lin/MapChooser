using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Menu.Components;

namespace MapChooser.Menu;

internal static class MenuExtensions
{
	private sealed class NoOptionsComponent : TextComponent
	{
		public override MenuNode Render(IMenuComponentRenderContext context)
		{
			return new MenuTextNode(context.Translate("menu.default_option"), base.Style);
		}
	}

	public static IMenu WithDefaultOption(this IMenu menu)
	{
		if (menu.GetComponents(MenuRegion.Body).Count == 0)
		{
			menu.Add(MenuRegion.Body, new NoOptionsComponent());
		}
		return menu;
	}

	public static void Dismiss(this IMenuSession session)
	{
		session.Menu.Parent = null;
		session.Close();
	}
}
