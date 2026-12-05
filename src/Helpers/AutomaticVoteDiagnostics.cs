using System;
using System.Globalization;
using MapChooser.Dependencies;
using MapChooser.Models;
using SwiftlyS2.Shared;

namespace MapChooser.Helpers;

internal static class AutomaticVoteDiagnostics
{
	public static string? TriggerReason(float? secondsLeft, int? rounds, int? highestScore, int maxRounds, int winLimit, int secondsThreshold, int roundsThreshold)
	{
		if (secondsLeft.HasValue)
		{
			float valueOrDefault = secondsLeft.GetValueOrDefault();
			if (float.IsFinite(valueOrDefault) && valueOrDefault <= (float)secondsThreshold)
			{
				return "time-limit";
			}
		}
		if (maxRounds > 0 && rounds.HasValue)
		{
			int valueOrDefault2 = rounds.GetValueOrDefault();
			if ((long)maxRounds - (long)valueOrDefault2 <= roundsThreshold)
			{
				return "round-limit";
			}
		}
		if (winLimit > 0 && highestScore.HasValue)
		{
			int valueOrDefault3 = highestScore.GetValueOrDefault();
			if ((long)winLimit - (long)valueOrDefault3 <= roundsThreshold)
			{
				return "win-limit";
			}
		}
		if (winLimit == 0 && maxRounds > 0 && highestScore.HasValue)
		{
			int valueOrDefault4 = highestScore.GetValueOrDefault();
			if ((long)(maxRounds / 2 + 1) - (long)valueOrDefault4 <= roundsThreshold)
			{
				return "effective-win-limit";
			}
		}
		return null;
	}

	public static string Describe(ISwiftlyCore core, PluginState state, MapChooserConfig config, MatchScoreSnapshot? scores = null)
	{
		try
		{
			if ((object)scores == null)
			{
				scores = MatchScoreReader.Read(core);
			}
			string mapName;
			string workshopId;
			float currentTime;
			bool flag = core.TryGetEngineSnapshot(out mapName, out workshopId, out currentTime);
			float num = core.ConVar.Find<float>("mp_timelimit")?.Value ?? 0f;
			int num2 = core.ConVar.Find<int>("mp_maxrounds")?.Value ?? 0;
			int num3 = core.ConVar.Find<int>("mp_winlimit")?.Value ?? 0;
			float? num4 = ((flag && state.HasMapStartTime && num > 0f && float.IsFinite(currentTime) && currentTime >= state.MapStartTime) ? new float?(num * 60f - (currentTime - state.MapStartTime)) : ((float?)null));
			int num5 = ((num3 > 0) ? num3 : ((num2 > 0) ? (num2 / 2 + 1) : 0));
			long? obj;
			if (num2 > 0)
			{
				int? rounds = scores.Rounds;
				if (rounds.HasValue)
				{
					int valueOrDefault = rounds.GetValueOrDefault();
					obj = (long)num2 - (long)valueOrDefault;
					goto IL_010e;
				}
			}
			obj = null;
			goto IL_010e;
			IL_010e:
			long? num6 = obj;
			long? obj2;
			if (num5 > 0)
			{
				int? rounds = scores.HighestScore;
				if (rounds.HasValue)
				{
					int valueOrDefault2 = rounds.GetValueOrDefault();
					obj2 = (long)num5 - (long)valueOrDefault2;
					goto IL_0149;
				}
			}
			obj2 = null;
			goto IL_0149;
			IL_0149:
			long? num7 = obj2;
			string value = TriggerReason(num4, scores.Rounds, scores.HighestScore, num2, num3, config.EndOfMap.TriggerSecondsBeforeEnd, config.EndOfMap.TriggerRoundsBeforeEnd) ?? "not-due";
			return $"map={mapName} phase={F(scores.Phase)} clockReady={state.HasMapStartTime} now={F(flag ? new float?(currentTime) : ((float?)null))} gameStart={F(state.MapStartTime)} rounds={F(scores.Rounds)} roundsSource={scores.RoundsSource} stateRounds={state.RoundsPlayed} T={F(scores.Terrorist)} CT={F(scores.CounterTerrorist)} scoreSource={scores.ScoreSource} entityT={F(scores.EntityT)} entityCT={F(scores.EntityCt)} splitT={F(scores.SplitT)} splitCT={F(scores.SplitCt)} matchT={F(scores.MatchT)} matchCT={F(scores.MatchCt)} maxrounds={num2} winlimit={num3} effectiveWin={num5} roundsLeft={F(num6)} winsLeft={F(num7)} winsToTrigger={F(num7 - config.EndOfMap.TriggerRoundsBeforeEnd)} thresholdReason={value} secondsLeft={F(num4)} secondsThreshold={config.EndOfMap.TriggerSecondsBeforeEnd} roundsThreshold={config.EndOfMap.TriggerRoundsBeforeEnd} enabled={config.EndOfMap.Enabled} warmup={state.WarmupRunning} ended={state.MatchEnded} eofActive={state.EofVoteHappening} extensionActive={state.ExtensionVoteHappening} scheduled={state.MapChangeScheduled} inFlight={state.MapSwitchInFlight} completed={state.EofVoteCompleted} nextRound={state.NextEofVotePossibleRound} nextTime={F(state.NextEofVotePossibleTime)}";
		}
		catch (Exception ex)
		{
			return "diagnostic-unavailable=" + ex.GetType().Name;
		}
		static string F(object? obj3)
		{
			object obj4;
			if (!(obj3 is IFormattable formattable))
			{
				obj4 = obj3?.ToString();
				if (obj4 == null)
				{
					return "unknown";
				}
			}
			else
			{
				obj4 = formattable.ToString(null, CultureInfo.InvariantCulture);
			}
			return (string)obj4;
		}
	}
}
