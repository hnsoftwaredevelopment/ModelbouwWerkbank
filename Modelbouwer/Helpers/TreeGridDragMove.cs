using Syncfusion.UI.Xaml.TreeGrid;

namespace Modelbouwer.Helpers;

/// <summary>
/// Drag a row of a tree onto another row to move it there (KAN-359). Dropping on a row makes the item a sub item of
/// that row; dropping above or below a row places it next to that row (under the same parent, or at the top level).
/// The screen's view model (<see cref="ITreeMoveTarget"/>) checks the move and saves it at once; places that are not
/// allowed (under itself or under one of its own sub items) show no drop mark.
/// </summary>
public static class TreeGridDragMove
{
	public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
		"IsEnabled", typeof( bool ), typeof( TreeGridDragMove ), new PropertyMetadata( false, OnIsEnabledChanged ) );

	public static bool GetIsEnabled( DependencyObject element ) => (bool)element.GetValue( IsEnabledProperty );
	public static void SetIsEnabled( DependencyObject element, bool value ) => element.SetValue( IsEnabledProperty, value );

	// The item being dragged, kept on the grid between DragStart and Drop
	private static readonly DependencyProperty DraggedItemProperty = DependencyProperty.RegisterAttached(
		"DraggedItem", typeof( object ), typeof( TreeGridDragMove ) );

	private static void OnIsEnabledChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is not SfTreeGrid grid || e.NewValue is not true )
			return;

		grid.AllowDraggingRows = true;
		grid.AllowDrop = true;

		if ( grid.RowDragDropController == null )
		{
			grid.Loaded += AttachWhenLoaded;
			return;
		}

		Attach( grid );
	}

	private static void AttachWhenLoaded( object sender, RoutedEventArgs e )
	{
		var grid = (SfTreeGrid)sender;
		grid.Loaded -= AttachWhenLoaded;
		if ( grid.RowDragDropController != null )
			Attach( grid );
	}

	private static void Attach( SfTreeGrid grid )
	{
		var controller = grid.RowDragDropController;
		controller.DragStart += ( _, args ) => OnDragStart( grid, args );
		controller.DragOver += ( _, args ) => OnDragOver( grid, args );
		controller.Drop += ( _, args ) => OnDrop( grid, args );
	}

	/// <summary>The new parent for a drop; false when the place means nothing for a move.</summary>
	internal static bool TryGetNewParent( object? targetItem, object? targetParentItem, DropPosition position, out object? newParent )
	{
		switch ( position )
		{
			case DropPosition.DropAsChild:
				newParent = targetItem;
				return targetItem != null;

			case DropPosition.DropAbove:
			case DropPosition.DropBelow:
				newParent = targetParentItem; // null: next to a top-level item, so at the top level
				return true;

			default:
				newParent = null;
				return false;
		}
	}

	private static void OnDragStart( SfTreeGrid grid, TreeGridRowDragStartEventArgs e )
	{
		var item = e.DraggingNodes?.Count == 1 ? e.DraggingNodes [ 0 ].Item : null;
		grid.SetValue( DraggedItemProperty, item );
		if ( item == null || grid.DataContext is not ITreeMoveTarget )
			e.Handled = true; // only one item at a time
	}

	private static void OnDragOver( SfTreeGrid grid, TreeGridRowDragOverEventArgs e )
	{
		var item = grid.GetValue( DraggedItemProperty );
		if ( item == null || grid.DataContext is not ITreeMoveTarget target ||
			!TryGetNewParent( e.TargetNode?.Item, e.TargetNode?.ParentNode?.Item, e.DropPosition, out var newParent ) ||
			!target.CanMove( item, newParent ) )
		{
			e.ShowDragUI = false;
			e.Handled = true;
		}
	}

	private static async void OnDrop( SfTreeGrid grid, TreeGridRowDropEventArgs e )
	{
		// The tree is rebuilt from the database after the move, so the grid must not move the row itself
		e.Handled = true;

		try
		{
			var item = grid.GetValue( DraggedItemProperty );
			grid.ClearValue( DraggedItemProperty );
			if ( item != null && grid.DataContext is ITreeMoveTarget target &&
				TryGetNewParent( e.TargetNode?.Item, e.TargetNode?.ParentNode?.Item, e.DropPosition, out var newParent ) )
			{
				await target.MoveAsync( item, newParent );
			}
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Tree drop failed: {ex}" );
		}
	}
}
