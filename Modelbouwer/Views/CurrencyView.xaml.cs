using System.Windows.Threading;

using Microsoft.Win32;

using Syncfusion.UI.Xaml.Grid;

namespace Modelbouwer.Views;

/// <summary>
/// Interaction logic for CurrencyView.xaml
/// </summary>
public partial class CurrencyView : UserControl
{
	private readonly CsvExportService _csvExportService;
	private readonly ExcelExportService _excelExportService;
	public bool ExportIds { get; set; } = true;
	public string CsvSeparator { get; set; } = ";";
	public bool IncludeHeaders { get; set; } = true;
	public Encoding CsvEncoding { get; set; } = Encoding.UTF8;

	public CurrencyView( CurrencyPageViewModel viewModel, CsvExportService csvExportService, ExcelExportService excelExportService )
	{
		InitializeComponent();
		DataContext = viewModel;
		_csvExportService = csvExportService;
		_excelExportService = excelExportService;
		Loaded += CurrencyView_Loaded;
	}

	private void CurrencyView_Loaded( object sender, RoutedEventArgs e )
	{
		if ( DataContext is CurrencyPageViewModel vm )
		{
			vm.RefreshGridFilter = () =>
			{
				SfDataGrid.View?.RefreshFilter();
				SfDataGrid.UpdateLayout();
				vm.VisibleCurrencyCount = SfDataGrid.View?.Records.Count ?? 0;
			};
		}
	}

	private void CurrencyDataGrid_Loaded( object sender, RoutedEventArgs e )
	{
		if ( sender is not SfDataGrid grid )
			return;

		if ( DataContext is not CurrencyPageViewModel vm )
			return;

		_ = grid.Dispatcher.BeginInvoke(
			new Action( () =>
			{
				if ( grid.View == null )
					return;

				grid.View.Filter = vm.FilterCurrency;
				grid.View.RefreshFilter();
				vm.VisibleCurrencyCount = grid.View.Records.Count;
			} ),
			DispatcherPriority.Loaded
		);
	}

	private void ButtonImport( object sender, RoutedEventArgs e )
	{
		var dialog = new Microsoft.Win32.OpenFileDialog
		{
			Filter = $"{Lang.ImportCSVFilter}",
		};

		if ( dialog.ShowDialog() == true )
		{
			// Haal de lijst op uit de DataGrid
			if ( SfDataGrid.ItemsSource is List<CurrencyModel> currencies )
			{
				// Voer de import uit
				var result = CsvImportService.ImportCsv(
				filePath: dialog.FileName,
				existingRecords: currencies,
				columnMappings: CurrencyModel.ColumnMappings, // mapping van UI naar property
                uniqueProperty: nameof(CurrencyModel.CurrencyName) // unieke kolom
            );

				AppMessageBox.Show(
					$"{Lang.ImportMessagboxCompletedRead}: {result.TotalRows}\n" +
					$"{Lang.ImportMessagboxCompletedImported}: {result.Imported}\n" +
					$"{Lang.ImportMessagboxCompletedSkipped}: {result.Skipped}\n" +
					$"{Lang.ImportMessagboxCompletedModified}: {result.Updated}",
					$"{Lang.ImportMessagboxCompletedTitle}",
					MessageBoxButton.OK,
					MessageBoxImage.Information
				);

				// Forceer datagrid refresh
				SfDataGrid.View.Refresh();
			}
			else
			{
				AppMessageBox.Show( "De ItemsSource van de DataGrid is geen List<CurrencyModel>.", "Fout", MessageBoxButton.OK, MessageBoxImage.Error );
			}
		}
	}

	private async void ButtonCSVExport( object sender, RoutedEventArgs e )
	{
		try
		{
			// KAN-378: the visible columns of the list or all data
			if ( ExportChoiceDialog.Ask( this ) is not { } choice )
				return;

			var dialog = new SaveFileDialog
			{
				Filter = Lang.ExportGeneralCSVFilter ?? "CSV files (*.csv)|*.csv",
				DefaultExt = ".csv",
				FileName = $"{Lang.ExportCurrenciesFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>();

			foreach ( var mapping in CurrencyModel.ColumnMappings )
			{
				columnHeaders [ mapping.Key ] = mapping.Value [ 0 ];
			}

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				if ( choice == ExportColumns.All )
					await _csvExportService.ExportAllDataToCsvAsync( SfDataGrid, dialog.FileName, ( IExcelExportSource<CurrencyModel> ) DataContext );
				else
					await _csvExportService.ExportToCsvAsync<CurrencyModel>(
					SfDataGrid,
					dialog.FileName,
					columnHeaders );
			}
		}
		catch ( Exception ex )
		{
			AppMessageBox.Show( ex.Message, Lang.ExportGeneralFailedMessageboxTitle, MessageBoxButton.OK, MessageBoxImage.Error );
		}
	}

	private async void ButtonExcelExport( object sender, RoutedEventArgs e )
	{
		try
		{
			// KAN-378: the visible columns of the list or all data
			if ( ExportChoiceDialog.Ask( this ) is not { } choice )
				return;

			var dialog = new SaveFileDialog
			{
				Filter = Lang.ExportGeneralExcelFilter ?? "Excel Bestanden (*.xlsx)|*.xlsx|Alle Bestanden (*.*)|*.*",
				DefaultExt = ".xlsx",
				FileName = $"{Lang.ExportCurrenciesFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>
			{
				{ "CurrencyCode", Lang.ExportCurrenciesHeaderCode },
				{ "CurrencyName", Lang.ExportCurrenciesHeaderName },
				{ "CurrencySymbol", Lang.ExportCurrenciesHeaderSymbol },
				{ "CurrencyConversionRate",  Lang.ExportCurrenciesHeaderConversionRate }
			};

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				await _excelExportService.ExportToExcelAsync( SfDataGrid, dialog.FileName, ( IExcelExportSource<CurrencyModel> ) DataContext, choice );
			}
		}
		catch ( Exception ex )
		{
			AppMessageBox.Show( ex.Message, Lang.ExportGeneralFailedMessageboxTitle, MessageBoxButton.OK, MessageBoxImage.Error );
		}
	}
}