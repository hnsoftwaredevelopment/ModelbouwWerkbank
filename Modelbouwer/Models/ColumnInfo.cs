namespace Modelbouwer.Services;

/// <summary>One exported grid column.</summary>
public class ColumnInfo
{
	public string MappingName { get; set; } = string.Empty;
	public string HeaderText { get; set; } = string.Empty;
	public dynamic? Column { get; set; } // SfDataGrid or TreeGridColumn

	/// <summary>Gets the value of an item; when null, the value is read through <see cref="MappingName"/> (KAN-306).</summary>
	public Func<object?, object?>? Value { get; set; }
}
