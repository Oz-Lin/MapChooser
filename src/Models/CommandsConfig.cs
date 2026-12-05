namespace MapChooser.Models;

public class CommandsConfig
{
	public string Menu { get; set; } = "maps,mapmenu";

	public string Rtv { get; set; } = "rtv";

	public string UnRtv { get; set; } = "unrtv";

	public string Nominate { get; set; } = "nominate,nom,yd";

	public string Timeleft { get; set; } = "timeleft";

	public string Nextmap { get; set; } = "nextmap";

	public string Votemap { get; set; } = "votemap";

	public string Revote { get; set; } = "revote";

	public string SetNextMap { get; set; } = "setnextmap";

	public string Extend { get; set; } = "ext,extendmap,css_ext,css_extendmap";

	public string AdminExtend { get; set; } = "extend,css_extend";

	public string VipExtend { get; set; } = "voteextend,ve,css_voteextend,css_ve";

	public string MapsVote { get; set; } = "mapsvote";

	public string ChangeMap { get; set; } = "map,setmap";

	public string MapList { get; set; } = "maplist";

	public string AddMap { get; set; } = "addmap";

	public string RemoveMap { get; set; } = "removemap";

	public string CycleMenu { get; set; } = "cyclemenu,mapcycle";
}
