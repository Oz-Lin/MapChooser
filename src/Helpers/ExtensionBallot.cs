using System.Collections.Generic;
using System.Linq;

namespace MapChooser.Helpers;

public sealed class ExtensionBallot
{
	private readonly Dictionary<int, (ulong Session, bool Yes)> _votes = new Dictionary<int, (ulong, bool)>();

	public long Generation { get; private set; }

	public bool Active { get; private set; }

	public int Yes => _votes.Values.Count(((ulong Session, bool Yes) v) => v.Yes);

	public int No => _votes.Count - Yes;

	public int Count => _votes.Count;

	public long Start()
	{
		Reset();
		Active = true;
		return Generation;
	}

	public void Reset()
	{
		Generation++;
		Active = false;
		_votes.Clear();
	}

	public bool Cast(long generation, int slot, ulong session, bool yes)
	{
		if (!Active || generation != Generation)
		{
			return false;
		}
		_votes[slot] = (session, yes);
		return true;
	}

	public void Remove(int slot)
	{
		_votes.Remove(slot);
	}

	public void Prune(IReadOnlyDictionary<int, ulong> eligible)
	{
		KeyValuePair<int, (ulong, bool)>[] array = _votes.ToArray();
		for (int i = 0; i < array.Length; i++)
		{
			KeyValuePair<int, (ulong, bool)> keyValuePair = array[i];
			if (!eligible.TryGetValue(keyValuePair.Key, out var value) || value != keyValuePair.Value.Item1)
			{
				_votes.Remove(keyValuePair.Key);
			}
		}
	}
}
