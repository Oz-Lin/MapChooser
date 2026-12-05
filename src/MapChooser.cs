using System;
using System.Collections.Generic;
using System.Threading;
using MapChooser.Api;
using MapChooser.Commands;
using MapChooser.Contract;
using MapChooser.Dependencies;
using MapChooser.Helpers;
using MapChooser.Menu;
using MapChooser.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Commands;
using SwiftlyS2.Shared.Convars;
using SwiftlyS2.Shared.Events;
using SwiftlyS2.Shared.GameEventDefinitions;
using SwiftlyS2.Shared.Menu;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Players;
using SwiftlyS2.Shared.Plugins;

namespace MapChooser;

[PluginMetadata(Id = "MapChooser", Version = "1.5.0-ozlin.3-test-notices1-extendrtv1", Name = "Map Chooser", Author = "aga", Description = "Map chooser plugin for SwiftlyS2")]
public sealed class MapChooser : BasePlugin
{
	private MapChooserConfig _config = new MapChooserConfig();

	private MapsConfig _mapsConfig = new MapsConfig();

	private PluginState _state = new PluginState();

	private MapLister _mapLister = new MapLister();

	private MapCooldown _mapCooldown;

	private ChangeMapManager _changeMapManager;

	private VoteManager _rtvVoteManager;

	private VoteManager _extVoteManager;

	private EndOfMapVoteManager _eofManager;

	private ExtendManager _extendManager;

	private VipExtendVoteManager _vipExtendManager;

	private AdminExtendCommand _adminExtendCmd;

	private NumericMenuCompatibility? _numericMenus;

	private MapChooserMenus _menus;

	private MapCycleManager _cycleManager;

	private MenuCommand _menuCmd;

	private RtvCommand _rtvCmd;

	private UnRtvCommand _unRtvCmd;

	private NominateCommand _nominateCmd;

	private TimeleftCommand _timeleftCmd;

	private NextmapCommand _nextmapCmd;

	private VotemapCommand _votemapCmd;

	private RevoteCommand _revoteCmd;

	private SetNextMapCommand _setNextMapCmd;

	private ExtendCommand _extendCmd;

	private AdminMapsVoteCommand _adminMapsVoteCmd;

	private AdminChangeMapCommand _adminChangeMapCmd;

	private MapListCommand _mapListCmd;

	private AddMapCommand _addMapCmd;

	private RemoveMapCommand _removeMapCmd;

	private CancellationTokenSource? _checkVoteTimer;

	private bool _currentMapStateInitialized;

	private bool _mapIdentityInitialized;

	private bool _initializationWarningLogged;

	private bool _matchEndHandled;

	private readonly List<Guid> _commandRegistrations = new List<Guid>();

	private readonly Dictionary<string, string> _registeredAliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private readonly MapChooserApi _api = new MapChooserApi();

	public MapChooser(ISwiftlyCore core)
		: base(core)
	{
	}

	public override void ConfigureSharedInterface(IInterfaceManager interfaceManager)
	{
		_api.ClearSubscribers();
		interfaceManager.AddSharedInterface<IMapChooserApi, MapChooserApi>("MapChooser.Api.v1", _api);
	}

