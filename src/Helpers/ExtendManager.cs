using System;
using System.Globalization;
using System.Linq;
using MapChooser.Dependencies;
using MapChooser.Models;
using Microsoft.Extensions.Logging;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Convars;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace MapChooser.Helpers;

public class ExtendManager
{
	private sealed record ExtensionPlan(float? TimeLimit, int? MaxRounds, int? WinLimit, CCSGameRulesProxy? Proxy, int? RoundDuration);

	private readonly ISwiftlyCore _core;

	private readonly PluginState _state;

	private readonly MapChooserConfig _config;

	public int VipExtendsLeft { get; private set; }

	public ExtendManager(ISwiftlyCore core, PluginState state, MapChooserConfig config)
	{
		_core = core;
		_state = state;
		_config = config;
		Reset();
	}

	public void Reset()
	{
		_state.ExtendsLeft = _config.EndOfMap.ExtendLimit;
		VipExtendsLeft = _config.VipExtend.ExtendLimit;
	}

	public bool HasQuota(ExtensionQuota quota)
	{
		if (quota != ExtensionQuota.None)
		{
			return ExtensionPolicy.HasQuota((quota == ExtensionQuota.Vip) ? VipExtendsLeft : _state.ExtendsLeft);
		}
		return true;
	}

	public bool CanExtend(int minutes, int rounds, bool roundBased, ExtensionQuota quota = ExtensionQuota.Regular)
	{
		ExtensionPlan plan;
		return TryPlan(minutes, rounds, roundBased, quota, out plan);
	}

	private bool TryPlan(int minutes, int rounds, bool roundBased, ExtensionQuota quota, out ExtensionPlan? plan)
	{
		plan = null;
		if (!HasQuota(quota) || _state.MatchEnded || _state.MapSwitchInFlight || _state.MapChangeScheduled || minutes < 0 || rounds < 0 || (minutes == 0 && rounds == 0))
		{
			return false;
		}
		try
		{
			float? timeLimit = null;
			int? maxRounds = null;
			int? winLimit = null;
			int? roundDuration = null;
			CCSGameRulesProxy cCSGameRulesProxy = null;
			if (minutes > 0)
			{
				IConVar<float> conVar = _core.ConVar.Find<float>("mp_timelimit");
				if (roundBased)
				{
					if (conVar != null && conVar.Value > 0f)
					{
						float num = conVar.Value + (float)minutes;
						if (!float.IsFinite(num) || num <= conVar.Value)
						{
							return false;
						}
						timeLimit = num;
					}
				}
				else
				{
					cCSGameRulesProxy = _core.EntitySystem.GetAllEntitiesByClass<CCSGameRulesProxy>().FirstOrDefault();
					CCSGameRules cCSGameRules = cCSGameRulesProxy?.GameRules;
					if (cCSGameRules == null || cCSGameRules.WarmupPeriod || cCSGameRules.FreezePeriod || cCSGameRules.RoundWinStatus != 0 || !ExtensionPolicy.TryRoundExtension(cCSGameRules.RoundTime, cCSGameRules.RoundStartTime.Value, _core.Engine.GlobalVars.CurrentTime, _state.MapStartTime, minutes, _config.ExtensionSafety.MaxCurrentRoundSeconds, out var newDuration, out var synchronizedMapMinutes, _state.MapClockInitialized))
					{
						return false;
					}
					roundDuration = newDuration;
					if (conVar != null && conVar.Value > 0f)
					{
						timeLimit = ExtensionPolicy.KeepOrRaiseTimeLimit(conVar.Value, synchronizedMapMinutes);
					}
				}
			}
			if (rounds > 0)
			{
				IConVar<int> conVar2 = _core.ConVar.Find<int>("mp_maxrounds");
				if (conVar2 != null && conVar2.Value > 0)
				{
					if (!ExtensionPolicy.TryAddRounds(conVar2.Value, rounds, out var updated))
					{
						return false;
					}
					maxRounds = updated;
				}
				IConVar<int> conVar3 = _core.ConVar.Find<int>("mp_winlimit");
				if (conVar3 != null && conVar3.Value > 0)
				{
					int addition = rounds / 2 + rounds % 2;
					if (!ExtensionPolicy.TryAddRounds(conVar3.Value, addition, out var updated2))
					{
						return false;
					}
					winLimit = updated2;
				}
			}
			if (!timeLimit.HasValue && !maxRounds.HasValue && !winLimit.HasValue && !roundDuration.HasValue)
			{
				return false;
			}
			plan = new ExtensionPlan(timeLimit, maxRounds, winLimit, cCSGameRulesProxy, roundDuration);
			return true;
		}
		catch (Exception exception)
		{
			_core.Logger.LogWarning(exception, "MapChooser: extension unavailable while engine/game rules are not ready");
			return false;
		}
	}

