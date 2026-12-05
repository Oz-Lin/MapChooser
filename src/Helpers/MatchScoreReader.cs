using System.Collections.Generic;
using System.Linq;
using SwiftlyS2.Shared;
using SwiftlyS2.Shared.Misc;
using SwiftlyS2.Shared.Natives;
using SwiftlyS2.Shared.SchemaDefinitions;

namespace MapChooser.Helpers;

internal static class MatchScoreReader
{
	public static MatchScoreSnapshot Read(ISwiftlyCore core)
	{
		int? rounds = null;
		int? matchT = null;
		int? matchCt = null;
		GamePhase? phase = null;
		string roundsSource = "unavailable";
		try
		{
			CCSGameRules gameRules = core.EntitySystem.GetGameRules();
			if (gameRules != null)
			{
				if (gameRules.TotalRoundsPlayed >= 0)
				{
					rounds = gameRules.TotalRoundsPlayed;
					roundsSource = "GameRules.TotalRoundsPlayed";
				}
				phase = gameRules.GamePhaseEnum;
			}
		}
		catch
		{
		}
		try
		{
			CCSMatch matchData = core.Game.MatchData;
			matchT = matchData.TerroristScoreTotal;
			matchCt = matchData.CTScoreTotal;
			GamePhase valueOrDefault = phase.GetValueOrDefault();
			if (!phase.HasValue)
			{
				valueOrDefault = matchData.Phase;
				phase = valueOrDefault;
			}
			if (!rounds.HasValue && matchData.ActualRoundsPlayed >= 0)
			{
				rounds = matchData.ActualRoundsPlayed;
				roundsSource = "CCSMatch.ActualRoundsPlayed";
			}
		}
		catch
		{
		}
		List<TeamScoreReading> list = new List<TeamScoreReading>();
		try
		{
			foreach (CCSTeam item in core.EntitySystem.GetAllEntitiesByClass<CCSTeam>())
			{
				byte teamNum = item.TeamNum;
				if ((uint)(teamNum - 2) <= 1u)
				{
					int teamNum2 = item.TeamNum;
					int score = item.Score;
					long? splitScore = null;
					try
					{
						splitScore = (long)item.ScoreFirstHalf + (long)item.ScoreSecondHalf + item.ScoreOvertime;
					}
					catch
					{
					}
					list.Add(new TeamScoreReading(teamNum2, score, splitScore));
				}
			}
		}
		catch
		{
			list.Clear();
		}
		return Resolve(list, matchT, matchCt, rounds, roundsSource, phase);
	}

	public static MatchScoreSnapshot Resolve(IEnumerable<TeamScoreReading> readings, int? matchT, int? matchCt, int? rounds, string roundsSource, GamePhase? phase)
	{
		TeamScoreReading[] array = readings.Where((TeamScoreReading x) => x.Team == 2).ToArray();
		TeamScoreReading[] array2 = readings.Where((TeamScoreReading x) => x.Team == 3).ToArray();
		int? num = ((array.Length == 1) ? new int?(array[0].Score) : ((int?)null));
		int? num2 = ((array2.Length == 1) ? new int?(array2[0].Score) : ((int?)null));
		bool flag = num.HasValue && num.GetValueOrDefault() >= 0 && num2.HasValue && num2.GetValueOrDefault() >= 0;
		bool flag2 = matchT.HasValue && matchT.GetValueOrDefault() >= 0 && matchCt.HasValue && matchCt.GetValueOrDefault() >= 0;
		return new MatchScoreSnapshot(rounds, roundsSource, phase, flag ? num : (flag2 ? matchT : ((int?)null)), flag ? num2 : (flag2 ? matchCt : ((int?)null)), flag ? "CCSTeam.Score" : (flag2 ? "CCSMatch.Total" : "unavailable"), num, num2, (array.Length == 1) ? array[0].SplitScore : ((long?)null), (array2.Length == 1) ? array2[0].SplitScore : ((long?)null), matchT, matchCt);
	}
}
