using System.Collections;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;
using Syncfusion.XlsIO;

namespace Modelbouwer.Services;

public class ExcelExportService : IExportService
{
	private readonly ILanguageProvider? _languageProvider;

	public ExcelExportService( ILanguageProvider? languageProvider = null )
	{
		_languageProvider = languageProvider;
	}

	#region CSV Methods (noop)

	public Task ExportToCsvAsync<T>( SfDataGrid dataGrid, string filePath, Dictionary<string, string>? columnHeaderOverrides = null, Func<T, GridColumn, string>? customValueFormatter = null )
	{
		// Not supported for Excel service
		return Task.CompletedTask;
	}

	public Task ExportToCsvAsync<T>( SfTreeGrid treeGrid, string filePath, Dictionary<string, string>? columnHeaderOverrides = null, Func<T, TreeGridColumn, string>? customValueFormatter = null ) =>
		// Not supported for Excel service
		Task.CompletedTask;

	#endregion

	#region Excel Methods

	public async Task ExportToExcelAsync<T>( SfDataGrid dataGrid, string filePath, Dictionary<string, string>? columnHeaderOverrides = null, Func<T, GridColumn, string>? customValueFormatter = null )
	{
		if ( dataGrid == null )
			return;

		int exported = 0;
		await dataGrid.Dispatcher.InvokeAsync( () =>
		{
			var exportData = PrepareDataGridExportData<T>(dataGrid, columnHeaderOverrides);
			exported = WriteExcelFile( exportData, filePath, customValueFormatter );
		} );

		// Shown after the dispatcher call: waiting for a message box on the dispatcher from inside it blocked the app.
		await ShowSuccessMessageAsync( filePath, exported );
	}

	public async Task ExportToExcelAsync<T>( SfTreeGrid treeGrid, string filePath, Dictionary<string, string>? columnHeaderOverrides = null, Func<T, TreeGridColumn, string>? customValueFormatter = null )
	{
		if ( treeGrid == null )
			return;

		int exported = 0;
		await treeGrid.Dispatcher.InvokeAsync( () =>
		{
			var exportData = PrepareTreeGridExportData<T>(treeGrid, columnHeaderOverrides);
			exported = WriteExcelFile( exportData, filePath, customValueFormatter );
		} );

		// Shown after the dispatcher call: waiting for a message box on the dispatcher from inside it blocked the app.
		await ShowSuccessMessageAsync( filePath, exported );
	}


	/// <summary>
	/// Exports all data of the items the grid shows, in the order and with the filter of the grid, as an Excel table
	/// (KAN-306). The screen decides which data that is; without columns of its own the grid columns are exported.
	/// </summary>
	/// <param name="columns">Visible: the columns of the grid as the user arranged them (KAN-307/KAN-378).</param>
	public async Task ExportToExcelAsync<T>( SfDataGrid dataGrid, string filePath, IExcelExportSource<T> source, ExportColumns columns = ExportColumns.All )
	{
		if ( dataGrid == null )
			return;

		var exportData = await dataGrid.Dispatcher.InvokeAsync( () => columns == ExportColumns.All && source.ExcelColumns.Count > 0
			? PrepareDataGridRows( dataGrid, source.ExcelColumns )
			: PrepareDataGridExportData<T>( dataGrid, null ) );

		await WriteWithExtraSheetsAsync( dataGrid.Dispatcher, exportData, filePath, source );
	}

	/// <summary>Gets the extra worksheets of the exported items (database), then writes the workbook.</summary>
	private async Task WriteWithExtraSheetsAsync<T>( System.Windows.Threading.Dispatcher dispatcher, ExportData<T> exportData, string filePath, IExcelExportSource<T> source )
	{
		var sheets = await source.GetExtraSheetsAsync( exportData.Items, CancellationToken.None );
		var exported = await dispatcher.InvokeAsync( () => WriteExcelFile<T, object>( exportData, filePath, null, source.ExcelTableName, sheets ) );

		await ShowSuccessMessageAsync( filePath, exported );
	}

