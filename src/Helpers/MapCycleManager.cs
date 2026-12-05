using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MapChooser.Dependencies;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;

namespace MapChooser.Helpers;

public class MapCycleManager
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly ChangeMapManager _changeMapManager;

	private readonly MapChooserConfig _config;

	private readonly string _mapsFilePath;

	private int _cycleIndex = -1;

	public int CycleIndex => _cycleIndex;

	public MapCycleManager(ISwiftlyCore core, PluginState state, MapLister mapLister, ChangeMapManager changeMapManager, MapChooserConfig config, string mapsFilePath)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_changeMapManager = changeMapManager;
		_config = config;
		_mapsFilePath = mapsFilePath;
	}

	public void OnMapStart(string mapName, string workshopId)
	{
		IReadOnlyList<Map> maps = _mapLister.Maps;
		_cycleIndex = maps.ToList().FindIndex((Map m) => MapAvailability.IsCurrentMap(m, mapName, workshopId));
	}

	private List<Map> Candidates(string? excludedMap = null)
	{
		IReadOnlyList<Map> maps = _mapLister.Maps;
		List<Map> list = (from offset in Enumerable.Range(1, maps.Count)
			select maps[(_cycleIndex + offset + maps.Count) % maps.Count] into m
			where !m.Name.Equals(excludedMap, StringComparison.OrdinalIgnoreCase) && MapLoadability.CanLoad(_core, m)
			select m).ToList();
		if (_cycleIndex >= 0 && _cycleIndex < maps.Count && list.Count > 1)
		{
			list.Remove(maps[_cycleIndex]);
		}
		return list;
	}

	public Map? PreviewNextMap()
	{
		if (!_config.Cycle.RandomOrder)
		{
			return Candidates().FirstOrDefault();
		}
		return null;
	}

	public void TriggerCycleChange(string? excludedMap = null)
	{
		if (!_state.MapSwitchInFlight)
		{
			List<Map> list = Candidates(excludedMap);
			if (list.Count == 0)
			{
				_core.Logger.LogWarning("MapChooser: cycle has no loadable target; no command sent and map-switch guard remains released.");
				_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.cycle.no_maps"]);
			}
			else
			{
				Map map = (_config.Cycle.RandomOrder ? list[Random.Shared.Next(list.Count)] : list[0]);
				_changeMapManager.ScheduleMapChange(map.Name, changeImmediately: true);
			}
		}
	}

	public bool AddMap(string name, string id)
	{
		if (PreviewOnly("add", name))
		{
			return false;
		}
		if (_mapLister.Maps.Any((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
		{
			return false;
		}
		_mapLister.AddMap(new Map(name, id));
		SaveMaps();
		return true;
	}

	public bool RemoveMap(string name)
	{
		if (PreviewOnly("remove", name))
		{
			return false;
		}
		bool num = _mapLister.RemoveMap(name);
		if (num)
		{
			if (_cycleIndex >= _mapLister.Maps.Count)
			{
				_cycleIndex = _mapLister.Maps.Count - 1;
			}
			SaveMaps();
		}
		return num;
	}

	public bool MoveMapUp(string name)
	{
		if (PreviewOnly("move up", name))
		{
			return false;
		}
		int num = _mapLister.Maps.ToList().FindIndex((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		bool num2 = _mapLister.MoveUp(name);
		if (num2)
		{
			if (_cycleIndex == num)
			{
				_cycleIndex = num - 1;
			}
			else if (_cycleIndex == num - 1)
			{
				_cycleIndex = num;
			}
			SaveMaps();
		}
		return num2;
	}

	public bool MoveMapDown(string name)
	{
		if (PreviewOnly("move down", name))
		{
			return false;
		}
		int num = _mapLister.Maps.ToList().FindIndex((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		bool num2 = _mapLister.MoveDown(name);
		if (num2)
		{
			if (_cycleIndex == num)
			{
				_cycleIndex = num + 1;
			}
			else if (_cycleIndex == num + 1)
			{
				_cycleIndex = num;
			}
			SaveMaps();
		}
		return num2;
	}

	private bool PreviewOnly(string action, string name)
	{
		if (!_config.CompatibilityDryRun)
		{
			return false;
		}
		_core.Logger.LogInformation("MapChooser PREVIEW: blocked map-list {Action} for {Map}; memory and file unchanged.", action, name);
		_core.PlayerManager.SendChat($"[MapChooser PREVIEW] Map-list changes are disabled ({action}: {name}).");
		return true;
	}

	private void SaveMaps()
	{
		if (_config.CompatibilityDryRun)
		{
			return;
		}
		List<Dictionary<string, object>> value = _mapLister.Maps.Select(delegate(Map m)
		{
			Dictionary<string, object> dictionary = new Dictionary<string, object>
			{
				["Name"] = m.Name,
				["Id"] = m.Id
			};
			if (m.MinPlayers > 0)
			{
				dictionary["MinPlayers"] = m.MinPlayers;
			}
			if (m.MaxPlayers > 0)
			{
				dictionary["MaxPlayers"] = m.MaxPlayers;
			}
			return dictionary;
		}).ToList();
		string contents = JsonSerializer.Serialize(new Dictionary<string, object> { ["MapChooserMaps"] = new Dictionary<string, object> { ["Maps"] = value } }, new JsonSerializerOptions
		{
			WriteIndented = true
		});
		File.WriteAllText(_mapsFilePath, contents);
	}
}
