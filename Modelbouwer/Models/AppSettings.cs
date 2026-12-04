namespace Modelbouwer.Models;

public class AppSettings
{
	public string Culture { get; set; } = "nl-NL";
	public string Language { get; set; } = "NL";
	public double HourRate { get; set; } = 15.00;
	public string ExportFolder { get; set; } = "C:\\";
	public string StockManagementGridLayout { get; set; } = "";
	public string Theme { get; set; } = "Light";

	/// <summary>Open menu groups, comma separated; null means not stored yet, so all groups open (KAN-315).</summary>
	public string? NavigationExpandedGroups { get; set; }
	public bool NavigationCompact { get; set; }

}