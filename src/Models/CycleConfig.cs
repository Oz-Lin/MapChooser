namespace MapChooser.Models;

public class CycleConfig
{
	public bool Enabled { get; set; }

	public bool RandomOrder { get; set; }

	public string AddMapPermission { get; set; } = "admin.changemap";

	public string RemoveMapPermission { get; set; } = "admin.changemap";

	public string CycleMenuPermission { get; set; } = "admin.changemap";
}
