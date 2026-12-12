using System.Collections.Specialized;
using System.Windows.Controls;
using System.Windows.Threading;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;

namespace Modelbouwer.Helpers;

/// <summary>
/// KAN-307: gives a list its own column layout. Set <c>helpers:GridColumns.Key="Products"</c> on an SfDataGrid or
/// SfTreeGrid; the layout is kept under that key. <c>AllowViews</c> adds the named views. Right-click on the column
/// headers opens the column window or goes back to the standard layout.
/// </summary>
public static class GridColumns
{
	public static readonly DependencyProperty KeyProperty = DependencyProperty.RegisterAttached(
		"Key", typeof( string ), typeof( GridColumns ), new PropertyMetadata( null, OnKeyChanged ) );

	public static string? GetKey( DependencyObject d ) => (string?)d.GetValue( KeyProperty );
	public static void SetKey( DependencyObject d, string? value ) => d.SetValue( KeyProperty, value );

	public static readonly DependencyProperty AllowViewsProperty = DependencyProperty.RegisterAttached(
		"AllowViews", typeof( bool ), typeof( GridColumns ), new PropertyMetadata( false ) );

	public static bool GetAllowViews( DependencyObject d ) => (bool)d.GetValue( AllowViewsProperty );
	public static void SetAllowViews( DependencyObject d, bool value ) => d.SetValue( AllowViewsProperty, value );

	private static readonly DependencyProperty ControllerProperty = DependencyProperty.RegisterAttached(
		"Controller", typeof( GridLayoutController ), typeof( GridColumns ), new PropertyMetadata( null ) );

	/// <summary>The layout of the list, once it has been loaded; null for a list without a key.</summary>
	public static GridLayoutController? GetController( DependencyObject? d ) => d?.GetValue( ControllerProperty ) as GridLayoutController;

	/// <summary>Raised on the grid once its layout is applied, so a view picker can follow it.</summary>
	public static event EventHandler<GridLayoutController>? ControllerCreated;

	private static void OnKeyChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is FrameworkElement element && e.OldValue == null && e.NewValue is string )
			element.Loaded += OnLoaded;
	}

	private static async void OnLoaded( object sender, RoutedEventArgs e )
	{
		var element = (FrameworkElement)sender;
		element.Loaded -= OnLoaded;
		if ( GetController( element ) != null || GetKey( element ) is not { } key )
			return;

		IGridColumnsAdapter? adapter = element switch
		{
			SfDataGrid grid => new DataGridColumnsAdapter( grid ),
			SfTreeGrid tree => new TreeGridColumnsAdapter( tree ),
			_ => null
		};
		if ( adapter == null )
			return;

		var controller = new GridLayoutController( key, adapter, SettingsGridLayoutStore.Current, GetAllowViews( element ) );
		element.SetValue( ControllerProperty, controller );
		Hook( element, controller, adapter );

		try
		{
			await controller.LoadAsync();
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			// The standard layout stays; the list itself works
			Trace.TraceWarning( $"GridColumns: layout of {key} not loaded: {ex.Message}" );
		}

		ControllerCreated?.Invoke( element, controller );
	}

	private static void Hook( FrameworkElement element, GridLayoutController controller, IGridColumnsAdapter adapter )
	{
		// After the grid has finished its own work (the drop, the new sort): then read the layout
		void Later() => element.Dispatcher.BeginInvoke( controller.OnGridChanged, DispatcherPriority.Background );

		// Column widths: compare before and after dragging an edge, so only the columns the user sized are kept
		void Resizing( ColumnResizingReason reason, Action begin, Func<bool> end )
		{
			if ( reason is ColumnResizingReason.ResizeStarting or ColumnResizingReason.ResizingStarted )
				begin();
			else if ( reason == ColumnResizingReason.Resized )
				element.Dispatcher.BeginInvoke( () =>
				{
					if ( end() )
						controller.OnGridChanged();
				}, DispatcherPriority.Background );
		}

		switch ( element )
		{
			case SfDataGrid grid:
				grid.QueryColumnDragging += ( _, args ) =>
				{
					if ( args.Reason == QueryColumnDraggingReason.Dropped )
						Later();
				};
				grid.SortColumnsChanged += ( _, _ ) => Later();
				grid.GroupColumnDescriptions.CollectionChanged += ( _, args ) =>
				{
					if ( args.Action != NotifyCollectionChangedAction.Reset )
						Later();
				};
				if ( adapter is DataGridColumnsAdapter gridWidths )
					grid.ResizingColumns += ( _, args ) => Resizing( args.Reason, gridWidths.BeginResize, gridWidths.EndResize );
				grid.HeaderContextMenu ??= HeaderMenu( element );
				break;

			case SfTreeGrid tree:
				tree.ColumnDragging += ( _, args ) =>
				{
					if ( args.Reason == QueryColumnDraggingReason.Dropped )
						Later();
				};
				tree.SortColumnsChanged += ( _, _ ) => Later();
				if ( adapter is TreeGridColumnsAdapter treeWidths )
					tree.ResizingColumns += ( _, args ) => Resizing( args.Reason, treeWidths.BeginResize, treeWidths.EndResize );
				tree.HeaderContextMenu ??= HeaderMenu( element );
				break;
		}
	}

	private static ContextMenu HeaderMenu( FrameworkElement grid )
	{
		var choose = new MenuItem { Header = Lang.ColumnChooserMenu };
		choose.Click += ( _, _ ) => OpenChooser( grid );
		var reset = new MenuItem { Header = Lang.ColumnChooserRestoreDefaultMenu };
		reset.Click += async ( _, _ ) =>
		{
			if ( GetController( grid ) is { } controller )
				await controller.ResetAsync();
		};
		return new ContextMenu { Items = { choose, reset } };
	}

	/// <summary>Opens the column window of a list; does nothing for a list without a layout key.</summary>
	public static void OpenChooser( DependencyObject? grid )
	{
		if ( GetController( grid ) is not { } controller )
			return;

		var viewModel = new ColumnChooserViewModel( controller );
		var dialog = new ColumnChooserDialog( viewModel ) { Owner = Window.GetWindow( grid ) };
		if ( dialog.ShowDialog() == true )
			_ = controller.UpdateAsync( viewModel.WorkingSettings, viewModel.BuildLayout() );
	}
}
