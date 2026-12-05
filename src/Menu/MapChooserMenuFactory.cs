using System.Runtime.CompilerServices;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;

namespace MapChooser.Menu;

public static class MapChooserMenuFactory
{
	private static readonly ConditionalWeakTable<ISwiftlyCore, NumericMenuCompatibility> Owners = new ConditionalWeakTable<ISwiftlyCore, NumericMenuCompatibility>();

	internal static void Attach(ISwiftlyCore core, NumericMenuCompatibility owner)
	{
		Owners.Add(core, owner);
	}

	internal static void Detach(ISwiftlyCore core)
	{
		Owners.Remove(core);
	}

	public static IMenuBuilder CreateMapChooserMenu(this ISwiftlyCore core, string id)
	{
		if (!Owners.TryGetValue(core, out NumericMenuCompatibility value))
		{
			return core.Menu.CreateMenu(id);
		}
		return value.CreateMenu(id);
	}
}
