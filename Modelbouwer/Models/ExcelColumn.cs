namespace Modelbouwer.Services;

/// <summary>
/// One column of an Excel export (KAN-306): the header and how to get the value of an item. The value keeps its type,
/// so numbers and dates stay numbers and dates in Excel; a related item is given by its name, not its id.
/// </summary>
public sealed record ExcelColumn<T>( string Header, Func<T, object?> Value );

/// <summary>
/// An extra worksheet of an export (KAN-306), for example the hours and the material usage of the exported projects.
/// It becomes an Excel table too.
/// </summary>
public sealed record ExcelSheet( string Name, IReadOnlyList<string> Headers, IReadOnlyList<object? []> Rows )
{
	/// <summary>A sheet of <paramref name="rows"/> with the given columns.</summary>
	public static ExcelSheet Create<TRow>( string name, IEnumerable<TRow> rows, IReadOnlyList<ExcelColumn<TRow>> columns ) =>
		new( name, columns.Select( c => c.Header ).ToList(), rows.Select( row => columns.Select( c => c.Value( row ) ).ToArray() ).ToList() );
}

/// <summary>A screen that knows which data of its items go into an Excel export (KAN-306).</summary>
public interface IExcelExportSource<T>
{
	/// <summary>All data of an item, in this order; empty to export the columns of the grid instead.</summary>
	IReadOnlyList<ExcelColumn<T>> ExcelColumns { get; }

	/// <summary>Name of the worksheet and the Excel table, for example "Producten".</summary>
	string ExcelTableName { get; }

	/// <summary>Extra worksheets with data that belongs to the exported items; none for most screens.</summary>
	Task<IReadOnlyList<ExcelSheet>> GetExtraSheetsAsync( IReadOnlyList<T> items, CancellationToken cancellationToken );
}
