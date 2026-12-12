using System.Windows.Threading;

using Microsoft.Win32;

using Syncfusion.UI.Xaml.TreeGrid;

namespace Modelbouwer.Views;

/// <summary>
/// Interaction logic for WorkTypeView.xaml
/// </summary>
public partial class WorkTypeView : UserControl
{
	private readonly CsvExportService _csvExportService;
	private readonly ExcelExportService _excelExportService;
	public bool ExportIds { get; set; } = true;
	public string CsvSeparator { get; set; } = ";";
	public bool IncludeHeaders { get; set; } = true;
	public Encoding CsvEncoding { get; set; } = Encoding.UTF8;

	public WorkTypeView( WorkTypePageViewModel viewModel, CsvExportService csvExportService, ExcelExportService excelExportService )
	{
		InitializeComponent();
		DataContext = viewModel;
		_csvExportService = csvExportService;
		_excelExportService = excelExportService;

		if ( DataContext is WorkTypePageViewModel vm )
		{
			// A save reloads the list; keep the branches the user had open.
			TreeGridExpansionState.KeepExpansion( SfGridTree, item => ( ( WorkTypeModel ) item ).WorktypeId, ( before, after ) =>
			{
				vm.BeforeTreeRebuild = before;
				vm.AfterTreeRebuild = after;
			} );

			vm._filterChanged += () =>
			{
				if ( SfGridTree.View == null )
					return;

				if ( string.IsNullOrWhiteSpace( vm.SearchText ) )
					SfGridTree.View.Filter = null;
				else
					SfGridTree.View.Filter = vm.FilterRecords;

				SfGridTree.View.RefreshFilter();
			};
		}

		Loaded += WorktypeView_Loaded;
	}

	private void WorktypeView_Loaded( object sender, RoutedEventArgs e )
	{
		if ( DataContext is WorkTypePageViewModel vm )
		{
			vm.RefreshGridFilter = () =>
			{
				SfGridTree.View?.RefreshFilter();
				SfGridTree.UpdateLayout();
			};
		}
	}

	private void WorktypeDataGrid_Loaded( object sender, RoutedEventArgs e )
	{
		if ( sender is not SfTreeGrid grid )
			return;

		if ( DataContext is not WorkTypePageViewModel vm )
			return;

		_ = grid.Dispatcher.BeginInvoke(
			new Action( () =>
			{
				if ( grid.View == null )
					return;

				grid.View.Filter = vm.FilterWorkType;
				grid.View.RefreshFilter();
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
			if ( SfGridTree.ItemsSource is List<WorkTypeModel> currencies )
			{
				// Voer de import uit
				var result = CsvImportService.ImportCsv(
				filePath: dialog.FileName,
				existingRecords: currencies,
				columnMappings: WorkTypeModel.ColumnMappings, // mapping van UI naar property
                uniqueProperty: nameof(WorkTypeModel.WorktypeName) // unieke kolom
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
				SfGridTree.View.Refresh();
			}
			else
			{
				AppMessageBox.Show( "The ItemsSource of the DataGrid is not a List<WorkTypeModel>.", "Error", MessageBoxButton.OK, MessageBoxImage.Error );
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
				FileName = $"{Lang.ExportWorkTypeFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.csv"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>();

			foreach ( var mapping in WorkTypeModel.ColumnMappings )
			{
				columnHeaders [ mapping.Key ] = mapping.Value [ 0 ];
			}

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				if ( choice == ExportColumns.All )
					await _csvExportService.ExportAllDataToCsvAsync( SfGridTree, dialog.FileName, ( IExcelExportSource<WorkTypeModel> ) DataContext );
				else
					await _csvExportService.ExportToCsvAsync<WorkTypeModel>(
					SfGridTree,
					dialog.FileName,
					columnHeaders,
					null );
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
				FileName = $"{Lang.ExportWorkTypeFileName}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
			};

			if ( dialog.ShowDialog() != true )
				return;

			var columnHeaders = new Dictionary<string, string>
			{
				{ "WorktypeName", Lang.ExportWorkTypeHeaderName }
			};

			using ( new UiBusyScope( CustomCursors.Exporting ) )
			{
				await _excelExportService.ExportToExcelAsync( SfGridTree, dialog.FileName, ( IExcelExportSource<WorkTypeModel> ) DataContext, choice );
			}
		}
		catch ( Exception ex )
		{
			AppMessageBox.Show( ex.Message, Lang.ExportGeneralFailedMessageboxTitle, MessageBoxButton.OK, MessageBoxImage.Error );
		}
	}
}