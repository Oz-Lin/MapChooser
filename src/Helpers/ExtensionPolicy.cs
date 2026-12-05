using System;

namespace MapChooser.Helpers;

public static class ExtensionPolicy
{
	public static bool HasQuota(int remaining)
	{
		if (remaining != -1)
		{
			return remaining > 0;
		}
		return true;
	}

	public static int ConsumeQuota(int remaining)
	{
		if (remaining != -1)
		{
			if (remaining <= 0)
			{
				return 0;
			}
			return remaining - 1;
		}
		return -1;
	}

	public static float KeepOrRaiseTimeLimit(float current, float proposed)
	{
		return Math.Max(current, proposed);
	}

	public static int RequiredVotes(int eligible, int percentage)
	{
		bool flag = eligible <= 0;
		if (!flag)
		{
			bool flag2 = ((percentage < 1 || percentage > 100) ? true : false);
			flag = flag2;
		}
		if (!flag)
		{
			return (int)(((long)eligible * (long)percentage + 99) / 100);
		}
		return int.MaxValue;
	}

	public static bool VotePassed(int yes, int no, int percentage, bool legacyPlurality, Func<int, int> random)
	{
		if (yes < 0 || no < 0 || (long)yes + (long)no == 0L)
		{
			return false;
		}
		if (legacyPlurality)
		{
			if (yes != no)
			{
				return yes > no;
			}
			return random(2) == 0;
		}
		if (percentage >= 1 && percentage <= 100 && yes > no)
		{
			return (long)yes * 100L >= ((long)yes + (long)no) * percentage;
		}
		return false;
	}

	public static bool TryRoundExtension(int duration, float roundStart, float now, float mapStart, int minutes, int maximumSeconds, out int newDuration, out float synchronizedMapMinutes, bool allowZeroMapStart = false)
	{
		newDuration = 0;
		synchronizedMapMinutes = 0f;
		if (minutes <= 0 || duration <= 0 || maximumSeconds <= 0 || !float.IsFinite(roundStart) || !float.IsFinite(now) || !float.IsFinite(mapStart) || roundStart < 0f || mapStart < 0f || (mapStart == 0f && !allowZeroMapStart) || roundStart > now || mapStart > now || (double)roundStart + (double)duration <= (double)now)
		{
			return false;
		}
		long num = duration + (long)minutes * 60L;
		if (num > maximumSeconds || num > int.MaxValue)
		{
			return false;
		}
		newDuration = (int)num;
		synchronizedMapMinutes = (float)(((double)now - (double)mapStart + (double)roundStart + (double)num - (double)now) / 60.0);
		if (float.IsFinite(synchronizedMapMinutes))
		{
			return synchronizedMapMinutes > 0f;
		}
		return false;
	}

	public static bool TryAddRounds(int current, int addition, out int updated)
	{
		long num = (long)current + (long)addition;
		updated = current;
		if (current <= 0 || addition <= 0 || num > int.MaxValue)
		{
			return false;
		}
		updated = (int)num;
		return true;
	}
}
