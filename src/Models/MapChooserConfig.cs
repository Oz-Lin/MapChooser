namespace MapChooser.Models;

public class MapChooserConfig
{
	public RtvConfig Rtv { get; set; } = new RtvConfig();

	public VotemapConfig Votemap { get; set; } = new VotemapConfig();

	public EndOfMapConfig EndOfMap { get; set; } = new EndOfMapConfig();

	public ExtendMapConfig ExtendMap { get; set; } = new ExtendMapConfig();

	public AdminExtendConfig AdminExtend { get; set; } = new AdminExtendConfig();

	public VipExtendConfig VipExtend { get; set; } = new VipExtendConfig();

	public ExtensionSafetyConfig ExtensionSafety { get; set; } = new ExtensionSafetyConfig();

	public bool NumericMenuCompatibility { get; set; }

	public bool CompatibilityDryRun { get; set; }

	public CycleConfig Cycle { get; set; } = new CycleConfig();

	public int MapsInCooldown { get; set; } = 3;

	public CommandsConfig Commands { get; set; } = new CommandsConfig();

	public bool AllowSpectatorsToVote { get; set; }

	public bool AnnounceVotes { get; set; } = true;

	public bool DisableVoteMenuExit { get; set; }

	public bool DetailedLogging { get; set; }

	public string SetNextMapPermission { get; set; } = "admin.changemap";

	public string MapsVotePermission { get; set; } = "admin.mapsvote";

	public string ChangeMapPermission { get; set; } = "admin.changemap";
}