	public override void Load(bool hotReload)
	{
		base.Core.Configuration.InitializeJsonWithModel<MapChooserConfig>("config.jsonc", "MapChooser").Configure(delegate(IConfigurationBuilder builder)
		{
			builder.AddJsonFile("config.jsonc", optional: false, reloadOnChange: true);
		});
		base.Core.Configuration.InitializeJsonWithModel<MapsConfig>("maps.jsonc", "MapChooserMaps").Configure(delegate(IConfigurationBuilder builder)
		{
			builder.AddJsonFile("maps.jsonc", optional: false, reloadOnChange: true);
		});
		_config = base.Core.Configuration.Manager.GetSection("MapChooser").Get<MapChooserConfig>() ?? new MapChooserConfig();
		_numericMenus = new NumericMenuCompatibility(base.Core, _config.NumericMenuCompatibility);
		_mapsConfig = base.Core.Configuration.Manager.GetSection("MapChooserMaps").Get<MapsConfig>() ?? new MapsConfig();
		_mapLister.UpdateMaps(_mapsConfig.Maps);
		_mapCooldown = new MapCooldown(base.Core, _config);
		_changeMapManager = new ChangeMapManager(base.Core, _state, _mapLister, _config);
		_rtvVoteManager = new VoteManager();
		_extVoteManager = new VoteManager();
		_extendManager = new ExtendManager(base.Core, _state, _config);
		_eofManager = new EndOfMapVoteManager(base.Core, _state, _rtvVoteManager, _mapLister, _mapCooldown, _changeMapManager, _extendManager, _config);
		_vipExtendManager = new VipExtendVoteManager(base.Core, _state, _extendManager, _config);
		_adminExtendCmd = new AdminExtendCommand(base.Core, _state, _extendManager, _config);
		_menus = new MapChooserMenus(base.Core, _config, _eofManager);
		_eofManager.Menus = _menus;
		_api.Attach(_eofManager, _mapLister, _state, _mapCooldown, _config, base.Core, base.Core.Logger);
		string configPath = base.Core.Configuration.GetConfigPath("maps.jsonc");
		_cycleManager = new MapCycleManager(base.Core, _state, _mapLister, _changeMapManager, _config, configPath);
		_changeMapManager.RejectedMapFallback = delegate(string rejected)
		{
			if (_config.Cycle.Enabled && _state.MatchEnded)
			{
				_cycleManager.TriggerCycleChange(rejected);
			}
		};
		_currentMapStateInitialized = false;
		_mapIdentityInitialized = false;
		_initializationWarningLogged = false;
		_matchEndHandled = false;
		_state.ExtendsLeft = _config.EndOfMap.ExtendLimit;
		_state.NextEofVotePossibleRound = 0;
		_state.NextEofVotePossibleTime = 0f;
		_state.RoundsPlayed = 0;
		IConVar<int> conVar = base.Core.ConVar.Find<int>("mp_warmup_period");
		_state.WarmupRunning = conVar != null && conVar.Value == 1;
		_menuCmd = new MenuCommand(base.Core, _menus);
		_rtvCmd = new RtvCommand(base.Core, _state, _rtvVoteManager, _eofManager, _config);
		_unRtvCmd = new UnRtvCommand(base.Core, _state, _rtvVoteManager, _eofManager, _config);
		_nominateCmd = new NominateCommand(base.Core, _state, _mapLister, _mapCooldown, _config, _menus);
		_timeleftCmd = new TimeleftCommand(base.Core, _state, _config);
		_nextmapCmd = new NextmapCommand(base.Core, _state, _cycleManager, _config);
		_votemapCmd = new VotemapCommand(base.Core, _state, _mapLister, _mapCooldown, _changeMapManager, _config);
		_revoteCmd = new RevoteCommand(base.Core, _state, _eofManager, _config, _vipExtendManager);
		_setNextMapCmd = new SetNextMapCommand(base.Core, _state, _mapLister, _changeMapManager, _menus);
		_extendCmd = new ExtendCommand(base.Core, _state, _extVoteManager, _extendManager, _config);
		_adminMapsVoteCmd = new AdminMapsVoteCommand(base.Core, _state, _mapLister, _eofManager, _config, _menus);
		_adminChangeMapCmd = new AdminChangeMapCommand(base.Core, _state, _mapLister, _changeMapManager, _menus);
		_mapListCmd = new MapListCommand(base.Core, _mapLister, _mapCooldown);
		_addMapCmd = new AddMapCommand(base.Core, _cycleManager);
		_removeMapCmd = new RemoveMapCommand(base.Core, _cycleManager);
		_menus.SetPage("mapchooser.eof-vote", _revoteCmd.BuildMenu);
		_menus.SetPage("mapchooser.nominate", _nominateCmd.BuildMenu);
		_menus.SetPage("mapchooser.admin-change-map", _adminChangeMapCmd.BuildMenu);
		_menus.SetPage("mapchooser.set-next-map", _setNextMapCmd.BuildMenu);
		_menus.SetPage("mapchooser.admin-maps-vote", _adminMapsVoteCmd.BuildMenu);
		_menus.SetPage("mapchooser.cycle", BuildCycleMenu);
		RegisterCommands("Diagnostics", "mc_diag", ExecuteDiagnostic);
		RegisterCommands("Menu", _config.Commands.Menu, _menuCmd.Execute);
		RegisterCommands("Rtv", _config.Commands.Rtv, _rtvCmd.Execute);
		RegisterCommands("UnRtv", _config.Commands.UnRtv, _unRtvCmd.Execute);
		RegisterCommands("Nominate", _config.Commands.Nominate, _nominateCmd.Execute);
		RegisterCommands("Timeleft", _config.Commands.Timeleft, _timeleftCmd.Execute);
		RegisterCommands("Nextmap", _config.Commands.Nextmap, _nextmapCmd.Execute);
		RegisterCommands("Votemap", _config.Commands.Votemap, _votemapCmd.Execute);
		RegisterCommands("Revote", _config.Commands.Revote, _revoteCmd.Execute);
		RegisterCommands("SetNextMap", _config.Commands.SetNextMap, _setNextMapCmd.Execute, _config.SetNextMapPermission);
		RegisterCommands("Extend", _config.Commands.Extend, _extendCmd.Execute);
		if (_config.AdminExtend.Enabled && !string.IsNullOrWhiteSpace(_config.AdminExtend.Permission))
		{
			RegisterCommands("AdminExtend", _config.Commands.AdminExtend, _adminExtendCmd.Execute, _config.AdminExtend.Permission);
		}
		if (_config.VipExtend.Enabled && !string.IsNullOrWhiteSpace(_config.VipExtend.Permission))
		{
			RegisterCommands("VipExtend", _config.Commands.VipExtend, delegate(ICommandContext context)
			{
				if (_eofManager.IsVoteScheduled)
				{
					context.Reply(base.Core.Localizer["map_chooser.extension.busy"]);
				}
				else
				{
					_vipExtendManager.Execute(context);
				}
			}, _config.VipExtend.Permission);
		}
		RegisterCommands("MapsVote", _config.Commands.MapsVote, _adminMapsVoteCmd.Execute, _config.MapsVotePermission);
		RegisterCommands("ChangeMap", _config.Commands.ChangeMap, _adminChangeMapCmd.Execute, _config.ChangeMapPermission);
		RegisterCommands("MapList", _config.Commands.MapList, _mapListCmd.Execute);
		RegisterCommands("AddMap", _config.Commands.AddMap, _addMapCmd.Execute, _config.Cycle.AddMapPermission);
		RegisterCommands("RemoveMap", _config.Commands.RemoveMap, _removeMapCmd.Execute, _config.Cycle.RemoveMapPermission);
		RegisterCommands("CycleMenu", _config.Commands.CycleMenu, ExecuteCycleMenu, _config.Cycle.CycleMenuPermission);
		base.Core.GameEvent.HookPost<EventRoundEnd>(OnRoundEnd);
		base.Core.GameEvent.HookPost<EventRoundStart>(OnRoundStart);
		base.Core.GameEvent.HookPost<EventRoundAnnounceWarmup>(OnAnnounceWarmup);
		base.Core.GameEvent.HookPost<EventWarmupEnd>(OnWarmupEnd);
		base.Core.GameEvent.HookPost<EventCsWinPanelMatch>(OnWinPanelMatch);
		base.Core.GameEvent.HookPost<EventGamePhaseChanged>(OnGamePhaseChanged);
		base.Core.GameEvent.HookPost<EventRoundAnnounceMatchStart>(OnMatchStart);
		base.Core.GameEvent.HookPost<EventRoundAnnounceMatchPoint>(OnMatchPoint);
		base.Core.Event.OnMapLoad += OnMapLoad;
		base.Core.Event.OnMapUnload += OnMapUnload;
		base.Core.Event.OnClientDisconnected += OnClientDisconnected;
		RestartAutomatedVoteTimer();
	}

