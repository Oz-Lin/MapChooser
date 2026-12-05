namespace MapChooser.Models;

public class RtvConfig
{
	private bool _ozlinTwoStage;

	public bool Enabled { get; set; } = true;

	public bool EnabledInWarmup { get; set; }

	public bool NominationEnabled { get; set; } = true;

	public int MinPlayers { get; set; }

	public int MinRounds { get; set; }

	public bool ChangeMapImmediately { get; set; } = true;

	public int ChangeMapDelay { get; set; } = 3;

	public int MapsToShow { get; set; } = 6;

	public int VoteDuration { get; set; } = 30;

	public int VotePercentage { get; set; } = 60;

	public int VoteCooldownTime { get; set; } = 300;

	public bool AllowExtend { get; set; }

	public bool RoundBased { get; set; } = true;

	public int ExtendTimeStep { get; set; } = 15;

	public int ExtendRoundStep { get; set; } = 5;

	public bool TwoStage
	{
		get
		{
			return _ozlinTwoStage;
		}
		set
		{
			_ozlinTwoStage = value;
		}
	}
}
