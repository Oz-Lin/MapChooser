namespace MapChooser.Models;

public class VipExtendConfig
{
	public bool Enabled { get; set; }

	public string Permission { get; set; } = "vip.voteextend";

	public bool RoundBased { get; set; } = true;

	public int ExtendTimeStep { get; set; } = 15;

	public int ExtendRoundStep { get; set; }

	public int ExtendLimit { get; set; } = 3;

	public int VoteDuration { get; set; } = 30;

	public int VotePercentage { get; set; } = 60;

	public bool LegacyPlurality { get; set; }
}