	/// <summary>The tree version of <see cref="ExportToExcelAsync{T}(SfDataGrid, string, IExcelExportSource{T}, ExportColumns)"/>.</summary>
	public async Task ExportToExcelAsync<T>( SfTreeGrid treeGrid, string filePath, IExcelExportSource<T> source, ExportColumns columns = ExportColumns.All )
	{
		if ( treeGrid == null )
			return;

		var exportData = await treeGrid.Dispatcher.InvokeAsync( () => columns == ExportColumns.All && source.ExcelColumns.Count > 0
			? PrepareTreeGridRows( treeGrid, source.ExcelColumns )
			: PrepareTreeGridExportData<T>( treeGrid, null ) );

		await WriteWithExtraSheetsAsync( treeGrid.Dispatcher, exportData, filePath, source );
	}

	/// <summary>The columns of the screen as export columns, with headers made unique (an Excel table needs that).</summary>
	internal static ExportData<T> FromColumns<T>( IReadOnlyList<ExcelColumn<T>> columns )
	{
		var data = new ExportData<T>();
		var used = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		foreach ( var column in columns )
		{
			var header = string.IsNullOrWhiteSpace( column.Header ) ? "Kolom" : column.Header.Trim();
			var unique = header;
			for ( int n = 2; !used.Add( unique ); n++ )
				unique = $"{header} ({n})";

			data.ColumnInfos.Add( new ColumnInfo
			{
				MappingName = unique,
				HeaderText = unique,
				Column = column,
				Value = item => item is T typed ? column.Value( typed ) : null
			} );
			data.Headers.Add( unique );
		}

		return data;
	}

	/// <summary>The rows the grid shows (filter and sort of the user), with the columns of the screen.</summary>
	internal static ExportData<T> PrepareDataGridRows<T>( SfDataGrid grid, IReadOnlyList<ExcelColumn<T>> columns )
	{
		var data = FromColumns( columns );
		foreach ( var record in grid.View.Records )
		{
			if ( record.Data is T item )
				data.Items.Add( item );
		}

		return data;
	}

	/// <summary>All nodes of the tree, collapsed ones too, with their level; the first column shows the tree.</summary>
	internal ExportData<T> PrepareTreeGridRows<T>( SfTreeGrid grid, IReadOnlyList<ExcelColumn<T>> columns )
	{
		var data = FromColumns( columns );
		data.HierarchyColumn = data.ColumnInfos.FirstOrDefault()?.MappingName;
		AddTreeItems( grid, data );
		return data;
	}

	/// <summary>
	/// All nodes of the tree with their level, collapsed ones too, as the user sees the tree: only the nodes the
	/// filter shows, and the children of a node in the sort order of the grid.
	/// </summary>
	internal static void AddTreeItems<T>( SfTreeGrid grid, ExportData<T> data )
	{
		if ( grid.ItemsSource is not IEnumerable roots )
			return;

		var childPropertyName = grid.ChildPropertyName ?? "Children";
		foreach ( var item in Arrange( grid, roots ).OfType<T>() )
			AddArranged( grid, item, data, childPropertyName, 0 );
	}

	private static void AddArranged<T>( SfTreeGrid grid, T item, ExportData<T> data, string childPropertyName, int level )
	{
		data.Items.Add( item );
		data.Levels.Add( level );

		if ( item?.GetType().GetProperty( childPropertyName )?.GetValue( item ) is IEnumerable children )
		{
			foreach ( var child in Arrange( grid, children ).OfType<T>() )
				AddArranged( grid, child, data, childPropertyName, level + 1 );
		}
	}

	/// <summary>The nodes of one level that pass the filter of the grid, in its sort order.</summary>
	internal static IEnumerable<object> Arrange( SfTreeGrid grid, IEnumerable nodes )
	{
		var list = nodes.Cast<object>();
		if ( grid.View?.Filter is { } filter )
			list = list.Where( node => filter( node ) );

		IOrderedEnumerable<object>? ordered = null;
		foreach ( var sort in grid.SortColumnDescriptions )
		{
			var name = sort.ColumnName;
			Func<object, object?> key = node => node.GetType().GetProperty( name )?.GetValue( node );
			var descending = sort.SortDirection == System.ComponentModel.ListSortDirection.Descending;
			ordered = ordered == null
				? descending ? list.OrderByDescending( key, Comparer<object?>.Default ) : list.OrderBy( key, Comparer<object?>.Default )
				: descending ? ordered.ThenByDescending( key, Comparer<object?>.Default ) : ordered.ThenBy( key, Comparer<object?>.Default );
		}

		return ordered ?? list;
	}

