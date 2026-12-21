using Syncfusion.UI.Xaml.Grid;

namespace Modelbouwer.Views;

/// <summary>Lists where a master data item is used; double-click or Open returns the line to jump to (KAN-149).</summary>
public partial class WhereUsedWindow : Window
{
	public WhereUsedItemModel? SelectedUsage { get; private set; }

	public WhereUsedWindow( string itemName, List<WhereUsedItemModel> usages )
	{
		InitializeComponent();
		Title = string.Format( CultureInfo.CurrentCulture, Lang.WhereUsedWindowTitle, itemName );
		TitleText.Text = Title;
		HintText.Text = usages.Count == 0 ? Lang.WhereUsedNone : Lang.WhereUsedHint;
		UsageGrid.ItemsSource = usages;

		// Only the detail columns that apply to these lines, each with a header that says what it holds.
		foreach ( var (mappingName, visible) in VisibleDetailColumns( usages ) )
		{
			var column = UsageGrid.Columns.FirstOrDefault( c => c.MappingName == mappingName );
			if ( column != null )
				column.IsHidden = !visible;
		}
	}

	/// <summary>Per detail column: true when at least one line has a value for it.</summary>
	internal static IEnumerable<(string MappingName, bool Visible)> VisibleDetailColumns( IReadOnlyCollection<WhereUsedItemModel> usages ) =>
	[
		(nameof( WhereUsedItemModel.ContactName ), usages.Any( u => !string.IsNullOrWhiteSpace( u.ContactName ) )),
		(nameof( WhereUsedItemModel.SupplierProductNumber ), usages.Any( u => !string.IsNullOrWhiteSpace( u.SupplierProductNumber ) )),
		(nameof( WhereUsedItemModel.OrderDate ), usages.Any( u => u.OrderDate != null )),
		(nameof( WhereUsedItemModel.TimeEntries ), usages.Any( u => u.TimeEntries != null )),
		(nameof( WhereUsedItemModel.AmountUsed ), usages.Any( u => u.AmountUsed != null ))
	];

	private void UsageGrid_SelectionChanged( object? sender, GridSelectionChangedEventArgs e ) =>
		OpenButton.IsEnabled = UsageGrid.SelectedItem is WhereUsedItemModel;

	private void UsageGrid_CellDoubleTapped( object? sender, GridCellDoubleTappedEventArgs e )
	{
		if ( e.Record is WhereUsedItemModel usage )
			Accept( usage );
	}

	private void OpenClick( object sender, RoutedEventArgs e )
	{
		if ( UsageGrid.SelectedItem is WhereUsedItemModel usage )
			Accept( usage );
	}

	private void Accept( WhereUsedItemModel usage )
	{
		SelectedUsage = usage;
		DialogResult = true;
	}
}

/// <summary>Opens the where-used window over the main window.</summary>
public static class WhereUsedDialogs
{
	public static WhereUsedItemModel? Show( string itemName, List<WhereUsedItemModel> usages )
	{
		var window = new WhereUsedWindow( itemName, usages )
		{
			Owner = Application.Current?.MainWindow
		};
		return window.ShowDialog() == true ? window.SelectedUsage : null;
	}
}
