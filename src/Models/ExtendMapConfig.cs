namespace MapChooser.Models;

public class ExtendMapConfig
{
	public bool Enabled { get; set; } = true;

	public bool EnabledInWarmup { get; set; }

	public int MinPlayers { get; set; }

	public int MinRounds { get; set; }

	public int VotePercentage { get; set; } = 60;

	public bool RoundBased { get; set; } = true;

	public int ExtendTimeStep { get; set; } = 15;

	public int ExtendRoundStep { get; set; } = 5;
}
