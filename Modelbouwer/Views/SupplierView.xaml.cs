using System.Windows.Threading;

using Microsoft.Win32;

using Syncfusion.UI.Xaml.Grid;

namespace Modelbouwer.Views;

/// <summary>
/// Interaction logic for SupplierView.xaml
/// </summary>
public partial class SupplierView : UserControl
{
	private readonly CsvExportService _csvExportService;
	private readonly ExcelExportService _excelExportService;
	public bool ExportIds { get; set; } = true;
	public string CsvSeparator { get; set; } = ";";
	public bool IncludeHeaders { get; set; } = true;
	public Encoding CsvEncoding { get; set; } = Encoding.UTF8;

	public SupplierView( SupplierPageViewModel viewModel, CsvExportService csvExportService, ExcelExportService excelExportService )
	{
		InitializeComponent();
		DataContext = viewModel;
		_csvExportService = csvExportService;
		_excelExportService = excelExportService;
		Loaded += SupplierView_Loaded;
	}

	private void SupplierView_Loaded( object sender, RoutedEventArgs e )
	{
		if ( DataContext is SupplierPageViewModel vm )
		{
			vm.RefreshGridFilter = () =>
			{
				SfDataGrid.View?.RefreshFilter();
				SfDataGrid.UpdateLayout();
				vm.VisibleSupplierCount = SfDataGrid.View?.Records.Count ?? 0;
			};
		}
	}

	private void SupplierDataGrid_Loaded( object sender, RoutedEventArgs e )
	{
		if ( sender is not SfDataGrid grid )
			return;

		if ( DataContext is not SupplierPageViewModel vm )
			return;

		_ = grid.Dispatcher.BeginInvoke(
			new Action( () =>
			{
				if ( grid.View == null )
					return;

				grid.View.Filter = vm.FilterSupplier;
				grid.View.RefreshFilter();
				vm.VisibleSupplierCount = grid.View.Records.Count;
			} ),
			DispatcherPriority.Loaded
		);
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
				FileName = $"{Lang.ExportSuppliersFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>();

			foreach ( var mapping in SupplierModel.ColumnMappings )
			{
				columnHeaders [ mapping.Key ] = mapping.Value [ 0 ];
			}

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				if ( choice == ExportColumns.All )
					await _csvExportService.ExportAllDataToCsvAsync( SfDataGrid, dialog.FileName, ( IExcelExportSource<SupplierModel> ) DataContext );
				else
					await _csvExportService.ExportToCsvAsync<SupplierModel>(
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
				FileName = $"{Lang.ExportSuppliersFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>();

			foreach ( var mapping in SupplierModel.ColumnMappings )
			{
				columnHeaders [ mapping.Key ] = mapping.Value [ 0 ];
			}

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				await _excelExportService.ExportToExcelAsync( SfDataGrid, dialog.FileName, ( IExcelExportSource<SupplierModel> ) DataContext, choice );
			}
		}
		catch ( Exception ex )
		{
			AppMessageBox.Show( ex.Message, Lang.ExportGeneralFailedMessageboxTitle, MessageBoxButton.OK, MessageBoxImage.Error );
		}
	}
}