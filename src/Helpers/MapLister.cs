using System;
using System.Collections.Generic;
using MapChooser.Models;

namespace MapChooser.Helpers;

public class MapLister
{
	private List<Map> _maps = new List<Map>();

	public IReadOnlyList<Map> Maps => _maps;

	public void UpdateMaps(List<Map> maps)
	{
		_maps = maps ?? new List<Map>();
	}

	public void AddMap(Map map)
	{
		_maps.Add(map);
	}

	public bool RemoveMap(string name)
	{
		int num = _maps.FindIndex((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		if (num < 0)
		{
			return false;
		}
		_maps.RemoveAt(num);
		return true;
	}

	public bool MoveUp(string name)
	{
		int num = _maps.FindIndex((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		if (num <= 0)
		{
			return false;
		}
		List<Map> maps = _maps;
		int index = num;
		List<Map> maps2 = _maps;
		int index2 = num - 1;
		Map value = _maps[num - 1];
		Map value2 = _maps[num];
		maps[index] = value;
		maps2[index2] = value2;
		return true;
	}

	public bool MoveDown(string name)
	{
		int num = _maps.FindIndex((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		if (num < 0 || num >= _maps.Count - 1)
		{
			return false;
		}
		List<Map> maps = _maps;
		int index = num;
		List<Map> maps2 = _maps;
		int index2 = num + 1;
		Map value = _maps[num + 1];
		Map value2 = _maps[num];
		maps[index] = value;
		maps2[index2] = value2;
		return true;
	}
}
