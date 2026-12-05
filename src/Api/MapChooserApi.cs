using System;
using System.Collections.Generic;
using System.Linq;
using MapChooser.Contract;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;

namespace MapChooser.Api;

internal sealed class MapChooserApi : IMapChooserApi
{
	private EndOfMapVoteManager? _manager;

	private MapLister? _maps;

	private PluginState? _state;

	private MapCooldown? _cooldown;

	private MapChooserConfig? _config;

	private ISwiftlyCore? _core;

	private ILogger? _logger;

	public bool IsVoteActive => _manager?.IsVoteActive ?? false;

	public IReadOnlyList<string> VoteOptions => _manager?.VoteOptions ?? Array.Empty<string>();

	public int TotalVotes => _manager?.TotalVotes ?? 0;

	public IReadOnlyList<MapChooserMap> Maps => _maps?.Maps.Select(ToContract).ToArray() ?? Array.Empty<MapChooserMap>();

	public int VoteSecondsLeft => _manager?.SecondsLeft ?? 0;

	public int EligibleVoters => _manager?.EligibleVoters ?? 0;

	public int ExtendsLeft => _state?.ExtendsLeft ?? 0;

	public int ExtendMinutes
	{
		get
		{
			MapChooserConfig config = _config;
			if (config == null || !(ConVar<float>("mp_timelimit") > 0f))
			{
				return 0;
			}
			return Math.Max(0, config.EndOfMap.ExtendTimeStep);
		}
	}

	public int ExtendRounds
	{
		get
		{
			MapChooserConfig config = _config;
			if (config == null || !(ConVar<int>("mp_maxrounds") > 0))
			{
				return 0;
			}
			return Math.Max(0, config.EndOfMap.ExtendRoundStep);
		}
	}

	public int? MapSecondsLeft
	{
		get
		{
			ISwiftlyCore core = _core;
			if (core != null)
			{
				PluginState state = _state;
				if (state != null)
				{
					float? num = MapTimeLeft.Seconds(core, state);
					if (num.HasValue)
					{
						float valueOrDefault = num.GetValueOrDefault();
						return (int)Math.Max(0f, valueOrDefault);
					}
				}
			}
			return null;
		}
	}

	public int? MapRoundsLeft
	{
		get
		{
			ISwiftlyCore core = _core;
			if (core != null)
			{
				PluginState state = _state;
				if (state != null)
				{
					int? num = MapTimeLeft.Rounds(core, state);
					if (num.HasValue)
					{
						int valueOrDefault = num.GetValueOrDefault();
						return Math.Max(0, valueOrDefault);
					}
				}
			}
			return null;
		}
	}

	public IReadOnlyList<string> Nominations => _state?.Nominations.Values.Distinct().ToArray() ?? Array.Empty<string>();

	public event Action? VoteChanged;

	public event Action<int, string>? PlayerVoted;

	public event Action? NominationsChanged;

	public int GetVoteCount(string option)
	{
		return _manager?.GetVoteCount(option) ?? 0;
	}

	public string? GetPlayerVote(int playerSlot)
	{
		return _manager?.GetPlayerVote(playerSlot);
	}

	public MapChooserMap? GetMap(string name)
	{
		Map map = Find(name);
		if (map == null)
		{
			return null;
		}
		return ToContract(map);
	}

	public string? GetPlayerNomination(int playerSlot)
	{
		if (_state == null || !_state.Nominations.TryGetValue(playerSlot, out string value))
		{
			return null;
		}
		return value;
	}

	public MapChooserAvailability GetAvailability(string name)
	{
		if (_core != null && _cooldown != null)
		{
			Map map = Find(name);
			if (map != null)
			{
				return MapAvailability.Of(_core, _cooldown, map);
			}
		}
		return MapChooserAvailability.NotInPool;
	}

	internal void Attach(EndOfMapVoteManager manager, MapLister maps, PluginState state, MapCooldown cooldown, MapChooserConfig config, ISwiftlyCore core, ILogger logger)
	{
		Unwire();
		_logger = logger;
		_manager = manager;
		_maps = maps;
		_state = state;
		_cooldown = cooldown;
		_config = config;
		_core = core;
		manager.VoteChanged += ForwardVoteChanged;
		manager.PlayerVoted += ForwardPlayerVoted;
		state.NominationsChanged += ForwardNominationsChanged;
	}

	internal void Detach()
	{
		Unwire();
		_maps = null;
		_cooldown = null;
		_config = null;
		_core = null;
		ClearSubscribers();
	}

	private Map? Find(string name)
	{
		return _maps?.Maps.FirstOrDefault((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
	}

	private T? ConVar<T>(string name) where T : struct
	{
		return _core?.ConVar.Find<T>(name)?.Value;
	}

	private static MapChooserMap ToContract(Map map)
	{
		string text = map.Id?.Trim();
		object obj;
		if (!string.IsNullOrEmpty(text))
		{
			if (!text.StartsWith("ws:", StringComparison.OrdinalIgnoreCase))
			{
				obj = (long.TryParse(text, out var _) ? text : null);
			}
			else
			{
				string text2 = text;
				obj = text2.Substring(3, text2.Length - 3);
			}
		}
		else
		{
			obj = null;
		}
		string text3 = (string)obj;
		string mapName = ((text3 != null) ? null : (string.IsNullOrEmpty(text) ? map.Name : text));
		return new MapChooserMap(map.Name, mapName, text3, map.MinPlayers, map.MaxPlayers);
	}

	internal void ClearSubscribers()
	{
		this.VoteChanged = null;
		this.PlayerVoted = null;
		this.NominationsChanged = null;
	}

	private void Unwire()
	{
		if (_manager != null)
		{
			_manager.VoteChanged -= ForwardVoteChanged;
			_manager.PlayerVoted -= ForwardPlayerVoted;
			_manager = null;
		}
		if (_state != null)
		{
			_state.NominationsChanged -= ForwardNominationsChanged;
			_state = null;
		}
	}

	private void ForwardVoteChanged()
	{
		Raise(this.VoteChanged, "VoteChanged");
	}

	private void ForwardNominationsChanged()
	{
		Raise(this.NominationsChanged, "NominationsChanged");
	}

	private void Raise(Action? handlers, string eventName)
	{
		if (handlers == null)
		{
			return;
		}
		Delegate[] invocationList = handlers.GetInvocationList();
		foreach (Delegate obj in invocationList)
		{
			try
			{
				((Action)obj)();
			}
			catch (Exception ex)
			{
				LogSubscriberFault(ex, eventName, obj);
			}
		}
	}

	private void ForwardPlayerVoted(int playerSlot, string option)
	{
		Action<int, string> action = this.PlayerVoted;
		if (action == null)
		{
			return;
		}
		Delegate[] invocationList = action.GetInvocationList();
		foreach (Delegate obj in invocationList)
		{
			try
			{
				((Action<int, string>)obj)(playerSlot, option);
			}
			catch (Exception ex)
			{
				LogSubscriberFault(ex, "PlayerVoted", obj);
			}
		}
	}

	private void LogSubscriberFault(Exception ex, string eventName, Delegate handler)
	{
		_logger?.LogWarning(ex, "MapChooser: a {Event} subscriber ({Subscriber}) threw; the vote is unaffected.", eventName, handler.Method.DeclaringType?.FullName ?? handler.Method.Name);
	}
}
