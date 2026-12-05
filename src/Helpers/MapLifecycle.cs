using System;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace MapChooser.Helpers;

internal static class MapLifecycle
{
	public static CurrentMapSnapshot? TryRead(ISwiftlyCore core)
	{
		try
		{
			if (!core.TryGetEngineSnapshot(out string mapName, out string workshopId, out float currentTime) || string.IsNullOrWhiteSpace(mapName))
			{
				return null;
			}
			CCSGameRules gameRules = core.EntitySystem.GetGameRules();
			if (gameRules == null)
			{
				return null;
			}
			return new CurrentMapSnapshot(mapName, workshopId, currentTime, gameRules.GameStartTime, gameRules.HasMatchStarted, gameRules.WarmupPeriod, gameRules.GamePhaseEnum == GamePhase.GAMEPHASE_MATCH_ENDED, Math.Max(0, gameRules.TotalRoundsPlayed));
		}
		catch
		{
			return null;
		}
	}
}
