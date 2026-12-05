using System;
using System.Globalization;
using System.Linq;
using MapChooser.Models;
using SwiftlyS2.Shared;

namespace MapChooser.Helpers;

internal static class MapLoadability
{
	public static bool TryGetTarget(Map map, out string target, out bool workshop)
	{
		target = (string.IsNullOrWhiteSpace(map.Id) ? map.Name.Trim() : map.Id.Trim());
		workshop = target.StartsWith("ws:", StringComparison.OrdinalIgnoreCase);
		if (workshop)
		{
			string text = target;
			target = text.Substring(3, text.Length - 3);
		}
		if (ulong.TryParse(target, NumberStyles.None, CultureInfo.InvariantCulture, out var result))
		{
			workshop = true;
			return result != 0;
		}
		if (workshop)
		{
			return false;
		}
		if (target.Length > 0)
		{
			return target.All(delegate(char c)
			{
				bool flag = char.IsAsciiLetterOrDigit(c);
				if (!flag)
				{
					bool flag2;
					switch (c)
					{
					case '-':
					case '.':
					case '/':
					case '_':
						flag2 = true;
						break;
					default:
						flag2 = false;
						break;
					}
					flag = flag2;
				}
				return flag;
			});
		}
		return false;
	}

	public static bool CanLoad(ISwiftlyCore core, Map map)
	{
		if (!TryGetTarget(map, out string target, out bool workshop))
		{
			return false;
		}
		if (workshop)
		{
			return true;
		}
		try
		{
			return core.Engine?.IsMapValid(target) ?? false;
		}
		catch
		{
			return false;
		}
	}
}
