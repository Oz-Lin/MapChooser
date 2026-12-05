using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using MapChooser.Dependencies;
using MapChooser.Menu;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.SchemaDefinitions;
using SwiftlyS2.Shared.Translation;

namespace MapChooser.Helpers;

public class EndOfMapVoteManager
{
	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly VoteManager _voteManager;

	private readonly MapLister _mapLister;

	private readonly MapCooldown _mapCooldown;

	private readonly ChangeMapManager _changeMapManager;

	private readonly ExtendManager _extendManager;

	private readonly MapChooserConfig _config;

	private readonly Dictionary<string, int> _votes = new Dictionary<string, int>();

	private readonly Dictionary<int, string> _playerVotes = new Dictionary<int, string>();

	private List<string> _mapsInVote = new List<string>();

	private bool _voteActive;

	private bool _changeImmediately;

	private DateTime _voteEndTime;

	private readonly HashSet<int> _playersReceivedMenu = new HashSet<int>();

	private int _voteSessionId;

	private readonly Dictionary<int, IMenu> _activeVoteMenus = new Dictionary<int, IMenu>();

	private IReadOnlyList<string> _ballot = Array.Empty<string>();

	private bool _voteScheduled;

	private string _voteOrigin = "unknown";

	private string _triggerDetails = "manual";

	private int _scheduleId;

	private int _extensionRound;

	private CancellationTokenSource? _voteTimer;

	private CancellationTokenSource? _scheduleTimer;

	private readonly Dictionary<int, ulong> _playerSessions = new Dictionary<int, ulong>();

	private bool _isRtvVote;

	private long _ozlinVoteDeadlineMs;

	private long _ozlinScheduledDeadlineMs;

	private List<string> _ozlinScheduledMaps;

	private int _ozlinScheduledDuration;

	public MapChooserMenus? Menus { get; set; }

	public bool IsVoteActive => _voteActive;

	public bool IsVoteScheduled => _voteScheduled;

	public int SecondsLeft
	{
		get
		{
			if (_voteActive)
			{
				long num = _ozlinVoteDeadlineMs - Environment.TickCount64;
				if (num > 0L)
				{
					return (int)((num + 999L) / 1000L);
				}
			}
			return 0;
		}
	}

	public int EligibleVoters
	{
		get
		{
			if (!_voteActive)
			{
				return 0;
			}
			return _core.PlayerManager.GetAllPlayers().Count(CanVote);
		}
	}

	public IReadOnlyList<string> VoteOptions
	{
		get
		{
			if (!_voteActive)
			{
				return Array.Empty<string>();
			}
			return _ballot;
		}
	}

	public int TotalVotes
	{
		get
		{
			if (!_voteActive)
			{
				return 0;
			}
			int num = 0;
			foreach (int value in _votes.Values)
			{
				num += value;
			}
			return num;
		}
	}

	public event Action? VoteChanged;

	public event Action<int, string>? PlayerVoted;

	public bool CanVote(IPlayer player)
	{
		if (player.IsValid && !player.IsFakeClient)
		{
			if (!_config.AllowSpectatorsToVote)
			{
				CCSPlayerController controller = player.Controller;
				return ((controller != null) ? new byte?(controller.TeamNum) : ((byte?)null)) > 1;
			}
			return true;
		}
		return false;
	}

	public int GetVoteCount(string option)
	{
		if (!_voteActive || option == null)
		{
			return 0;
		}
		return _votes.GetValueOrDefault(option);
	}

	public string? GetPlayerVote(int playerSlot)
	{
		if (!_voteActive || !_playerVotes.TryGetValue(playerSlot, out string value))
		{
			return null;
		}
		return value;
	}

	public EndOfMapVoteManager(ISwiftlyCore core, PluginState state, VoteManager voteManager, MapLister mapLister, MapCooldown mapCooldown, ChangeMapManager changeMapManager, ExtendManager extendManager, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_voteManager = voteManager;
		_mapLister = mapLister;
		_mapCooldown = mapCooldown;
		_changeMapManager = changeMapManager;
		_extendManager = extendManager;
		_config = config;
	}