	private void RestartAutomatedVoteTimer()
	{
		_checkVoteTimer?.Cancel();
		_checkVoteTimer = base.Core.Scheduler.DelayAndRepeatBySeconds(1f, 1f, delegate
		{
			CheckAutomatedVote();
		});
		base.Core.Scheduler.StopOnMapChange(_checkVoteTimer);
	}

	private void OnMapLoad(IOnMapLoadEvent @event)
	{
		if (@event.MapName != null && !string.IsNullOrEmpty(@event.MapName))
		{
			ChangeMapManager changeMapManager = _changeMapManager;
			if (changeMapManager != null)
			{
				changeMapManager.CancelPending();
				_changeMapManager.OzlinAutomaticSwitchBlocked = false;
			}
			_eofManager?.ResetVote();
			_vipExtendManager?.Reset();
			_extendManager?.Reset();
			_votemapCmd?.Clear();
			_state.MapChangeScheduled = false;
			_state.EofVoteHappening = false;
			_state.NextMap = null;
			_state.RoundsPlayed = 0;
			_state.MapSwitchInFlight = false;
			_state.MapStartTime = 0f;
			_state.MapClockInitialized = false;
			_currentMapStateInitialized = false;
			_mapIdentityInitialized = false;
			_initializationWarningLogged = false;
			_matchEndHandled = false;
			_state.RtvCooldownEndTime = null;
			_state.IsRtv = false;
			_state.ChangeMapImmediately = false;
			_state.QueuedRoundEndChange = false;
			_rtvVoteManager?.Clear();
			_extVoteManager?.Clear();
			_nominateCmd?.Clear();
			_state.ExtendsLeft = _config.EndOfMap.ExtendLimit;
			_state.NextEofVotePossibleRound = 0;
			_state.NextEofVotePossibleTime = 0f;
			_state.MatchEnded = false;
			_state.EofVoteCompleted = false;
			string workshopId = "";
			_cycleManager.OnMapStart(@event.MapName, workshopId);
			RestartAutomatedVoteTimer();
		}
	}

