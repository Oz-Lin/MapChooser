using System;
using SwiftlyS2.Shared.Misc;

namespace MapChooser.Helpers;

internal sealed record MatchScoreSnapshot(int? Rounds, string RoundsSource, GamePhase? Phase, int? Terrorist, int? CounterTerrorist, string ScoreSource, int? EntityT, int? EntityCt, long? SplitT, long? SplitCt, int? MatchT, int? MatchCt)
{
	public int? HighestScore
	{
		get
		{
			int? terrorist = Terrorist;
			if (terrorist.HasValue)
			{
				int valueOrDefault = terrorist.GetValueOrDefault();
				terrorist = CounterTerrorist;
				if (terrorist.HasValue)
				{
					int valueOrDefault2 = terrorist.GetValueOrDefault();
					return Math.Max(valueOrDefault, valueOrDefault2);
				}
			}
			return null;
		}
	}
}