	private object? GetPropertyValue<T>( T item, string propertyName ) => item?.GetType().GetProperty( propertyName )?.GetValue( item );

	#endregion

	#region Internal Helpers

	internal ExportData<T> PrepareDataGridExportData<T>( SfDataGrid grid, Dictionary<string, string>? columnHeaderOverrides )
	{
		var exportData = new ExportData<T>();

		foreach ( var column in grid.Columns )
		{
			if ( !column.IsHidden && column.MappingName != null && !ExportHeaders.IsNotExported( column.MappingName ) )
			{
				exportData.ColumnInfos.Add( new ColumnInfo
				{
					MappingName = column.MappingName,
					HeaderText = GetColumnHeader( column, columnHeaderOverrides ),
					Column = column
				} );

				exportData.Headers.Add( GetColumnHeader( column, columnHeaderOverrides ) );
			}
		}

		foreach ( var record in grid.View.Records )
		{
			if ( record.Data is T item )
				exportData.Items.Add( item );
		}

		return exportData;
	}

	internal ExportData<T> PrepareTreeGridExportData<T>( SfTreeGrid treeGrid, Dictionary<string, string>? columnHeaderOverrides )
	{
		var exportData = new ExportData<T>();

		foreach ( var column in treeGrid.Columns )
		{
			if ( !column.IsHidden && column.MappingName != null && !ExportHeaders.IsNotExported( column.MappingName ) )
			{
				exportData.ColumnInfos.Add( new ColumnInfo
				{
					MappingName = column.MappingName,
					HeaderText = GetColumnHeader( column, columnHeaderOverrides ),
					Column = column
				} );

				exportData.Headers.Add( GetColumnHeader( column, columnHeaderOverrides ) );
			}
		}

		exportData.HierarchyColumn = !string.IsNullOrEmpty( treeGrid.ExpanderColumn )
			? treeGrid.ExpanderColumn
			: exportData.ColumnInfos.FirstOrDefault()?.MappingName;

		// All nodes, collapsed ones too, with the filter and the sort order of the grid.
		AddTreeItems( treeGrid, exportData );

		return exportData;
	}

	internal void AddItemAndChildren<T>( T item, ExportData<T> exportData, string childPropertyName, int level = 0 )
	{
		// Add current item, with its depth for the indent and the outline groups in Excel
		exportData.Items.Add( item );
		exportData.Levels.Add( level );

		// Get the children collection using reflection
		var childProperty = typeof(T).GetProperty(childPropertyName);
		if ( childProperty != null )
		{
			var childrenValue = childProperty.GetValue(item);

			if ( childrenValue is IEnumerable children )
			{
				foreach ( var child in children )
				{
					if ( child is T childItem )
					{
						AddItemAndChildren( childItem, exportData, childPropertyName, level + 1 );
					}
				}
			}
		}
	}

	internal int WriteExcelFile<T, TColumn>( ExportData<T> exportData, string filePath, Func<T, TColumn, string>? customValueFormatter, string? tableName = null,
		IReadOnlyList<ExcelSheet>? extraSheets = null )
	{
		using ( ExcelEngine excelEngine = new ExcelEngine() )
		{
			IApplication application = excelEngine.Excel;
			application.DefaultVersion = ExcelVersion.Xlsx;

			IWorkbook workbook = application.Workbooks.Create(1);
			IWorksheet worksheet = workbook.Worksheets[0];

			// Write headers
			for ( int col = 0; col < exportData.Headers.Count; col++ )
			{
				worksheet.Range [ 1, col + 1 ].Text = exportData.Headers [ col ];
			}

			// Write data
			int row = 2;
			foreach ( var item in exportData.Items )
			{
				int col = 1;
				foreach ( var colInfo in exportData.ColumnInfos )
				{
					if ( colInfo.Value != null )
					{
						WriteCell( worksheet.Range [ row, col ], colInfo.Value( item ) );
					}
					else if ( colInfo.Column != null )
					{
						if ( customValueFormatter != null )
							worksheet.Range [ row, col ].Text = customValueFormatter( item, ( TColumn ) colInfo.Column ) ?? "";
						else
							WriteCell( worksheet.Range [ row, col ], GetPropertyValue( item, colInfo.MappingName ) );
					}
					col++;
				}
				row++;
			}

			ApplyHierarchy( worksheet, exportData );
			ApplyBasicLayout( worksheet, exportData.Headers.Count, exportData.Items.Count );
			if ( !string.IsNullOrWhiteSpace( tableName ) )
			{
				worksheet.Name = SheetName( tableName );
				CreateTable( worksheet, exportData.Headers.Count, exportData.Items.Count, tableName );
			}

			foreach ( var sheet in extraSheets ?? [ ] )
				WriteSheet( workbook.Worksheets.Create( SheetName( sheet.Name ) ), sheet );

			// Save the file
			workbook.SaveAs( filePath );
		}

		return exportData.Items.Count;
	}

