using System.Collections.Generic;

namespace MapChooser.Helpers;

public class VoteManager
{
	private readonly HashSet<int> _voters = new HashSet<int>();

	private readonly int _requiredPercentage;

	public int VoteCount => _voters.Count;

	public VoteManager(int requiredPercentage = 60)
	{
		_requiredPercentage = requiredPercentage;
	}

	public bool AddVote(int playerSlot)
	{
		if (playerSlot < 0)
		{
			return false;
		}
		return _voters.Add(playerSlot);
	}

	public bool RemoveVote(int playerSlot)
	{
		return _voters.Remove(playerSlot);
	}

	public void Clear()
	{
		_voters.Clear();
	}

	public bool HasReached(int totalPlayers, int? percentage = null)
	{
		int num = percentage ?? _requiredPercentage;
		bool flag = totalPlayers <= 0;
		if (!flag)
		{
			bool flag2 = ((num < 1 || num > 100) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return false;
		}
		int requiredVotes = GetRequiredVotes(totalPlayers, num);
		return VoteCount >= requiredVotes;
	}

	public int GetRequiredVotes(int totalPlayers, int? percentage = null)
	{
		int num = percentage ?? _requiredPercentage;
		if (totalPlayers <= 0)
		{
			return 0;
		}
		if ((num < 1 || num > 100) ? true : false)
		{
			return int.MaxValue;
		}
		return (int)(((long)totalPlayers * (long)num + 99) / 100);
	}
}