	private bool IsMapInCooldownForVote(string mapName)
	{
		if (string.IsNullOrWhiteSpace(mapName))
		{
			return false;
		}
		if (mapName == "map_chooser.extend_option")
		{
			return false;
		}
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(mapName, StringComparison.OrdinalIgnoreCase));
		if (map != null)
		{
			return _mapCooldown.IsMapInCooldown(map);
		}
		return _mapCooldown.IsMapInCooldown(mapName);
	}

	public bool HasPlayerVoted(int playerSlot)
	{
		return _playerVotes.ContainsKey(playerSlot);
	}

	public void ResetVote()
	{
		bool voteActive = _voteActive;
		_voteTimer?.Cancel();
		_voteTimer = null;
		_scheduleTimer?.Cancel();
		_scheduleTimer = null;
		_voteSessionId++;
		_voteActive = false;
		_voteScheduled = false;
		_scheduleId++;
		_state.EofVoteHappening = false;
		_state.EofVoteCompleted = false;
		_isRtvVote = false;
		CloseOwnedMenus();
		_votes.Clear();
		_playerVotes.Clear();
		_playerSessions.Clear();
		_playersReceivedMenu.Clear();
		_mapsInVote.Clear();
		_activeVoteMenus.Clear();
		if (voteActive)
		{
			this.VoteChanged?.Invoke();
		}
	}

	public void StartVote(int voteDuration, int mapsToShow, bool changeImmediately = false, bool isRtv = false, string? triggerDetails = null)
	{
		if (_voteActive || _state.ExtensionVoteHappening || _state.MapSwitchInFlight || _state.MatchEnded)
		{
			return;
		}
		_voteSessionId++;
		_isRtvVote = isRtv;
		_voteOrigin = (isRtv ? "RTV" : ((triggerDetails != null) ? "automatic-EOF" : "manual"));
		_triggerDetails = triggerDetails ?? "manual";
		_extensionRound = _state.RoundsPlayed;
		_voteActive = true;
		_ozlinVoteDeadlineMs = Environment.TickCount64 + Math.Max(voteDuration, 0) * 1000L;
		_changeImmediately = changeImmediately;
		_state.EofVoteHappening = true;
		_votes.Clear();
		_playerVotes.Clear();
		_playerSessions.Clear();
		_playersReceivedMenu.Clear();
		string currentMapId = _core.Engine.GlobalVars.MapName.ToString();
		string currentWorkshopId = _core.Engine.WorkshopId;
		int playerCount = _core.PlayerManager.GetAllPlayers().Count((IPlayer p) => p.IsValid && !p.IsFakeClient);
		List<Map> allMaps = _mapLister.Maps.Where((Map m) => m.IsValidForPlayerCount(playerCount) && MapLoadability.CanLoad(_core, m)).ToList();
		string currentMapDisplayName = allMaps.FirstOrDefault((Map m) => MapAvailability.IsCurrentMap(m, currentMapId, currentWorkshopId))?.Name;
		allMaps = allMaps.Where((Map m) => !MapAvailability.IsCurrentMap(m, currentMapId, currentWorkshopId)).ToList();
		List<string> list = (from n in _state.Nominations.Values.Distinct()
			where !IsMapInCooldownForVote(n)
			select n).Where(delegate(string n)
		{
			Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(n, StringComparison.OrdinalIgnoreCase));
			return map != null && allMaps.Contains(map);
		}).ToList();
		if (!string.IsNullOrEmpty(currentMapDisplayName))
		{
			list = list.Where((string n) => !n.Equals(currentMapDisplayName, StringComparison.OrdinalIgnoreCase)).ToList();
		}
		Random random = new Random();
		_mapsInVote = new List<string>();
		if (list.Count >= mapsToShow)
		{
			_mapsInVote.AddRange(list.OrderBy((string x) => random.Next()).Take(mapsToShow));
		}
		else
		{
			_mapsInVote.AddRange(list);
			int count = mapsToShow - _mapsInVote.Count;
			List<Map> source = allMaps.Where((Map m) => !_mapsInVote.Contains(m.Name) && !_mapCooldown.IsMapInCooldown(m)).ToList();
			_mapsInVote.AddRange((from m in source
				select m.Name into x
				orderby random.Next()
				select x).Take(count));
		}
		if (_mapsInVote.Count < mapsToShow)
		{
			int count2 = mapsToShow - _mapsInVote.Count;
			List<string> source2 = (from m in allMaps
				where !_mapsInVote.Contains(m.Name) && !_mapCooldown.IsMapInCooldown(m)
				select m.Name).ToList();
			_mapsInVote.AddRange(source2.OrderBy((string x) => random.Next()).Take(count2));
		}
		if (CanOfferExtension())
		{
			_mapsInVote.Add("map_chooser.extend_option");
		}
		_mapsInVote = _mapsInVote.Where((string m) => !IsMapInCooldownForVote(m)).ToList();
		_ballot = _mapsInVote.AsReadOnly();
		foreach (string item in _mapsInVote)
		{
			_votes[item] = 0;
		}
		OzlinMoveExtensionToSlotOne(_mapsInVote);
		_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.vote.started"]);
		_voteEndTime = DateTime.Now.AddSeconds(voteDuration);
		_core.Logger.LogInformation("MapChooser: ballot started origin={Origin} session={Session} durationSeconds={Duration} options={Options} trigger={Trigger}", _voteOrigin, _voteSessionId, voteDuration, string.Join(",", _mapsInVote), _triggerDetails);
		RefreshVoteMenu(forceOpen: true);
		int generation = _voteSessionId;
		_voteTimer?.Cancel();
		_voteTimer = _core.Scheduler.DelayBySeconds(1f, delegate
		{
			RunVoteTimer(generation);
		});
		_core.Scheduler.StopOnMapChange(_voteTimer);
		this.VoteChanged?.Invoke();
	}

	public bool ScheduleCustomVote(List<string> maps, int countdownSeconds, int voteDuration)
	{
		if (_voteActive || _voteScheduled || _state.ExtensionVoteHappening || _state.MapSwitchInFlight || _state.MatchEnded)
		{
			return false;
		}
		_voteScheduled = true;
		_ozlinScheduledMaps = maps;
		_ozlinScheduledDuration = voteDuration;
		_ozlinScheduledDeadlineMs = Environment.TickCount64 + Math.Max(countdownSeconds, 0) * 1000L;
		CountDown(++_scheduleId, countdownSeconds, maps, voteDuration);
		return true;
	}

	private void CountDown(int scheduleId, int seconds, List<string> maps, int voteDuration)
	{
		if (scheduleId != _scheduleId || !_voteScheduled)
		{
			return;
		}
		if (_voteActive || seconds <= 0)
		{
			_voteScheduled = false;
			if (!_voteActive)
			{
				StartCustomVote(maps, voteDuration);
			}
			return;
		}
		_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.admin_vote.starting", new object[1] { seconds }]);
		_scheduleTimer = _core.Scheduler.DelayBySeconds(1f, delegate
		{
			CountDown(scheduleId, seconds - 1, maps, voteDuration);
		});
		_core.Scheduler.StopOnMapChange(_scheduleTimer);
	}

	public void StartCustomVote(List<string> maps, int voteDuration, bool changeImmediately = false)
	{
		if (_voteActive || _state.ExtensionVoteHappening || _state.MapSwitchInFlight || _state.MatchEnded)
		{
			return;
		}
		_voteSessionId++;
		_isRtvVote = false;
		_voteOrigin = "custom";
		_triggerDetails = "manual-custom";
		_voteActive = true;
		_ozlinVoteDeadlineMs = Environment.TickCount64 + Math.Max(voteDuration, 0) * 1000L;
		_extensionRound = _state.RoundsPlayed;
		_changeImmediately = changeImmediately;
		_state.EofVoteHappening = true;
		_votes.Clear();
		_playerVotes.Clear();
		_playerSessions.Clear();
		_playersReceivedMenu.Clear();
		_mapsInVote = maps.Where((string m) => !IsMapInCooldownForVote(m) && ((!(m == "map_chooser.extend_option")) ? IsExecutableMap(m) : CanOfferExtension())).Distinct().ToList();
		_ballot = _mapsInVote.AsReadOnly();
		foreach (string item in _mapsInVote)
		{
			_votes[item] = 0;
		}
		_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.vote.started"]);
		_voteEndTime = DateTime.Now.AddSeconds(voteDuration);
		_core.Logger.LogInformation("MapChooser: ballot started origin={Origin} session={Session} durationSeconds={Duration} options={Options} trigger={Trigger}", _voteOrigin, _voteSessionId, voteDuration, string.Join(",", _mapsInVote), _triggerDetails);
		RefreshVoteMenu(forceOpen: true);
		int generation = _voteSessionId;
		_voteTimer?.Cancel();
		_voteTimer = _core.Scheduler.DelayBySeconds(1f, delegate
		{
			RunVoteTimer(generation);
		});
		_core.Scheduler.StopOnMapChange(_voteTimer);
		this.VoteChanged?.Invoke();
	}

	private void RunVoteTimer(int sessionId)
	{
		if (!_voteActive || sessionId != _voteSessionId)
		{
			return;
		}
		if (SecondsLeft <= 0)
		{
			EndVote(sessionId);
			return;
		}
		RefreshVoteMenu();
		_voteTimer = _core.Scheduler.DelayBySeconds(1f, delegate
		{
			RunVoteTimer(sessionId);
		});
		_core.Scheduler.StopOnMapChange(_voteTimer);
	}

	private void RefreshVoteMenu(bool forceOpen = false)
	{
		if (!_voteActive)
		{
			return;
		}
		PruneVotes();
		foreach (IPlayer item in from p in _core.PlayerManager.GetAllPlayers()
			where p.IsValid
			select p)
		{
			IMenuSession session = _core.Menu.GetSession(item);
			bool flag = session?.Menu.Tag?.ToString() == "EofVoteMenu";
			if (!CanVote(item))
			{
				if (flag)
				{
					session.Dismiss();
					_activeVoteMenus.Remove(item.Slot);
				}
			}
			else if (!_playerVotes.ContainsKey(item.Slot) && (forceOpen || !_playersReceivedMenu.Contains(item.Slot)))
			{
				OpenVoteMenu(item);
			}
		}
	}

	public IMenu? BuildBallot(IPlayer player)
	{
		if (!_voteActive || !CanVote(player))
		{
			return null;
		}
		_playersReceivedMenu.Add(player.Slot);
		int generation = _voteSessionId;
		ulong session = player.SessionId;
		_playerSessions[player.Slot] = session;
		IMenu menu = new EndOfMapVoteMenu(_core, _mapCooldown).Build(player, _mapsInVote, delegate(IPlayer voter, string option)
		{
			if (generation == _voteSessionId && voter.SessionId == session)
			{
				RegisterVote(voter, option);
			}
		}, _config.DisableVoteMenuExit);
		_activeVoteMenus[player.Slot] = menu;
		return menu;
	}

	public void OpenVoteMenu(IPlayer player)
	{
		IMenu menu = BuildBallot(player);
		if (menu != null)
		{
			if (_config.DisableVoteMenuExit || Menus == null)
			{
				menu.Open(player);
			}
			else
			{
				Menus.Open(player, menu);
			}
		}
	}

	private void RegisterVote(IPlayer player, string map)
	{
		if (SecondsLeft != 0 && _voteActive && CanVote(player) && _votes.ContainsKey(map) && (!(map == "map_chooser.extend_option") || CanOfferExtension()))
		{
			int slot = player.Slot;
			if (_playerVotes.ContainsKey(slot))
			{
				_votes[_playerVotes[slot]]--;
			}
			_playerVotes[slot] = map;
			_votes[map]++;
			ILocalizer playerLocalizer = _core.Translation.GetPlayerLocalizer(player);
			string text = ((map == "map_chooser.extend_option") ? playerLocalizer["map_chooser.extend_option"] : map);
			if (_config.AnnounceVotes)
			{
				int valueOrDefault = _votes.GetValueOrDefault(map, 0);
				_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.vote.player_voted", new object[3]
				{
					player.Controller?.PlayerName ?? "Unknown",
					text,
					valueOrDefault
				}]);
			}
			else
			{
				player.SendChat(playerLocalizer["map_chooser.prefix"] + " " + playerLocalizer["map_chooser.vote.you_voted", new object[1] { text }]);
			}
			IMenuSession session = _core.Menu.GetSession(player);
			if (session?.Menu.Tag?.ToString() == "EofVoteMenu")
			{
				session.Dismiss();
				_activeVoteMenus.Remove(slot);
			}
			this.VoteChanged?.Invoke();
			this.PlayerVoted?.Invoke(slot, map);
		}
	}

	public void RemoveMapVote(IPlayer player)
	{
		if (_voteActive)
		{
			int slot = player.Slot;
			if (_playerVotes.ContainsKey(slot))
			{
				string key = _playerVotes[slot];
				_votes[key]--;
				_playerVotes.Remove(slot);
				this.VoteChanged?.Invoke();
			}
		}
	}

	public void CancelVote()
	{
		if (_voteActive)
		{
			_voteActive = false;
			_state.EofVoteHappening = false;
			_isRtvVote = false;
			_voteSessionId++;
			_voteTimer?.Cancel();
			_voteTimer = null;
			CloseOwnedMenus();
			_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.rtv.vote_cancelled"]);
			_votes.Clear();
			_playerVotes.Clear();
			_playerSessions.Clear();
			_playersReceivedMenu.Clear();
			_activeVoteMenus.Clear();
			this.VoteChanged?.Invoke();
		}
	}

	public void ForceEnd()
	{
		if (_voteActive)
		{
			EndVote(_voteSessionId);
		}
	}

	private void EndVote(int sessionId)
	{
		if (!_voteActive || sessionId != _voteSessionId)
		{
			return;
		}
		string text = "no-executable-result";
		try
		{
			PruneVotes();
			_state.EofVoteCompleted = true;
			if (_isRtvVote)
			{
				_voteManager.Clear();
			}
			if (_isRtvVote && _playerVotes.Count == 0)
			{
				text = "rtv-no-votes";
				_state.EofVoteCompleted = false;
				_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.rtv.vote_failed_no_votes"]);
				_state.RtvCooldownEndTime = DateTime.Now.AddSeconds(_config.Rtv.VoteCooldownTime);
				return;
			}
			if (_state.MapChangeScheduled && !string.IsNullOrEmpty(_state.NextMap))
			{
				text = "preserved-next-map:" + _state.NextMap;
				return;
			}
			List<KeyValuePair<string, int>> list = (from v in _votes.Where<KeyValuePair<string, int>>(delegate(KeyValuePair<string, int> v)
				{
					if (!(v.Key == "map_chooser.extend_option"))
					{
						return IsExecutableMap(v.Key);
					}
					return v.Value > 0 && CanOfferExtension();
				})
				orderby v.Value descending
				select v).ToList();
			if (_votes.ContainsKey("map_chooser.extend_option") && !list.Any((KeyValuePair<string, int> v) => v.Key == "map_chooser.extend_option"))
			{
				_core.Logger.LogInformation("MapChooser: expired/unavailable extension removed from final tally; preserving valid map votes.");
			}
			foreach (KeyValuePair<string, int> item in list)
			{
				string key = item.Key;
				if (key == "map_chooser.extend_option")
				{
					ExtensionResult extensionResult = _extendManager.ExtendMap(_isRtvVote ? _config.Rtv.ExtendTimeStep : _config.EndOfMap.ExtendTimeStep, _isRtvVote ? _config.Rtv.ExtendRoundStep : _config.EndOfMap.ExtendRoundStep, _isRtvVote ? _config.Rtv.RoundBased : _config.EndOfMap.RoundBased);
					if (extensionResult != ExtensionResult.Unavailable)
					{
						if (_isRtvVote && extensionResult == ExtensionResult.Applied)
						{
							MapChooser.OzlinClearCooldownAfterExtension(_state);
						}
						text = "extension:" + extensionResult;
						_state.EofVoteCompleted = false;
						return;
					}
				}
				else
				{
					bool changeImmediately = _changeImmediately || _state.MatchEnded;
					if (_changeMapManager.ScheduleMapChange(key, changeImmediately, _isRtvVote) || _config.CompatibilityDryRun)
					{
						text = "map:" + key;
						_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer["map_chooser.vote.ended", new object[2] { key, item.Value }]);
						return;
					}
				}
			}
			_state.EofVoteCompleted = false;
			_core.Logger.LogWarning("MapChooser: ballot has no executable result; match-end may use the configured cycle fallback.");
		}
		finally
		{
			try
			{
				_core.Logger.LogInformation("MapChooser: ballot ended origin={Origin} session={Session} outcome={Outcome} tally={Tally} trigger={Trigger} current={Current}", _voteOrigin, sessionId, text, string.Join(",", _votes.Select<KeyValuePair<string, int>, string>((KeyValuePair<string, int> x) => $"{x.Key}:{x.Value}")), _triggerDetails, AutomaticVoteDiagnostics.Describe(_core, _state, _config));
			}
			catch
			{
			}
			_voteActive = false;
			_state.EofVoteHappening = false;
			_isRtvVote = false;
			_voteSessionId++;
			_voteTimer?.Cancel();
			_voteTimer = null;
			CloseOwnedMenus();
			_votes.Clear();
			_playerVotes.Clear();
			_playerSessions.Clear();
			_playersReceivedMenu.Clear();
			_activeVoteMenus.Clear();
			this.VoteChanged?.Invoke();
		}
	}

	private bool IsExecutableMap(string name)
	{
		Map map = _mapLister.Maps.FirstOrDefault((Map m) => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
		if (map != null)
		{
			return MapLoadability.CanLoad(_core, map);
		}
		return false;
	}

	private bool CanOfferExtension()
	{
		if ((_isRtvVote ? _config.Rtv.AllowExtend : _config.EndOfMap.AllowExtend) && ((_isRtvVote ? _config.Rtv.RoundBased : _config.EndOfMap.RoundBased) || _extensionRound == _state.RoundsPlayed))
		{
			return _extendManager.CanExtend(_isRtvVote ? _config.Rtv.ExtendTimeStep : _config.EndOfMap.ExtendTimeStep, _isRtvVote ? _config.Rtv.ExtendRoundStep : _config.EndOfMap.ExtendRoundStep, _isRtvVote ? _config.Rtv.RoundBased : _config.EndOfMap.RoundBased);
		}
		return false;
	}

	public void OnRoundEnded()
	{
		if (_voteActive && !(_isRtvVote ? _config.Rtv.RoundBased : _config.EndOfMap.RoundBased) && _mapsInVote.Remove("map_chooser.extend_option"))
		{
			_votes.Remove("map_chooser.extend_option");
			KeyValuePair<int, string>[] array = _playerVotes.Where<KeyValuePair<int, string>>((KeyValuePair<int, string> x) => x.Value == "map_chooser.extend_option").ToArray();
			foreach (KeyValuePair<int, string> keyValuePair in array)
			{
				_playerVotes.Remove(keyValuePair.Key);
			}
			CloseOwnedMenus();
			_activeVoteMenus.Clear();
			_playersReceivedMenu.Clear();
			RefreshVoteMenu(forceOpen: true);
			this.VoteChanged?.Invoke();
		}
	}

	public void RemovePlayer(int slot)
	{
		if (_playerVotes.Remove(slot, out string value) && _votes.ContainsKey(value))
		{
			_votes[value] = Math.Max(0, _votes[value] - 1);
		}
		_playerSessions.Remove(slot);
		_playersReceivedMenu.Remove(slot);
		_activeVoteMenus.Remove(slot);
		if (_voteActive)
		{
			this.VoteChanged?.Invoke();
		}
	}

	private void PruneVotes()
	{
		Dictionary<int, ulong> dictionary = _core.PlayerManager.GetAllPlayers().Where(CanVote).ToDictionary((IPlayer p) => p.Slot, (IPlayer p) => p.SessionId);
		KeyValuePair<int, ulong>[] array = _playerSessions.ToArray();
		for (int num = 0; num < array.Length; num++)
		{
			KeyValuePair<int, ulong> keyValuePair = array[num];
			if (!dictionary.TryGetValue(keyValuePair.Key, out var value) || value != keyValuePair.Value)
			{
				RemovePlayer(keyValuePair.Key);
			}
		}
	}

	private void CloseOwnedMenus()
	{
		try
		{
			if (_activeVoteMenus.Count == 0)
			{
				return;
			}
			foreach (IPlayer item in from p in _core.PlayerManager.GetAllPlayers()
				where p.IsValid
				select p)
			{
				if (_activeVoteMenus.TryGetValue(item.Slot, out IMenu value) && _playerSessions.TryGetValue(item.Slot, out var value2) && value2 == item.SessionId)
				{
					IMenuSession session = _core.Menu.GetSession(item);
					if (session?.Menu == value)
					{
						session.Dismiss();
					}
				}
			}
		}
		catch (Exception exception)
		{
			_core.Logger.LogWarning(exception, "MapChooser: ballot menu cleanup during lifecycle transition");
		}
	}

	private static void OzlinMoveExtensionToSlotOne(List<string> maps)
	{
		int num = maps.IndexOf("map_chooser.extend_option");
		if (num > 0)
		{
			maps.RemoveAt(num);
			maps.Insert(0, "map_chooser.extend_option");
		}
	}

	internal void OzlinCheckVoteDeadline()
	{
		if (_voteScheduled && Environment.TickCount64 >= _ozlinScheduledDeadlineMs)
		{
			CountDown(_scheduleId, 0, _ozlinScheduledMaps, _ozlinScheduledDuration);
		}
		if (_voteActive && SecondsLeft == 0)
		{
			ForceEnd();
		}
	}

	internal ChangeMapManager OzlinGetChangeMapManager()
	{
		return _changeMapManager;
	}
}