	/// <summary>Format of a date in the workbook (KAN-91).</summary>
	internal const string DateFormat = "dd-mm-yyyy";

	/// <summary>Format of a time of day in the workbook (KAN-306).</summary>
	internal const string TimeFormat = "hh:mm";

	/// <summary>
	/// Writes a value with its own type (KAN-91): numbers as numbers, so Excel can calculate with prices and
	/// quantities; dates as dates; everything else as text. Text that looks like a number (a code such as "0012")
	/// stays text, because the property is text.
	/// </summary>
	internal static void WriteCell( IRange cell, object? value )
	{
		switch ( value )
		{
			case null:
				cell.Text = string.Empty;
				break;
			case double or float or decimal or int or long or short or byte or uint or ulong or ushort or sbyte:
				cell.Number = Convert.ToDouble( value, CultureInfo.InvariantCulture );
				break;
			case DateTime date:
				cell.DateTime = date;
				cell.NumberFormat = DateFormat;
				break;
			case DateOnly date:
				cell.DateTime = date.ToDateTime( TimeOnly.MinValue );
				cell.NumberFormat = DateFormat;
				break;
			case TimeSpan time:
				// A time of day as Excel keeps it: a part of a day, so start and end times can be subtracted.
				cell.Number = time.TotalDays;
				cell.NumberFormat = TimeFormat;
				break;
			case TimeOnly time:
				cell.Number = time.ToTimeSpan().TotalDays;
				cell.NumberFormat = TimeFormat;
				break;
			default:
				cell.Text = value.ToString() ?? string.Empty;
				break;
		}
	}

	/// <summary>
	/// The basic layout of every export (KAN-91): a bold header row that stays in view while scrolling, and columns
	/// as wide as their content.
	/// </summary>
	internal static void ApplyBasicLayout( IWorksheet worksheet, int columnCount, int rowCount )
	{
		if ( columnCount == 0 )
			return;

		worksheet.Range [ 1, 1, 1, columnCount ].CellStyle.Font.Bold = true;
		worksheet.Range [ 2, 1 ].FreezePanes();
		worksheet.Range [ 1, 1, rowCount + 1, columnCount ].AutofitColumns();
	}

	/// <summary>
	/// Makes the export an Excel table (KAN-306): the user can sort and filter at once, refer to the table in formulas
	/// and queries, and make a chart or pivot table of it. A table needs a data row, so an empty export gets one
	/// empty row.
	/// </summary>
	internal static IListObject? CreateTable( IWorksheet worksheet, int columnCount, int rowCount, string name )
	{
		if ( columnCount == 0 )
			return null;

		var table = worksheet.ListObjects.Create( TableName( name ), worksheet.Range [ 1, 1, Math.Max( rowCount, 1 ) + 1, columnCount ] );
		table.BuiltInTableStyle = TableBuiltInStyles.TableStyleMedium2;

		// Room for the filter button in the header, so it does not cover the end of the header text.
		for ( int column = 1; column <= columnCount; column++ )
			worksheet.SetColumnWidth( column, worksheet.GetColumnWidth( column ) + 3 );

		return table;
	}

	/// <summary>An extra worksheet (KAN-306): headers, rows with their own types, the basic layout, an Excel table.</summary>
	internal static void WriteSheet( IWorksheet worksheet, ExcelSheet sheet )
	{
		for ( int col = 0; col < sheet.Headers.Count; col++ )
			worksheet.Range [ 1, col + 1 ].Text = sheet.Headers [ col ];

		for ( int row = 0; row < sheet.Rows.Count; row++ )
		{
			var values = sheet.Rows [ row ];
			for ( int col = 0; col < sheet.Headers.Count && col < values.Length; col++ )
				WriteCell( worksheet.Range [ row + 2, col + 1 ], values [ col ] );
		}

		ApplyBasicLayout( worksheet, sheet.Headers.Count, sheet.Rows.Count );
		CreateTable( worksheet, sheet.Headers.Count, sheet.Rows.Count, sheet.Name );
	}