	public ExtensionResult ExtendMap(int minutes, int rounds, bool roundBased = true, ExtensionQuota quota = ExtensionQuota.Regular)
	{
		if (!TryPlan(minutes, rounds, roundBased, quota, out ExtensionPlan plan) || (object)plan == null)
		{
			Broadcast("map_chooser.extension.unavailable");
			return ExtensionResult.Unavailable;
		}
		if (_config.CompatibilityDryRun)
		{
			string text = $"mp_timelimit={plan.TimeLimit?.ToString("0.###", CultureInfo.InvariantCulture) ?? "unchanged"}; mp_maxrounds={plan.MaxRounds?.ToString() ?? "unchanged"}; mp_winlimit={plan.WinLimit?.ToString() ?? "unchanged"}; current round seconds={plan.RoundDuration?.ToString() ?? "unchanged"}";
			Broadcast("map_chooser.extension.preview", text);
			_core.Logger.LogInformation("MapChooser extension DRY RUN: {Proposal}", text);
			return ExtensionResult.Preview;
		}
		try
		{
			int? roundDuration = plan.RoundDuration;
			if (roundDuration.HasValue)
			{
				int valueOrDefault = roundDuration.GetValueOrDefault();
				CCSGameRulesProxy? proxy = plan.Proxy;
				CCSGameRules? gameRules = proxy.GameRules;
				gameRules.RoundTime = valueOrDefault;
				gameRules.RoundTimeUpdated();
				proxy.GameRulesUpdated();
			}
			float? timeLimit = plan.TimeLimit;
			if (timeLimit.HasValue)
			{
				float valueOrDefault2 = timeLimit.GetValueOrDefault();
				_core.ConVar.Find<float>("mp_timelimit").Value = valueOrDefault2;
			}
			int? maxRounds = plan.MaxRounds;
			if (maxRounds.HasValue)
			{
				int valueOrDefault3 = maxRounds.GetValueOrDefault();
				_core.ConVar.Find<int>("mp_maxrounds").Value = valueOrDefault3;
			}
			maxRounds = plan.WinLimit;
			if (maxRounds.HasValue)
			{
				int valueOrDefault4 = maxRounds.GetValueOrDefault();
				_core.ConVar.Find<int>("mp_winlimit").Value = valueOrDefault4;
			}
		}
		catch (Exception exception)
		{
			_core.Logger.LogError(exception, "MapChooser extension write failed; engine state may be partially changed and requires inspection");
			Broadcast("map_chooser.extension.failed");
			return ExtensionResult.Unavailable;
		}
		if (quota == ExtensionQuota.Regular)
		{
			_state.ExtendsLeft = ExtensionPolicy.ConsumeQuota(_state.ExtendsLeft);
		}
		if (quota == ExtensionQuota.Vip)
		{
			VipExtendsLeft = ExtensionPolicy.ConsumeQuota(VipExtendsLeft);
		}
		_state.MapChangeScheduled = false;
		_state.QueuedRoundEndChange = false;
		_state.NextMap = null;
		_state.IsRtv = false;
		_state.ChangeMapImmediately = false;
		_state.EofVoteCompleted = false;
		_state.CommandsDisabled = false;
		_state.NextEofVotePossibleRound = (roundBased ? (_state.RoundsPlayed + 1) : _state.RoundsPlayed);
		_state.NextEofVotePossibleTime = _core.Engine.GlobalVars.CurrentTime + 60f;
		MapChooser.OzlinClearCooldownAfterExtension(_state);
		int num = quota switch
		{
			ExtensionQuota.Vip => VipExtendsLeft,
			ExtensionQuota.None => -1,
			_ => _state.ExtendsLeft,
		};
		Broadcast("map_chooser.extension.applied", (plan.TimeLimit.HasValue || plan.RoundDuration.HasValue) ? minutes : 0, (plan.MaxRounds.HasValue || plan.WinLimit.HasValue) ? rounds : 0, num);
		return ExtensionResult.Applied;
	}

	private void Broadcast(string key, params object[] args)
	{
		_core.PlayerManager.SendChat(_core.Localizer["map_chooser.prefix"] + " " + _core.Localizer[key, args]);
	}
}
