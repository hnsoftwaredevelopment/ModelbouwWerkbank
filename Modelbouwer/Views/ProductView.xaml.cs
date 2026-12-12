using System.Windows.Threading;

using Microsoft.Win32;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.ScrollAxis;

namespace Modelbouwer.Views;

/// <summary>
/// Interaction logic for ProductViewxaml.xaml
/// </summary>
public partial class ProductView : UserControl
{
	private readonly CsvExportService _csvExportService;
	private readonly ExcelExportService _excelExportService;
	public bool ExportIds { get; set; } = true;
	public string CsvSeparator { get; set; } = ";";
	public bool IncludeHeaders { get; set; } = true;
	public Encoding CsvEncoding { get; set; } = Encoding.UTF8;

	public ProductView( ProductPageViewModel viewModel, CsvExportService csvExportService, ExcelExportService excelExportService )
	{
		InitializeComponent();
		DataContext = viewModel;
		_csvExportService = csvExportService;
		_excelExportService = excelExportService;
		Loaded += ProductView_Loaded;
		Unloaded += ( _, _ ) => viewModel.PropertyChanged -= ViewModel_PropertyChanged;
	}

	/// <summary>Passes the rows selected with Ctrl/Shift-click to the view model, for bulk editing (KAN-372).</summary>
	private void ProductDataGrid_SelectionChanged( object? sender, Syncfusion.UI.Xaml.Grid.GridSelectionChangedEventArgs e )
	{
		if ( DataContext is ProductPageViewModel vm && sender is Syncfusion.UI.Xaml.Grid.SfDataGrid grid )
			vm.BulkSelection = grid.SelectedItems.OfType<ProductModel>().ToList();
	}

	private void ProductView_Loaded( object sender, RoutedEventArgs e )
	{
		if ( DataContext is ProductPageViewModel vm )
		{
			vm.RefreshGridFilter = () =>
			{
				SfDataGrid.View?.RefreshFilter();
				SfDataGrid.UpdateLayout();
				vm.VisibleProductCount = SfDataGrid.View?.Records.Count ?? 0;
			};

			vm.PropertyChanged -= ViewModel_PropertyChanged;
			vm.PropertyChanged += ViewModel_PropertyChanged;
		}
	}

	/// <summary>
	/// After a (re)load, the grid can keep its current row on the first product while the view model selected another
	/// one (for example the product just saved). Puts the grid on the selected product and scrolls it into view.
	/// </summary>
	private void ViewModel_PropertyChanged( object? sender, System.ComponentModel.PropertyChangedEventArgs e )
	{
		if ( e.PropertyName != nameof( ProductPageViewModel.IsLoading ) || sender is not ProductPageViewModel { IsLoading: false } )
			return;

		_ = Dispatcher.BeginInvoke( new Action( () =>
		{
			if ( DataContext is not ProductPageViewModel { SelectedItem: { } selected } )
				return;

			SfDataGrid.SelectedItem = selected;
			SfDataGrid.CurrentItem = selected;

			var rowIndex = SfDataGrid.ResolveToRowIndex( selected );
			if ( rowIndex >= 0 )
				SfDataGrid.ScrollInView( new RowColumnIndex( rowIndex, 0 ) );
		} ), DispatcherPriority.Background );
	}

	private void ProductDataGrid_Loaded( object sender, RoutedEventArgs e )
	{
		if ( sender is not SfDataGrid grid )
			return;

		if ( DataContext is not ProductPageViewModel vm )
			return;

		_ = grid.Dispatcher.BeginInvoke(
			new Action( () =>
			{
				if ( grid.View == null )
					return;

				grid.View.Filter = vm.FilterProduct;
				grid.View.RefreshFilter();
				vm.VisibleProductCount = grid.View.Records.Count;

				// Ensure the selected item is visible and grid has focus
				if ( vm.SelectedItem != null )
				{
					int rowIndex = grid.ResolveToRowIndex( vm.SelectedItem );
					if ( rowIndex >= 0 )
					{
						grid.ScrollInView( new RowColumnIndex( rowIndex, 0 ) );
					}
					grid.Focus();
				}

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
			if ( SfDataGrid.ItemsSource is List<ProductModel> Products )
			{
				// Voer de import uit
				var result = CsvImportService.ImportCsv(
				filePath: dialog.FileName,
				existingRecords: Products,
				columnMappings: ProductModel.ColumnMappings, // mapping van UI naar property
				uniqueProperty: nameof(ProductModel.Name) // unieke kolom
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
				AppMessageBox.Show( "The ItemsSource of the DataGrid is not a List<ProductModel>.", "Error", MessageBoxButton.OK, MessageBoxImage.Error );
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

			// Stock and amount in order are loaded after the list; export only with the real figures (PR #85 review)
			if ( DataContext is ProductPageViewModel vm && !await vm.WaitForStockAsync() )
				return;

			var dialog = new SaveFileDialog
			{
				Filter = Lang.ExportGeneralCSVFilter ?? "CSV files (*.csv)|*.csv",
				DefaultExt = ".csv",
				FileName = $"{Lang.ExportProductsFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>();

			foreach ( var mapping in ProductModel.ColumnMappings )
			{
				columnHeaders [ mapping.Key ] = mapping.Value [ 0 ];
			}

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				if ( choice == ExportColumns.All )
					await _csvExportService.ExportAllDataToCsvAsync( SfDataGrid, dialog.FileName, ( IExcelExportSource<ProductModel> ) DataContext );
				else
					await _csvExportService.ExportToCsvAsync<ProductModel>(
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

			// Stock and amount in order are loaded after the list; export only with the real figures (PR #85 review)
			if ( DataContext is ProductPageViewModel vm && !await vm.WaitForStockAsync() )
				return;

			var dialog = new SaveFileDialog
			{
				Filter = Lang.ExportGeneralExcelFilter ?? "Excel Bestanden (*.xlsx)|*.xlsx|Alle Bestanden (*.*)|*.*",
				DefaultExt = ".xlsx",
				FileName = $"{Lang.ExportProductsFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>();

			foreach ( var mapping in ProductModel.ColumnMappings )
			{
				columnHeaders [ mapping.Key ] = mapping.Value [ 0 ];
			}

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				await _excelExportService.ExportToExcelAsync( SfDataGrid, dialog.FileName, ( IExcelExportSource<ProductModel> ) DataContext, choice );
			}
		}
		catch ( Exception ex )
		{
			AppMessageBox.Show( ex.Message, Lang.ExportGeneralFailedMessageboxTitle, MessageBoxButton.OK, MessageBoxImage.Error );
		}
	}

}