	private HookResult OnRoundStart(EventRoundStart @event)
	{
		CheckAutomatedVote();
		return HookResult.Continue;
	}

	private HookResult OnAnnounceWarmup(EventRoundAnnounceWarmup @event)
	{
		_state.WarmupRunning = true;
		_currentMapStateInitialized = false;
		_state.MapStartTime = 0f;
		_state.MapClockInitialized = false;
		_eofManager?.ResetVote();
		_vipExtendManager?.Reset();
		_rtvVoteManager?.Clear();
		_extVoteManager?.Clear();
		return HookResult.Continue;
	}

	private HookResult OnWarmupEnd(EventWarmupEnd @event)
	{
		_currentMapStateInitialized = false;
		_state.WarmupRunning = false;
		try
		{
			_state.MapClockInitialized = base.Core.TryGetEngineSnapshot(out string _, out string _, out float currentTime) && float.IsFinite(currentTime) && currentTime >= 0f;
			_state.MapStartTime = (_state.MapClockInitialized ? currentTime : 0f);
		}
		catch
		{
			_state.MapStartTime = 0f;
			_state.MapClockInitialized = false;
		}
		return HookResult.Continue;
	}

	private HookResult OnMatchStart(EventRoundAnnounceMatchStart @event)
	{
		if (_currentMapStateInitialized && ShouldKeepVoteOnMatchAnnouncement(_state.MapStartTime, MapLifecycle.TryRead(base.Core)))
		{
			return HookResult.Continue;
		}
		_state.MatchEnded = false;
		_matchEndHandled = false;
		_currentMapStateInitialized = false;
		_eofManager?.ResetVote();
		_vipExtendManager?.Reset();
		_extendManager?.Reset();
		_votemapCmd?.Clear();
		_state.RoundsPlayed = 0;
		try
		{
			_state.MapClockInitialized = base.Core.TryGetEngineSnapshot(out string _, out string _, out float currentTime) && float.IsFinite(currentTime) && currentTime >= 0f;
			_state.MapStartTime = (_state.MapClockInitialized ? currentTime : 0f);
		}
		catch
		{
			_state.MapStartTime = 0f;
			_state.MapClockInitialized = false;
		}
		_state.WarmupRunning = false;
		_state.NextEofVotePossibleRound = 0;
		_state.NextEofVotePossibleTime = 0f;
		_state.MapChangeScheduled = false;
		_state.EofVoteHappening = false;
		_state.EofVoteCompleted = false;
		_state.IsRtv = false;
		_state.ChangeMapImmediately = false;
		_state.QueuedRoundEndChange = false;
		_state.NextMap = null;
		_state.ExtendsLeft = _config.EndOfMap.ExtendLimit;
		_rtvVoteManager?.Clear();
		_extVoteManager?.Clear();
		return HookResult.Continue;
	}

