namespace MapChooser.Models;

public class AdminExtendConfig
{
	public bool Enabled { get; set; }

	public string Permission { get; set; } = "admin.changemap";

	public bool RoundBased { get; set; } = true;

	public int DefaultMinutes { get; set; } = 15;

	public int MaxMinutes { get; set; } = 60;
}
