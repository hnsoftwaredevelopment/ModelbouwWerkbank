using System.Windows.Threading;

using Syncfusion.UI.Xaml.Grid;

namespace Modelbouwer.Views;

/// <summary>
/// Interaction logic for StockManagement.xaml. The columns, sorting, grouping and named views of the list are kept by
/// <see cref="GridColumns"/> (KAN-307).
/// </summary>
public partial class StockManagementView : UserControl
{
	public StockManagementView( StockManagementPageViewModel viewModel )
	{
		InitializeComponent();
		ApplyCurrentCultureFormatting();

		DataContext = viewModel;
		Loaded += StockManagementView_Loaded;
	}

	private void StockManagementView_Loaded( object sender, RoutedEventArgs e )
	{
		if ( DataContext is not StockManagementPageViewModel vm )
			return;

		vm.RefreshGridFilter = () =>
		{
			dataGrid.View?.RefreshFilter();
			vm.VisibleInventoryCount = dataGrid.View?.Records.Count ?? 0;
		};

		ApplyCurrentCultureFormatting();
	}

	private void ColumnsClick( object sender, RoutedEventArgs e ) => GridColumns.OpenChooser( dataGrid );

	private void StockManagementDataGrid_Loaded( object sender, RoutedEventArgs e )
	{
		if ( sender is not SfDataGrid grid )
			return;

		if ( DataContext is not StockManagementPageViewModel vm )
			return;

		_ = grid.Dispatcher.BeginInvoke(
			new Action( () =>
			{
				if ( grid.View == null )
					return;

				grid.View.Filter = vm.FilterInventory;
				grid.View.RefreshFilter();
				vm.VisibleInventoryCount = grid.View.Records.Count;
			} ),
			DispatcherPriority.Loaded
		);
	}

	private void ApplyCurrentCultureFormatting()
	{
		var culture = CultureInfo.CurrentCulture;
		Language = System.Windows.Markup.XmlLanguage.GetLanguage( culture.IetfLanguageTag );

		foreach ( var column in dataGrid.Columns.OfType<GridNumericColumn>() )
		{
			column.NumberDecimalSeparator = culture.NumberFormat.NumberDecimalSeparator;
			column.NumberGroupSeparator = culture.NumberFormat.NumberGroupSeparator;
			column.NumberGroupSizes = new System.Windows.Media.Int32Collection( culture.NumberFormat.NumberGroupSizes );
		}
	}
}