	private HookResult OnMatchPoint(EventRoundAnnounceMatchPoint @event)
	{
		CheckAutomatedVote(force: true);
		return HookResult.Continue;
	}

	private HookResult OnWinPanelMatch(EventCsWinPanelMatch @event)
	{
		try
		{
			if (base.Core.Game.MatchData.Phase == GamePhase.GAMEPHASE_HALFTIME)
			{
				return HookResult.Continue;
			}
		}
		catch (InvalidOperationException exception)
		{
			base.Core.Logger.LogWarning(exception, "GameRules not available in OnWinPanelMatch - proceeding without halftime check");
		}
		HandleMatchEnded();
		return HookResult.Continue;
	}

	private HookResult OnGamePhaseChanged(EventGamePhaseChanged @event)
	{
		HandleGamePhaseChanged(@event.NewPhase);
		return HookResult.Continue;
	}

	private void HandleGamePhaseChanged(short phase)
	{
		if (phase == 5)
		{
			HandleMatchEnded();
		}
	}

	private void HandleMatchEnded()
	{
		if (_matchEndHandled)
		{
			return;
		}
		_matchEndHandled = true;
		_state.MatchEnded = true;
		_vipExtendManager?.Reset();
		bool eofVoteHappening = _state.EofVoteHappening;
		if (eofVoteHappening)
		{
			_eofManager.ForceEnd();
		}
		if (!_state.MapSwitchInFlight)
		{
			if (_state.MapChangeScheduled)
			{
				_changeMapManager.ChangeMap();
			}
			if (!_state.MapSwitchInFlight && !_state.MapChangeScheduled && _config.Cycle.Enabled && !(_config.CompatibilityDryRun && eofVoteHappening) && !_changeMapManager.OzlinAutomaticSwitchBlocked)
			{
				_cycleManager.TriggerCycleChange();
			}
		}
	}

	private bool InitializeCurrentMapState()
	{
		if (_currentMapStateInitialized)
		{
			return true;
		}
		CurrentMapSnapshot currentMapSnapshot = MapLifecycle.TryRead(base.Core);
		if ((object)currentMapSnapshot != null && ApplyCurrentMapSnapshot(currentMapSnapshot))
		{
			return true;
		}
		if (!_initializationWarningLogged)
		{
			_initializationWarningLogged = true;
			base.Core.Logger.LogWarning("MapChooser: current map/game-start clock is not ready; automatic EOF voting is paused and will retry. No elapsed time is assumed.");
		}
		return false;
	}

