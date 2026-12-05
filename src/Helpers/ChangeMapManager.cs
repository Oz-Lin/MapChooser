using System;
using System.Linq;
using System.Threading;
using MapChooser.Dependencies;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using Ozlin.MapChooser.Notice;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Services;

namespace MapChooser.Helpers;

public class ChangeMapManager
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapLister _mapLister;

	private readonly MapChooserConfig _config;

	private CancellationTokenSource? _pendingChange;

	private int _changeGeneration;

	private long _ozlinSwitchDeadlineMs;

	internal bool OzlinAutomaticSwitchBlocked;

	private WorkshopNotice _ozlinWorkshopNotice;

	private string _ozlinNoticePendingMap;

	public Action<string>? RejectedMapFallback { get; set; }

	public ChangeMapManager(ISwiftlyCore core, PluginState state, MapLister mapLister, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_mapLister = mapLister;
		_config = config;
	}

	public bool ScheduleMapChange(string mapName, bool changeImmediately = false, bool isRtv = false)
	{
		if (_config.CompatibilityDryRun)
		{
			_core.Logger.LogInformation("MapChooser PREVIEW: map change to {Map}, immediate={Immediate}, rtv={Rtv}; no state or engine command changed.", mapName, changeImmediately, isRtv);
			_core.PlayerManager.SendChat("[MapChooser PREVIEW] Would select " + mapName + "; no map change was scheduled.");
			return false;
		}
		if (_state.MapSwitchInFlight)
		{
			return false;
		}
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(mapName, StringComparison.OrdinalIgnoreCase));
		if (map == null || !MapLoadability.CanLoad(_core, map))
		{
			_core.Logger.LogWarning("MapChooser: refused unavailable map '{Map}'; existing selection and switch state unchanged.", mapName);
			return false;
		}
		_state.NextMap = mapName;
		_state.MapChangeScheduled = true;
		_state.ChangeMapImmediately = changeImmediately;
		_state.IsRtv = isRtv;
		bool flag = changeImmediately || _state.MatchEnded;
		_state.QueuedRoundEndChange = OzlinAllowRoundEnd(!flag && isRtv, this);
		if (_config.DetailedLogging)
		{
			_core.Logger.LogInformation("MapChooser: ScheduleMapChange map={Map} immediate={Immediate} isRtv={IsRtv} matchEnded={MatchEnded} -> {Action}", mapName, changeImmediately, isRtv, _state.MatchEnded, flag ? "ChangeMap" : "QueuedRoundEnd");
		}
		if (flag)
		{
			ChangeMap();
		}
		else
		{
			_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.next_map_announced", new object[1] { mapName }]);
		}
		if (!_state.MapSwitchInFlight)
		{
			return _state.MapChangeScheduled;
		}
		return true;
	}

	public void ChangeMap()
	{
		if (_config.CompatibilityDryRun)
		{
			_core.Logger.LogInformation("MapChooser PREVIEW: suppressed ChangeMap to {Map}; no nextlevel, changelevel or workshop command sent.", _state.NextMap ?? "<none>");
		}
		else
		{
			if (_state.MapSwitchInFlight)
			{
				return;
			}
			if (string.IsNullOrEmpty(_state.NextMap))
			{
				if (_config.DetailedLogging)
				{
					_core.Logger.LogInformation("MapChooser: ChangeMap aborted — NextMap is empty.");
				}
				return;
			}
			string mapName = _state.NextMap;
			Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(mapName, StringComparison.OrdinalIgnoreCase));
			if (map != null && MapLoadability.CanLoad(_core, map))
			{
				int num = Math.Max(0, _state.IsRtv ? _config.Rtv.ChangeMapDelay : _config.EndOfMap.ChangeMapDelay);
				_ozlinNoticePendingMap = mapName;
				ClearSelection();
				_state.MapSwitchInFlight = true;
				_ozlinSwitchDeadlineMs = Environment.TickCount64 + 180000L;
				_pendingChange?.Cancel();
				int generation = ++_changeGeneration;
				try
				{
					_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.changing_map", new object[2] { map.Name, num }]);
					_pendingChange = _core.Scheduler.DelayBySeconds(num, delegate
					{
						if (generation != _changeGeneration)
						{
							return;
						}
						_changeGeneration++;
						_pendingChange = null;
						bool flag = false;
						try
						{
							if (_config.CompatibilityDryRun)
							{
								_core.Logger.LogInformation("MapChooser PREVIEW: cancelled pending engine map change to {Map}.", map.Name);
								_state.MapSwitchInFlight = false;
							}
							else
							{
								IEngineService engine = _core.Engine;
								string target;
								bool workshop;
								if (engine == null)
								{
									_core.Logger.LogWarning("MapChooser: engine unavailable for '{Map}'; switch guard released, no command sent.", map.Name);
									_state.MapSwitchInFlight = false;
								}
								else if (!MapLoadability.TryGetTarget(map, out target, out workshop) || (!workshop && !engine.IsMapValid(target)))
								{
									_state.MapSwitchInFlight = false;
									_core.Logger.LogWarning("MapChooser: delayed target '{Map}' is unavailable; no command sent, trying the configured cycle fallback.", map.Name);
									RejectedMapFallback?.Invoke(map.Name);
								}
								else
								{
									flag = true;
									engine.ExecuteCommand("nextlevel " + target);
									engine.ExecuteCommand(workshop ? ("host_workshop_map " + target) : ("changelevel " + target));
									if (workshop)
									{
										_ozlinWorkshopNotice.Arm(target, _changeGeneration, Environment.TickCount64);
									}
								}
							}
						}
						catch (Exception exception2)
						{
							_state.MapSwitchInFlight = flag;
							_core.Logger.LogError(exception2, "MapChooser: map change error for {Map}; commandAttempted={Attempted}, inspect engine state before retrying", map.Name, flag);
						}
					});
					_core.Scheduler.StopOnMapChange(_pendingChange);
					return;
				}
				catch (Exception exception)
				{
					_changeGeneration++;
					_pendingChange?.Cancel();
					_pendingChange = null;
					_state.MapSwitchInFlight = false;
					_core.Logger.LogError(exception, "MapChooser: could not schedule map change to {Map}; switch guard released", map.Name);
					return;
				}
			}
			ClearSelection();
			_core.Logger.LogWarning("MapChooser: aborted unavailable map '{Map}' before scheduling; switch guard released.", mapName);
		}
	}

	private void ClearSelection()
	{
		_state.NextMap = null;
		_state.MapChangeScheduled = false;
		_state.ChangeMapImmediately = false;
		_state.QueuedRoundEndChange = false;
		_state.IsRtv = false;
		_state.MapSwitchInFlight = false;
	}

	public void CancelPending()
	{
		_ozlinSwitchDeadlineMs = 0L;
		_changeGeneration++;
		_pendingChange?.Cancel();
		_pendingChange = null;
		_state.MapSwitchInFlight = false;
	}

	internal void OzlinCheckSwitchDeadline()
	{
		_ozlinWorkshopNotice.Poll(_core, _changeGeneration, _state.MapSwitchInFlight, _ozlinSwitchDeadlineMs);
		if (_state.MapSwitchInFlight && _ozlinSwitchDeadlineMs != 0L && Environment.TickCount64 >= _ozlinSwitchDeadlineMs)
		{
			CancelPending();
			OzlinAutomaticSwitchBlocked = true;
			_core.Logger.LogWarning("MapChooser: no map load within 180 seconds of scheduling. Automatic switching paused until the next map; no retry or restart was issued. Manual recovery is available.");
		}
	}

	internal static bool OzlinAllowRoundEnd(bool P_0, ChangeMapManager P_1)
	{
		return P_0 & !P_1._config.Rtv.TwoStage;
	}

	internal string OzlinGetScheduledMapName()
	{
		if (_state.MapSwitchInFlight)
		{
			return _ozlinNoticePendingMap;
		}
		return _state.NextMap;
	}
}
