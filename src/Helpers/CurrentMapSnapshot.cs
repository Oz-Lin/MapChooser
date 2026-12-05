namespace MapChooser.Helpers;

internal sealed record CurrentMapSnapshot(string MapName, string WorkshopId, float Now, float GameStartTime, bool HasMatchStarted, bool Warmup, bool MatchEnded, int RoundsPlayed)
{
	public bool HasReliableClock
	{
		get
		{
			if (!Warmup && HasMatchStarted && float.IsFinite(Now) && float.IsFinite(GameStartTime) && Now >= 0f && GameStartTime >= 0f)
			{
				return GameStartTime <= Now;
			}
			return false;
		}
	}
}