	private bool ApplyCurrentMapSnapshot(CurrentMapSnapshot snapshot)
	{
		if (string.IsNullOrWhiteSpace(snapshot.MapName))
		{
			return false;
		}
		if (!_mapIdentityInitialized)
		{
			_cycleManager.OnMapStart(snapshot.MapName, snapshot.WorkshopId);
			_mapCooldown.OnMapStart(snapshot.MapName, snapshot.WorkshopId);
			_mapIdentityInitialized = true;
		}
		_state.WarmupRunning = snapshot.Warmup;
		_state.MatchEnded |= snapshot.MatchEnded;
		_state.RoundsPlayed = snapshot.RoundsPlayed;
		if (!snapshot.HasReliableClock)
		{
			return false;
		}
		_state.MapStartTime = snapshot.GameStartTime;
		_state.MapClockInitialized = true;
		_currentMapStateInitialized = true;
		base.Core.Logger.LogInformation("MapChooser: restored map={Map}, gameStart={Start}, now={Now}, rounds={Rounds}, ended={Ended}; no ConVars changed.", snapshot.MapName, snapshot.GameStartTime, snapshot.Now, snapshot.RoundsPlayed, _state.MatchEnded);
		return true;
	}

	private HookResult OnRoundEnd(EventRoundEnd @event)
	{
		_state.RoundsPlayed++;
		_eofManager?.OnRoundEnded();
		if (!_config.ExtendMap.RoundBased)
		{
			_extVoteManager?.Clear();
		}
		if (!_config.VipExtend.RoundBased)
		{
			_vipExtendManager?.Reset();
		}
		if (_config.DetailedLogging)
		{
			base.Core.Logger.LogInformation("MapChooser: OnRoundEnd scheduled={Scheduled} queuedRoundEnd={Queued} eofVote={Eof} immediate={Immediate} isRtv={IsRtv} nextMap={NextMap}", _state.MapChangeScheduled, _state.QueuedRoundEndChange, _state.EofVoteHappening, _state.ChangeMapImmediately, _state.IsRtv, _state.NextMap ?? "<null>");
		}
		if (_config.DetailedLogging)
		{
			base.Core.Logger.LogInformation("MapChooser: round-end EOF diagnostic {Details}", AutomaticVoteDiagnostics.Describe(base.Core, _state, _config));
		}
		if (_state.QueuedRoundEndChange && _state.MapChangeScheduled && !_state.EofVoteHappening)
		{
			if (_config.DetailedLogging)
			{
				base.Core.Logger.LogInformation("MapChooser: OnRoundEnd firing queued ChangeMap for '{Map}'.", _state.NextMap ?? "<null>");
			}
			_changeMapManager.ChangeMap();
		}
		else if (!_state.MapChangeScheduled)
		{
			CheckAutomatedVote();
		}
		return HookResult.Continue;
	}

	private void CheckAutomatedVote(bool force = false)
	{
		try
		{
			_changeMapManager.OzlinCheckSwitchDeadline();
			_eofManager.OzlinCheckVoteDeadline();
			CheckAutomatedVoteCore(force);
		}
		catch (Exception exception)
		{
			base.Core.Logger.LogError(exception, "MapChooser: CheckAutomatedVote threw");
		}
	}

	private void CheckAutomatedVoteCore(bool force)
	{
		if (InitializeCurrentMapState())
		{
			CheckAutomatedVoteWithScores(force, MatchScoreReader.Read(base.Core));
		}
	}

