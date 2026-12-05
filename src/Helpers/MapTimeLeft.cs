using System;
using MapChooser.Dependencies;
using SwiftlyS2.Shared;

namespace MapChooser.Helpers;

internal static class MapTimeLeft
{
	public static float? Seconds(ISwiftlyCore core, PluginState state)
	{
		if (state.WarmupRunning || !state.HasMapStartTime)
		{
			return null;
		}
		float num = core.ConVar.Find<float>("mp_timelimit")?.Value ?? 0f;
		if (num <= 0f)
		{
			return null;
		}
		float num2 = core.TryGetCurrentTime() - state.MapStartTime;
		return num * 60f - num2;
	}

	public static int? Rounds(ISwiftlyCore core, PluginState state, Action<InvalidOperationException>? onGameRulesMissing = null)
	{
		if (state.WarmupRunning)
		{
			return null;
		}
		int num = core.ConVar.Find<int>("mp_maxrounds")?.Value ?? 0;
		if (num <= 0)
		{
			return null;
		}
		int num2 = core.ConVar.Find<int>("mp_winlimit")?.Value ?? 0;
		int num3;
		int num4;
		try
		{
			num3 = core.Game.MatchData.TerroristScoreTotal + core.Game.MatchData.CTScoreTotal;
			num4 = Math.Max(core.Game.MatchData.TerroristScoreTotal, core.Game.MatchData.CTScoreTotal);
		}
		catch (InvalidOperationException obj)
		{
			onGameRulesMissing?.Invoke(obj);
			num3 = 0;
			num4 = 0;
		}
		int num5 = num - num3;
		if (num2 == 0)
		{
			int num6 = num / 2 + 1;
			num5 = Math.Min(num5, num6 - num4);
		}
		return num5;
	}
}
