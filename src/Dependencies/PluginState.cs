using System;
using System.Collections.Generic;

namespace MapChooser.Dependencies;

public class PluginState
{
	public bool MapChangeScheduled { get; set; }

	public bool EofVoteHappening { get; set; }

	public bool ExtensionVoteHappening { get; set; }

	public bool CommandsDisabled { get; set; }

	public string? NextMap { get; set; }

	public bool ChangeMapImmediately { get; set; }

	public bool IsRtv { get; set; }

	public bool QueuedRoundEndChange { get; set; }

	public float MapStartTime { get; set; }

	public bool MapClockInitialized { get; set; }

	public bool HasMapStartTime
	{
		get
		{
			if (!MapClockInitialized)
			{
				return MapStartTime > 0f;
			}
			return true;
		}
	}

	public int RoundsPlayed { get; set; }

	public bool WarmupRunning { get; set; }

	public int ExtendsLeft { get; set; }

	public int NextEofVotePossibleRound { get; set; }

	public float NextEofVotePossibleTime { get; set; }

	public DateTime? RtvCooldownEndTime { get; set; }

	public bool MatchEnded { get; set; }

	public bool EofVoteCompleted { get; set; }

	public bool MapSwitchInFlight { get; set; }

	public Dictionary<int, string> Nominations { get; set; } = new Dictionary<int, string>();

	public event Action? NominationsChanged;

	public void Nominate(int playerSlot, string map)
	{
		Nominations[playerSlot] = map;
		this.NominationsChanged?.Invoke();
	}

	public void ClearNominations()
	{
		if (Nominations.Count != 0)
		{
			Nominations.Clear();
			this.NominationsChanged?.Invoke();
		}
	}

	public void RemoveNomination(int slot)
	{
		if (Nominations.Remove(slot))
		{
			this.NominationsChanged?.Invoke();
		}
	}
}
