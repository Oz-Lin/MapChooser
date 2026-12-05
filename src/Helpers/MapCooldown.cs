using System.Collections.Generic;
using MapChooser.Models;
using SwiftlyS2.Shared;

namespace MapChooser.Helpers;

public class MapCooldown
{
	private List<string> _mapsOnCooldown = new List<string>();

	private readonly MapChooserConfig _config;

	private readonly ISwiftlyCore _core;

	public MapCooldown(ISwiftlyCore core, MapChooserConfig config)
	{
		_core = core;
		_config = config;
	}

	public void OnMapStart(string mapName, string? workshopId = null)
	{
		if (_config.MapsInCooldown <= 0)
		{
			_mapsOnCooldown.Clear();
			return;
		}
		string item = ((!string.IsNullOrEmpty(workshopId)) ? workshopId : mapName).Trim().ToLower();
		if (_mapsOnCooldown.Contains(item))
		{
			_mapsOnCooldown.Remove(item);
		}
		_mapsOnCooldown.Add(item);
		int num = _config.MapsInCooldown + 1;
		while (_mapsOnCooldown.Count > num)
		{
			_mapsOnCooldown.RemoveAt(0);
		}
	}

	public bool IsMapInCooldown(string mapIdentity)
	{
		string text = mapIdentity.Trim().ToLower();
		if (!_mapsOnCooldown.Contains(text))
		{
			return false;
		}
		if (!_core.TryGetEngineSnapshot(out string mapName, out string workshopId, out float _))
		{
			return false;
		}
		mapName = mapName.ToLower();
		workshopId = workshopId.ToLower();
		if (text == mapName || (!string.IsNullOrEmpty(workshopId) && text == workshopId))
		{
			return false;
		}
		return true;
	}

	public bool IsMapInCooldown(Map map)
	{
		if (map.Id != null && IsMapInCooldown(map.Id))
		{
			return true;
		}
		if (IsMapInCooldown(map.Name))
		{
			return true;
		}
		return false;
	}

	public void AddMapToCooldown(string mapIdentity)
	{
		string item = mapIdentity.Trim().ToLower();
		if (!_mapsOnCooldown.Contains(item))
		{
			_mapsOnCooldown.Add(item);
			int num = _config.MapsInCooldown + 1;
			while (_mapsOnCooldown.Count > num && num > 0)
			{
				_mapsOnCooldown.RemoveAt(0);
			}
		}
	}
}