	private void CheckAutomatedVoteWithScores(bool force, MatchScoreSnapshot scores)
	{
		if (_changeMapManager.OzlinAutomaticSwitchBlocked || _state.MatchEnded || !_config.EndOfMap.Enabled || _state.ExtensionVoteHappening || _state.EofVoteHappening || _state.MapChangeScheduled || _state.WarmupRunning || _state.MapSwitchInFlight || !_state.HasMapStartTime)
		{
			return;
		}
		GamePhase? phase = scores.Phase;
		bool flag;
		if (phase.HasValue)
		{
			GamePhase valueOrDefault = phase.GetValueOrDefault();
			if ((uint)(valueOrDefault - 1) <= 2u)
			{
				flag = true;
				goto IL_00a5;
			}
		}
		flag = false;
		goto IL_00a5;
		IL_00a5:
		if (!flag || !base.Core.TryGetEngineSnapshot(out string _, out string _, out float currentTime) || !float.IsFinite(currentTime) || currentTime < _state.MapStartTime)
		{
			return;
		}
		bool flag2 = _state.EofVoteCompleted && string.IsNullOrEmpty(_state.NextMap);
		if (force || flag2 || (!_state.EofVoteCompleted && (_state.NextEofVotePossibleRound <= 0 || (scores.Rounds.HasValue && !(scores.Rounds < _state.NextEofVotePossibleRound))) && !(currentTime < _state.NextEofVotePossibleTime)))
		{
			float num = base.Core.ConVar.Find<float>("mp_timelimit")?.Value ?? 0f;
			int maxRounds = base.Core.ConVar.Find<int>("mp_maxrounds")?.Value ?? 0;
			int winLimit = base.Core.ConVar.Find<int>("mp_winlimit")?.Value ?? 0;
			string text = AutomaticVoteDiagnostics.TriggerReason((num > 0f) ? new float?(num * 60f - (currentTime - _state.MapStartTime)) : ((float?)null), scores.Rounds, scores.HighestScore, maxRounds, winLimit, _config.EndOfMap.TriggerSecondsBeforeEnd, _config.EndOfMap.TriggerRoundsBeforeEnd);
			if (text != null)
			{
				_state.EofVoteCompleted = false;
				_state.NextEofVotePossibleRound = (int)Math.Min(2147483647L, (long)(scores.Rounds ?? _state.RoundsPlayed) + 1L);
				_state.NextEofVotePossibleTime = currentTime + (float)_config.EndOfMap.VoteDuration + 1f;
				string triggerDetails = "reason=" + text + " " + AutomaticVoteDiagnostics.Describe(base.Core, _state, _config, scores);
				_eofManager.StartVote(_config.EndOfMap.VoteDuration, _config.EndOfMap.MapsToShow, changeImmediately: false, isRtv: false, triggerDetails);
			}
		}
	}

	private void ExecuteDiagnostic(ICommandContext context)
	{
		if (context.IsSentByPlayer)
		{
			context.Reply("MapChooser diagnostics are available only in the server console.");
			return;
		}
		context.Reply($"[MapChooser DIAG] poolCount={_mapLister.Maps.Count} cycleIndex={_cycleManager.CycleIndex} " + AutomaticVoteDiagnostics.Describe(base.Core, _state, _config));
	}

	private void ExecuteCycleMenu(ICommandContext context)
	{
		if (!context.IsSentByPlayer)
		{
			context.Reply("This command can only be used by players.");
			return;
		}
		IPlayer sender = context.Sender;
		_menus.Open(sender, BuildCycleMenu(sender));
	}

	private IMenu BuildCycleMenu(IPlayer player)
	{
		return new CycleMenu(base.Core, _mapLister, _cycleManager, _config).Build(player);
	}

