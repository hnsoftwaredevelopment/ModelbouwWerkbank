namespace Modelbouwer.Models;

/// <summary>Which columns an export of a list contains (KAN-378).</summary>
public enum ExportColumns
{
	/// <summary>The visible columns of the list, in the order of the screen.</summary>
	Visible,

	/// <summary>All data of the items (the Excel export of KAN-306).</summary>
	All
}
