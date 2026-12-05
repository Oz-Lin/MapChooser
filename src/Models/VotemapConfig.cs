namespace MapChooser.Models;

public class VotemapConfig
{
	public bool Enabled { get; set; } = true;

	public int VotePercentage { get; set; } = 60;

	public bool ChangeMapImmediately { get; set; }

	public int MinPlayers { get; set; }
}
