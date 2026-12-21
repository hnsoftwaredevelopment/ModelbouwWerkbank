using System.Collections;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;

using sfGridColumn = Syncfusion.UI.Xaml.Grid.GridColumn;

namespace Modelbouwer.Services;

public class CsvExportService : IExportService
{
	public string Separator { get; set; } = ";";
	public Encoding Encoding { get; set; } = Encoding.UTF8;
	public bool IncludeBom { get; set; } = true;
	public bool IncludeHeaders { get; set; } = true;

	private readonly ILanguageProvider? _languageProvider;

	public CsvExportService( ILanguageProvider? languageProvider = null )
	{
		_languageProvider = languageProvider;
	}

	#region Public Export Methods

	public Task ExportToCsvAsync<T>(
		SfDataGrid dataGrid,
		string filePath,
		Dictionary<string, string>? columnHeaderOverrides = null,
		Func<T, sfGridColumn, string>? customValueFormatter = null )
	{
		return ExportSfDataGridAsync( dataGrid, filePath, columnHeaderOverrides, customValueFormatter );
	}

	public Task ExportToCsvAsync<T>(
		SfTreeGrid treeGrid,
		string filePath,
		Dictionary<string, string>? columnHeaderOverrides = null,
		Func<T, TreeGridColumn, string>? customValueFormatter = null ) => ExportSfTreeGridAsync( treeGrid, filePath, columnHeaderOverrides, customValueFormatter );

	/// <summary>
	/// All data of the items the grid shows (the columns of the Excel export), in the order and with the filter of the
	/// grid (KAN-378). Without columns of its own the screen exports its visible grid columns.
	/// </summary>
	public async Task ExportAllDataToCsvAsync<T>( SfDataGrid dataGrid, string filePath, IExcelExportSource<T> source )
	{
		if ( source.ExcelColumns.Count == 0 )
		{
			await ExportSfDataGridAsync<T>( dataGrid, filePath, null, null );
			return;
		}

		await WriteAllDataAsync( dataGrid.Dispatcher, () => PrepareDataGridExportData<T>( dataGrid, null ).Items, source.ExcelColumns, filePath );
	}

	/// <summary>The tree version of <see cref="ExportAllDataToCsvAsync{T}(SfDataGrid, string, IExcelExportSource{T})"/>.</summary>
	public async Task ExportAllDataToCsvAsync<T>( SfTreeGrid treeGrid, string filePath, IExcelExportSource<T> source )
	{
		if ( source.ExcelColumns.Count == 0 )
		{
			await ExportSfTreeGridAsync<T>( treeGrid, filePath, null, null );
			return;
		}

		await WriteAllDataAsync( treeGrid.Dispatcher, () => PrepareTreeGridExportData<T>( treeGrid, null ).Items, source.ExcelColumns, filePath );
	}

	/// <summary>
	/// The values are read on the UI thread, where the screen changes its lists (a new brand during a web import);
	/// only writing the file happens in the background (PR #85 review).
	/// </summary>
	private async Task WriteAllDataAsync<T>( System.Windows.Threading.Dispatcher dispatcher, Func<List<T>> getItems, IReadOnlyList<ExcelColumn<T>> columns, string filePath )
	{
		var (csv, count) = await dispatcher.InvokeAsync( () =>
		{
			var items = getItems();
			return (GenerateCsvContent( items, columns, CultureInfo.CurrentCulture ), items.Count);
		} );
		await Task.Run( () => File.WriteAllText( filePath, csv, Encoding ) );
		await ShowSuccessMessageAsync( filePath, count );
	}

	/// <summary>CSV of the given columns; numbers and dates as the user's language writes them.</summary>
	internal string GenerateCsvContent<T>( IReadOnlyList<T> items, IReadOnlyList<ExcelColumn<T>> columns, CultureInfo culture )
	{
		var csv = new StringBuilder();
		if ( IncludeBom )
			csv.Append( '\uFEFF' );

		if ( IncludeHeaders )
			csv.AppendLine( string.Join( Separator, columns.Select( c => FormatValueForCsv( c.Header ) ) ) );

		foreach ( var item in items )
		{
			csv.AppendLine( string.Join( Separator, columns.Select( c =>
			{
				object? value;
				try
				{
					value = c.Value( item );
				}
				catch ( Exception ex ) when ( ex is not OutOfMemoryException )
				{
					value = null;
				}

				var text = value switch
				{
					null => string.Empty,
					DateOnly date => date.ToString( "d", culture ),
					DateTime dateTime => dateTime.TimeOfDay == TimeSpan.Zero ? dateTime.ToString( "d", culture ) : dateTime.ToString( "g", culture ),
					IFormattable formattable => formattable.ToString( null, culture ),
					_ => value.ToString() ?? string.Empty
				};
				return FormatValueForCsv( text );
			} ) ) );
		}

		return csv.ToString();
	}

	#endregion

	#region Internal Export Implementations

