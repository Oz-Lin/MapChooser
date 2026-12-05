using System;
using System.Linq;
using SwiftlyS2.Shared.Menu;

namespace MapChooser.Menu;

internal static class NumericMenuPolicy
{
	public const int PageSize = 6;

	public static bool TryParseCommand(string commandLine, out int key)
	{
		key = 0;
		if (commandLine == null)
		{
			return false;
		}
		string text = commandLine.Trim();
		if (text.Length == 5 && text.StartsWith("css_", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(4);
		}
		else if (text.Length == 4 && text.StartsWith("sw_", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(3);
		}
		else
		{
			if (!text.StartsWith("say ", StringComparison.OrdinalIgnoreCase) && !text.StartsWith("say_team ", StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
			text = text.Substring(text.IndexOf(' ') + 1).Trim();
			if (text.Length == 4 && text[0] == '"' && text[3] == '"')
			{
				text = text.Substring(1, 2);
			}
			if (text.Length != 2 || text[0] != '!')
			{
				return false;
			}
			text = text.Substring(1);
		}
		if (text.Length != 1 || text[0] < '1' || text[0] > '9')
		{
			return false;
		}
		key = text[0] - 48;
		return true;
	}

	public static int PageCount(int count)
	{
		return Math.Max(1, (Math.Max(0, count) + 6 - 1) / 6);
	}

	public static int PageForFocus(int focus, int count)
	{
		return Math.Clamp(focus, 0, Math.Max(0, count - 1)) / 6;
	}

	public static int SelectionIndex(int page, int key, int count)
	{
		if (key < 1 || key > 6 || page < 0 || page >= PageCount(count))
		{
			return -1;
		}
		int num = page * 6 + key - 1;
		if (num >= count)
		{
			return -1;
		}
		return num;
	}

	public static int Navigate(int page, int key, int count)
	{
		return key switch
		{
			7 => Math.Max(0, page - 1),
			8 => Math.Min(PageCount(count) - 1, page + 1),
			_ => page,
		};
	}

	public static bool HasPhysicalBindings(IMenu menu)
	{
		return menu.Keymap.Actions.Any((MenuActionDescriptor action) => menu.Keymap.GetKey(action.Id) != MenuKey.None);
	}
}