	private void RegisterCommands(string setting, string commandNames, ICommandService.CommandListener handler, string? permission = null)
	{
		string[] array = commandNames.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		foreach (string text in array)
		{
			if (string.IsNullOrWhiteSpace(text))
			{
				continue;
			}
			if (_registeredAliases.TryGetValue(text, out string value))
			{
				base.Core.Logger.LogInformation("MapChooser: Commands.{Setting} lists '{Alias}', which Commands.{Owner} already registers, so it was skipped; it can be removed from config.jsonc.", setting, text, value);
			}
			else
			{
				_registeredAliases[text] = setting;
				if (permission != null)
				{
					_commandRegistrations.Add(base.Core.Command.RegisterCommand(text, handler, text.StartsWith("css_", StringComparison.OrdinalIgnoreCase), permission));
				}
				else
				{
					_commandRegistrations.Add(base.Core.Command.RegisterCommand(text, handler, text.StartsWith("css_", StringComparison.OrdinalIgnoreCase)));
				}
			}
		}
	}

	private void OnMapUnload(IOnMapUnloadEvent ev)
	{
		_checkVoteTimer?.Cancel();
		_checkVoteTimer = null;
		_eofManager?.ResetVote();
		_vipExtendManager?.Reset();
		_rtvVoteManager?.Clear();
		_extVoteManager?.Clear();
		_votemapCmd?.Clear();
		_changeMapManager?.CancelPending();
		_state.MapStartTime = 0f;
		_state.MapClockInitialized = false;
		_currentMapStateInitialized = false;
		_mapIdentityInitialized = false;
	}

	private void OnClientDisconnected(IOnClientDisconnectedEvent ev)
	{
		int playerId = ev.PlayerId;
		_rtvVoteManager?.RemoveVote(playerId);
		_extVoteManager?.RemoveVote(playerId);
		_votemapCmd?.RemovePlayer(playerId);
		_eofManager?.RemovePlayer(playerId);
		_vipExtendManager?.RemovePlayer(playerId);
		_state.RemoveNomination(playerId);
	}

	public override void Unload()
	{
		Action[] array = new Action[17]
		{
			delegate
			{
				_numericMenus?.Dispose();
				_numericMenus = null;
			},
			delegate
			{
				_api.Detach();
			},
			delegate
			{
				foreach (Guid commandRegistration in _commandRegistrations)
				{
					try
					{
						base.Core.Command.UnregisterCommand(commandRegistration);
					}
					catch (Exception exception2)
					{
						base.Core.Logger.LogWarning(exception2, "MapChooser: command cleanup failed");
					}
				}
				_commandRegistrations.Clear();
				_registeredAliases.Clear();
			},
			delegate
			{
				_checkVoteTimer?.Cancel();
				_checkVoteTimer = null;
			},
			delegate
			{
				_eofManager?.ResetVote();
			},
			delegate
			{
				_vipExtendManager?.Dispose();
			},
			delegate
			{
				_changeMapManager?.CancelPending();
			},
			delegate
			{
				_rtvVoteManager?.Clear();
				_extVoteManager?.Clear();
				_votemapCmd?.Clear();
			},
			delegate
			{
				base.Core.Event.OnMapLoad -= OnMapLoad;
				base.Core.Event.OnMapUnload -= OnMapUnload;
				base.Core.Event.OnClientDisconnected -= OnClientDisconnected;
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventRoundEnd>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventRoundStart>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventRoundAnnounceWarmup>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventWarmupEnd>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventCsWinPanelMatch>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventGamePhaseChanged>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventRoundAnnounceMatchStart>();
			},
			delegate
			{
				base.Core.GameEvent.UnhookPost<EventRoundAnnounceMatchPoint>();
			}
		};
		foreach (Action action in array)
		{
			try
			{
				action();
			}
			catch (Exception exception)
			{
				base.Core.Logger.LogError(exception, "MapChooser: Unload cleanup step failed");
			}
		}
	}

	private static bool ShouldKeepVoteOnMatchAnnouncement(float previousStart, CurrentMapSnapshot snapshot)
	{
		if ((object)snapshot != null && snapshot.HasReliableClock)
		{
			return previousStart == snapshot.GameStartTime;
		}
		return true;
	}

	internal static void OzlinClearCooldownAfterExtension(PluginState state)
	{
		state.RtvCooldownEndTime = null;
	}
}