	private async Task ExportSfDataGridAsync<T>(
		SfDataGrid dataGrid,
		string filePath,
		Dictionary<string, string>? columnHeaderOverrides,
		Func<T, sfGridColumn, string>? customValueFormatter )
	{
		ExportData<T>? exportData = null;

		await dataGrid.Dispatcher.InvokeAsync( () =>
		{
			exportData = PrepareDataGridExportData<T>( dataGrid, columnHeaderOverrides );
		} );

		if ( exportData == null )
			return;

		await Task.Run( () =>
		{
			var csv = GenerateCsvContent<T, sfGridColumn>(exportData, customValueFormatter);
			File.WriteAllText( filePath, csv, Encoding );
		} );

		await ShowSuccessMessageAsync( filePath, exportData.Items.Count );
	}

	private async Task ExportSfTreeGridAsync<T>(
		SfTreeGrid treeGrid,
		string filePath,
		Dictionary<string, string>? columnHeaderOverrides,
		Func<T, TreeGridColumn, string>? customValueFormatter )
	{
		ExportData<T>? exportData = null;

		await treeGrid.Dispatcher.InvokeAsync( () =>
		{
			exportData = PrepareTreeGridExportData<T>( treeGrid, columnHeaderOverrides );
		} );

		if ( exportData == null )
			return;

		await Task.Run( () =>
		{
			var csv = GenerateCsvContent<T, TreeGridColumn>(exportData, customValueFormatter);
			File.WriteAllText( filePath, csv, Encoding );
		} );

		await ShowSuccessMessageAsync( filePath, exportData.Items.Count );
	}

	#endregion

	#region Prepare Export Data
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

	internal ExportData<T> PrepareTreeGridExportData<T>( SfTreeGrid grid, Dictionary<string, string>? columnHeaderOverrides )
	{
		var exportData = new ExportData<T>();

		foreach ( var column in grid.Columns )
		{
			// Hidden tree columns stay out, as in the Excel export and the CSV export of a data grid (KAN-91).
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

		// The nodes the filter shows, in the sort order of the grid, collapsed ones too: as the Excel export (PR #85 review)
		ExcelExportService.AddTreeItems( grid, exportData );

		return exportData;
	}

	internal void AddItemAndChildren<T>( T item, ExportData<T> exportData, string childPropertyName )
	{
		// Add current item
		exportData.Items.Add( item );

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
						AddItemAndChildren( childItem, exportData, childPropertyName );
					}
				}
			}
		}
	}
	#endregion

	#region CSV Generation

	internal string GenerateCsvContent<T, TColumn>(
		ExportData<T> exportData,
		Func<T, TColumn, string>? customValueFormatter )
		where TColumn : class
	{
		var csvBuilder = new StringBuilder();

		if ( IncludeBom )
			csvBuilder.Append( '\uFEFF' );

		if ( IncludeHeaders )
			csvBuilder.AppendLine( string.Join( Separator, exportData.Headers.Select( FormatValueForCsv ) ) );

		foreach ( var item in exportData.Items )
		{
			var rowValues = new List<string>();

			foreach ( var columnInfo in exportData.ColumnInfos )
			{
				string value;
				try
				{
					if ( customValueFormatter != null && columnInfo.Column is TColumn col )
						value = customValueFormatter( item, col );
					else
						value = GetCellValueSafely( item, columnInfo.MappingName );
				}
				catch
				{
					value = GetCellValueSafely( item, columnInfo.MappingName );
				}

				rowValues.Add( FormatValueForCsv( value ) );
			}

			csvBuilder.AppendLine( string.Join( Separator, rowValues ) );
		}

		return csvBuilder.ToString();
	}

	private string GetCellValueSafely<T>( T item, string mappingName )
	{
		try
		{
			var prop = typeof(T).GetProperty(mappingName);
			if ( prop != null )
			{
				var val = prop.GetValue(item);
				return val?.ToString() ?? string.Empty;
			}
		}
		catch { }

		return string.Empty;
	}

	#endregion

	#region Column Headers

	private string GetColumnHeader( sfGridColumn column, Dictionary<string, string>? columnHeaderOverrides ) =>
		ExportHeaders.Resolve( column.MappingName, column.HeaderText, columnHeaderOverrides, _languageProvider );

	private string GetColumnHeader( TreeGridColumn column, Dictionary<string, string>? columnHeaderOverrides ) =>
		ExportHeaders.Resolve( column.MappingName, column.HeaderText, columnHeaderOverrides, _languageProvider );

	#endregion

	#region Helpers

	internal string FormatValueForCsv( string value )
	{
		if ( string.IsNullOrEmpty( value ) )
			return string.Empty;

		if ( value.Contains( Separator, StringComparison.Ordinal ) || value.Contains( '"', StringComparison.Ordinal ) || value.Contains( '\n', StringComparison.Ordinal ) || value.Contains( '\r', StringComparison.Ordinal ) )
			return $"\"{value.Replace( "\"", "\"\"", StringComparison.Ordinal )}\"";

		return value;
	}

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