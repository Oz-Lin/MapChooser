using System;
using System.Linq;
using MapChooser.Contract;
using MapChooser.Models;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Players;

namespace MapChooser.Helpers;

internal static class MapAvailability
{
	public static int CountHumans(ISwiftlyCore core)
	{
		return core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient);
	}

	public static MapChooserAvailability Of(ISwiftlyCore core, MapCooldown cooldown, Map map)
	{
		core.TryGetEngineSnapshot(out string mapName, out string workshopId, out float _);
		return Of(map, mapName, workshopId, cooldown, CountHumans(core));
	}

	public static MapChooserAvailability Of(Map map, string? currentMapId, string? currentWorkshopId, MapCooldown cooldown, int humans)
	{
		if (IsCurrentMap(map, currentMapId, currentWorkshopId))
		{
			return MapChooserAvailability.CurrentMap;
		}
		if (cooldown.IsMapInCooldown(map))
		{
			return MapChooserAvailability.Cooldown;
		}
		if (map.MinPlayers > 0 && humans < map.MinPlayers)
		{
			return MapChooserAvailability.TooFewPlayers;
		}
		if (map.MaxPlayers > 0 && humans > map.MaxPlayers)
		{
			return MapChooserAvailability.TooManyPlayers;
		}
		return MapChooserAvailability.Available;
	}

	public static bool IsCurrentMap(Map map, string? currentMapId, string? currentWorkshopId)
	{
		if (string.IsNullOrEmpty(currentMapId) && string.IsNullOrEmpty(currentWorkshopId))
		{
			return false;
		}
		if (!string.IsNullOrEmpty(currentMapId) && map.Name.Equals(currentMapId, StringComparison.OrdinalIgnoreCase))
		{
			return true;
		}
		if (!MapLoadability.TryGetTarget(map, out string target, out bool workshop))
		{
			return false;
		}
		if (string.IsNullOrEmpty(currentMapId) || !target.Equals(currentMapId, StringComparison.OrdinalIgnoreCase))
		{
			if (workshop && !string.IsNullOrEmpty(currentWorkshopId))
			{
				return target.Equals(currentWorkshopId, StringComparison.OrdinalIgnoreCase);
			}
			return false;
		}
		return true;
	}
}
