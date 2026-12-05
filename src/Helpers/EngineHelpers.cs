using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.Services;

namespace MapChooser.Helpers;

internal static class EngineHelpers
{
	public static bool TryGetEngineSnapshot(this ISwiftlyCore core, out string mapName, out string workshopId, out float currentTime)
	{
		mapName = string.Empty;
		workshopId = string.Empty;
		currentTime = 0f;
		try
		{
			IEngineService engine = core.Engine;
			if (engine == null)
			{
				return false;
			}
			CGlobalVars globalVars = engine.GlobalVars;
			mapName = globalVars.MapName.ToString() ?? string.Empty;
			workshopId = engine.WorkshopId ?? string.Empty;
			currentTime = globalVars.CurrentTime;
			return true;
		}
		catch
		{
			mapName = string.Empty;
			workshopId = string.Empty;
			currentTime = 0f;
			return false;
		}
	}

	public static float TryGetCurrentTime(this ISwiftlyCore core)
	{
		try
		{
			IEngineService engine = core.Engine;
			if (engine != null)
			{
				return engine.GlobalVars.CurrentTime;
			}
		}
		catch
		{
		}
		return 0f;
	}

	public static string TryGetWorkshopId(this ISwiftlyCore core)
	{
		try
		{
			IEngineService engine = core.Engine;
			if (engine != null)
			{
				return engine.WorkshopId ?? string.Empty;
			}
		}
		catch
		{
		}
		return string.Empty;
	}
}
