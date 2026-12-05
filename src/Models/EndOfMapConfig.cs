namespace MapChooser.Models;

public class EndOfMapConfig
{
	public bool Enabled { get; set; } = true;

	public int MapsToShow { get; set; } = 6;

	public int VoteDuration { get; set; } = 30;

	public int ChangeMapDelay { get; set; } = 5;

	public int TriggerSecondsBeforeEnd { get; set; } = 120;

	public int TriggerRoundsBeforeEnd { get; set; } = 4;

	public bool AllowExtend { get; set; } = true;

	public bool RoundBased { get; set; } = true;

	public int ExtendTimeStep { get; set; } = 15;

	public int ExtendRoundStep { get; set; } = 5;

	public int ExtendLimit { get; set; } = 3;
}
