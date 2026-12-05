using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SwiftlyS2.Shared.Menu;

namespace MapChooser.Menu;

internal sealed class NumericFrameComponent(NumericMenuCompatibility owner, NumericMenuOptions options) : MenuComponentBase()
{
	public override bool IsFocusable => false;

	public override MenuNode Render(IMenuComponentRenderContext context)
	{
		IMenuComponentRenderContext context2 = context;
		IMenuSession session = context2.Session;
		IMenu menu = context2.Menu;
		IReadOnlyList<IMenuComponent> readOnlyList = NumericMenuCompatibility.VisibleBody(session, new MenuRowContext
		{
			Translate = context2.Translate,
			Players = owner.Players
		});
		IMenuComponent[] array = readOnlyList.Where((IMenuComponent component) => component.IsFocusable).ToArray();
		int num = NumericMenuPolicy.PageForFocus(session.FocusedIndex, array.Length);
		owner.RememberFrame(session, num, array);
		int num2 = num * 6;
		int num3 = Math.Min(num2 + 6, array.Length);
		List<MenuNode> list = new List<MenuNode>();
		int num4 = 0;
		foreach (IMenuComponent item in readOnlyList)
		{
			if (!item.IsFocusable)
			{
				if (array.Length == 0 || (num4 >= num2 && (num4 < num3 || num3 == array.Length)))
				{
					list.Add(Draw(item));
				}
				continue;
			}
			if (num4 >= num2 && num4 < num3)
			{
				list.Add(MenuLineNode.Of(new MenuSelectionNode(num4 == session.FocusedIndex, num4 - num2 + 1), Draw(item)));
			}
			num4++;
		}
		MenuNode[] header = (from c in menu.GetComponents(MenuRegion.Header)
			where !(c is NumericFrameComponent) && c.IsVisible(session)
			select c).Select(Draw).ToArray();
		List<MenuNode> list2 = (from c in menu.GetComponents(MenuRegion.Footer)
			where c.IsVisible(session)
			select c).Select(Draw).ToList();
		MenuTextStyle style = MenuTextStyle.Default.WithSize(MenuTextSize.Small);
		string text = session.FocusedComponent?.GetHint(session, context2.Translate);
		if (text != null && text.Length > 0)
		{
			list2.Add(new MenuTextNode(text, style));
		}
		DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(6, 2);
		defaultInterpolatedStringHandler.AppendLiteral(owner.LocalizeNumericFooter(context.Session.Player, "map_chooser.numeric.page", "Page "));
		defaultInterpolatedStringHandler.AppendFormatted(num + 1);
		defaultInterpolatedStringHandler.AppendLiteral("/");
		defaultInterpolatedStringHandler.AppendFormatted(NumericMenuPolicy.PageCount(array.Length));
		list2.Add(new MenuTextNode(defaultInterpolatedStringHandler.ToStringAndClear(), style));
		list2.Add(MenuLineNode.Of(new MenuTextNode(owner.LocalizeNumericFooter(context.Session.Player, "map_chooser.numeric.previous", "7. Previous"), style.WithColor((num > 0) ? "#FFFFFF" : "#666666")), new MenuTextNode(" | ", style), new MenuTextNode(owner.LocalizeNumericFooter(context.Session.Player, "map_chooser.numeric.next", "8. Next"), style.WithColor((num + 1 < NumericMenuPolicy.PageCount(array.Length)) ? "#FFFFFF" : "#666666")), new MenuTextNode(options.AllowClose ? owner.LocalizeNumericFooter(context.Session.Player, "map_chooser.numeric.close", " | 9. Close") : owner.LocalizeNumericFooter(context.Session.Player, "map_chooser.numeric.locked", " | 9. Locked"), style)));
		return new NumericFrameNode(new MenuFrame
		{
			Header = header,
			Body = list,
			Footer = list2,
			PageOffset = num2,
			TotalItems = array.Length
		});
		MenuNode Draw(IMenuComponent component)
		{
			return component.Render(new NumericComponentContext(menu, session, component, component == session.FocusedComponent, component.IsEnabled(session), context2.Translate));
		}
	}
}