	/// <summary>A valid worksheet name: at most 31 characters, without : \ / ? * [ ].</summary>
	internal static string SheetName( string name )
	{
		var cleaned = new string( name.Select( c => ":\\/?*[]".Contains( c ) ? '_' : c ).ToArray() ).Trim();
		if ( cleaned.Length == 0 )
			cleaned = "Export";
		return cleaned.Length > 31 ? cleaned [ ..31 ] : cleaned;
	}

	/// <summary>A valid Excel table name: letters, digits and underscores, starting with a letter.</summary>
	internal static string TableName( string name )
	{
		var builder = new StringBuilder();
		foreach ( var c in name )
			builder.Append( char.IsLetterOrDigit( c ) ? c : '_' );

		var result = builder.ToString().Trim( '_' );
		if ( result.Length == 0 )
			return "Export";
		return char.IsLetter( result [ 0 ] ) ? result : "T_" + result;
	}

	/// <summary>Excel shows at most 7 nested row groups.</summary>
	private const int MaxOutlineDepth = 7;

	/// <summary>
	/// Shows a tree in Excel (KAN-148): the tree column indents one step per level, and every branch is a row group,
	/// so it can be collapsed with the buttons 1, 2, 3 on the left. The group button sits at the parent row above its
	/// children. A flat grid (no levels) is left as it is.
	/// </summary>
	internal static void ApplyHierarchy<T>( IWorksheet worksheet, ExportData<T> exportData )
	{
		var levels = exportData.Levels;
		if ( levels.Count == 0 || levels.Count != exportData.Items.Count )
			return;

		const int firstDataRow = 2;
		int column = exportData.ColumnInfos.FindIndex( c => c.MappingName == exportData.HierarchyColumn ) + 1;
		if ( column < 1 )
			column = 1;

		for ( int i = 0; i < levels.Count; i++ )
		{
			if ( levels [ i ] > 0 )
				worksheet.Range [ firstDataRow + i, column ].CellStyle.IndentLevel = Math.Min( levels [ i ], 15 );
		}

		worksheet.PageSetup.IsSummaryRowBelow = false;

		// Each pass groups the runs of rows that lie at least this deep; nested passes give nested groups.
		int deepest = Math.Min( levels.Max(), MaxOutlineDepth );
		for ( int depth = 1; depth <= deepest; depth++ )
		{
			int start = -1;
			for ( int i = 0; i <= levels.Count; i++ )
			{
				bool inside = i < levels.Count && levels [ i ] >= depth;
				if ( inside && start < 0 )
				{
					start = i;
				}
				else if ( !inside && start >= 0 )
				{
					worksheet.Range [ firstDataRow + start, 1, firstDataRow + i - 1, 1 ].Group( ExcelGroupBy.ByRows );
					start = -1;
				}
			}
		}
	}

	private string GetColumnHeader( GridColumn column, Dictionary<string, string>? columnHeaderOverrides ) =>
		ExportHeaders.Resolve( column.MappingName, column.HeaderText, columnHeaderOverrides, _languageProvider );

	private string GetColumnHeader( TreeGridColumn column, Dictionary<string, string>? columnHeaderOverrides ) =>
		ExportHeaders.Resolve( column.MappingName, column.HeaderText, columnHeaderOverrides, _languageProvider );

	private async Task ShowSuccessMessageAsync( string filePath, int recordCount )
	{
		try
		{
			var message = _languageProvider?.GetTranslation("ExportGeneralSuccess")
						  ?.Replace("{count}", recordCount.ToString( CultureInfo.CurrentCulture ), StringComparison.Ordinal)
						  ?.Replace("{file}", Path.GetFileName(filePath), StringComparison.Ordinal)
						  ?? $"Exported {recordCount} records to {Path.GetFileName(filePath)}";

			if ( Application.Current != null )
			{
				await Application.Current.Dispatcher.InvokeAsync( () =>
				{
					AppMessageBox.Show( message, "Export Complete", MessageBoxButton.OK, MessageBoxImage.Information );
				} );
			}
		}
		catch { }
	}

	#endregion
}