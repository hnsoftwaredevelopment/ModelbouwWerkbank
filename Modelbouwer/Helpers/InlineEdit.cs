using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Syncfusion.UI.Xaml.ScrollAxis;
using Syncfusion.UI.Xaml.TreeGrid;
using Syncfusion.UI.Xaml.TreeGrid.Helpers;

namespace Modelbouwer.Helpers;

/// <summary>
/// KAN-384: adds and renames items in the list itself. Set <c>helpers:InlineEdit.Column="BrandName"</c> on an
/// SfDataGrid or SfTreeGrid whose data context is an <see cref="IInlineEditSource"/>; the column needs an EditTemplate
/// with a TextBox. Only that column can be edited: F2, a double click, the Rename button or a new item open it. Enter
/// keeps the name, Escape cancels; the view model decides what happens (save, select an existing item, or keep the
/// cell open).
/// </summary>
public static class InlineEdit
{
	public static readonly DependencyProperty ColumnProperty = DependencyProperty.RegisterAttached(
		"Column", typeof( string ), typeof( InlineEdit ), new PropertyMetadata( null, OnColumnChanged ) );

	public static string? GetColumn( DependencyObject d ) => (string?)d.GetValue( ColumnProperty );
	public static void SetColumn( DependencyObject d, string? value ) => d.SetValue( ColumnProperty, value );

	/// <summary>
	/// KAN-392: the command for "add sub item" in the context menu of a tree, such as AddSubCategoryCommand. Without it
	/// the menu has a plain "Add" instead of "Add main item" and "Add sub item".
	/// </summary>
	public static readonly DependencyProperty SubItemCommandProperty = DependencyProperty.RegisterAttached(
		"SubItemCommand", typeof( ICommand ), typeof( InlineEdit ), new PropertyMetadata( null ) );

	public static ICommand? GetSubItemCommand( DependencyObject d ) => (ICommand?)d.GetValue( SubItemCommandProperty );
	public static void SetSubItemCommand( DependencyObject d, ICommand? value ) => d.SetValue( SubItemCommandProperty, value );

	private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
		"State", typeof( EditState ), typeof( InlineEdit ), new PropertyMetadata( null ) );

	private static void OnColumnChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( e.OldValue != null || e.NewValue is not string )
			return;

		EditState? state = d switch
		{
			SfDataGrid grid => new DataGridState( grid ),
			SfTreeGrid tree => new TreeGridState( tree ),
			_ => null
		};
		if ( state != null )
			d.SetValue( StateProperty, state );
	}

	/// <summary>
	/// What both lists share: the link to the view model, focusing the editor, Enter and Escape, and keeping or refusing
	/// the name. The two lists only differ in how a row is found and how its cell is opened.
	/// </summary>
	private abstract class EditState
	{
		private readonly Control _list;
		private IInlineEditSource? _source;
		private bool _cancelling;
		private bool _committing;

		/// <summary>Set once the editor of the current edit has the focus; then the user may already be typing.</summary>
		private bool _editorFocused;

		// The lists handle Enter and Escape themselves before their own PreviewKeyDown handlers run (Herbert's test: the
		// log showed no key at all, and Escape ended the edit as a save). The key passes the parent of the list first.
		private UIElement? _keyHost;

		protected EditState( Control list )
		{
			_list = list;
			list.DataContextChanged += ( _, _ ) => Attach();
			list.Loaded += ( _, _ ) => HookKeys();
			list.Unloaded += ( _, _ ) => UnhookKeys();
			Attach();
		}

		protected string? ColumnName => GetColumn( _list );

		// ---- What each list does in its own way ----

		/// <summary>Shows the row of the item and makes its name cell current; the edit itself starts a moment later.</summary>
		protected abstract bool ShowNameCell( object item );

		protected abstract bool IsEditingNameCell { get; }
		protected abstract object? CurrentRecord { get; }
		protected abstract object? SelectedRecord { get; }
		protected abstract void EndEdit( bool commit );
		protected abstract bool BeginEditNow();
		protected abstract void ScrollTo( object item );

		// ---- Shared ----

		private void Attach()
		{
			if ( _source != null )
				_source.InlineEditRequested -= OnEditRequested;

			_source = _list.DataContext as IInlineEditSource;
			if ( _source != null )
				_source.InlineEditRequested += OnEditRequested;
			FillContextMenu();
		}

		private void HookKeys()
		{
			// The menu is filled before it is first shown: an empty menu does not open (Herbert's test: the trees had none)
			FillContextMenu();
			UnhookKeys();
			_keyHost = VisualTreeHelper.GetParent( _list ) as UIElement;
			if ( _keyHost != null )
				_keyHost.PreviewKeyDown += OnPreviewKeyDown;
		}

		private void UnhookKeys()
		{
			if ( _keyHost != null )
				_keyHost.PreviewKeyDown -= OnPreviewKeyDown;
			_keyHost = null;
		}

		/// <summary>
		/// KAN-392: right-click on a line. A tree with a sub item command offers "main item" and "sub item"; a flat list
		/// a plain "add". The commands are those of the toolbar, so they are enabled and disabled the same way.
		/// </summary>
		protected ContextMenu ContextMenu { get; } = new();

		/// <summary>Called when the list opens its menu, after the line under the mouse was selected.</summary>
		protected void FillContextMenu()
		{
			var menu = ContextMenu;
			menu.Items.Clear();
			if ( _source == null )
				return;

			var subItem = GetSubItemCommand( _list );
			if ( subItem != null )
			{
				menu.Items.Add( MenuItem( Lang.ContextMenuAddRoot, _source.AddCommand, "ToolBarAddRootIcon" ) );
				menu.Items.Add( MenuItem( Lang.ContextMenuAddSub, subItem, "ToolBarAddSubIcon" ) );
			}
			else
				menu.Items.Add( MenuItem( Lang.ContextMenuAddItem, _source.AddCommand, "ToolBarAddIcon" ) );

			menu.Items.Add( MenuItem( Lang.ContextMenuRename, _source.RenameCommand, "ToolBarRenameIcon" ) );
			menu.Items.Add( new Separator() );
			menu.Items.Add( MenuItem( Lang.ContextMenuDelete, _source.DeleteCommand, "ToolBarDeleteIcon" ) );
		}

		private MenuItem MenuItem( string header, ICommand command, string iconStyle ) => new()
		{
			Header = header,
			Command = command,
			Icon = _list.TryFindResource( iconStyle ) is Style style ? new Image { Style = style, Width = 16, Height = 16 } : null
		};

		/// <summary>The view model asks to edit an item: a new one, or Rename.</summary>
		private void OnEditRequested( object? sender, object item ) =>
			// After the list has added the new row to its view
			_list.Dispatcher.BeginInvoke( () => OpenEditor( item ), DispatcherPriority.Background );

		private void OpenEditor( object item )
		{
			if ( !ShowNameCell( item ) )
				return;

			// After the scroll the row is drawn; only then can the cell open its editor
			_list.Dispatcher.BeginInvoke( () =>
			{
				if ( IsEditingNameCell )
					return;

				_list.Focus();
				BeginEditNow();
			}, DispatcherPriority.Loaded );
		}

		/// <summary>Only the name column can be edited; the view model remembers the name to restore on Escape.</summary>
		protected bool OnBeginEdit( string? column, object? record )
		{
			if ( column != ColumnName || _source == null || _committing )
				return false;

			if ( record != null )
				_source.BeginInlineEdit( record );

			// The editor in focus with the whole name selected, so typing replaces it. The first time the list still
			// builds the editor, and the focus can land too early (Herbert's test): a second try puts it there.
			_editorFocused = false;
			_list.Dispatcher.BeginInvoke( () => FocusEditor( record ), DispatcherPriority.Input );
			_list.Dispatcher.BeginInvoke( () => FocusEditor( record ), DispatcherPriority.ContextIdle );
			return true;
		}

		private void FocusEditor( object? record )
		{
			if ( _editorFocused || !IsEditingNameCell )
				return;

			var editor = Keyboard.FocusedElement is TextBox focused && IsInList( focused )
				? focused
				: record == null ? null : FindEditor( _list, record );
			var gotFocus = editor != null && ( editor.IsKeyboardFocused || editor.Focus() );
			if ( editor == null || !gotFocus )
				return;

			editor.SelectAll();
			_editorFocused = true;
		}

		private bool IsInList( DependencyObject element )
		{
			for ( var current = element; current != null; current = VisualTreeHelper.GetParent( current ) )
			{
				if ( ReferenceEquals( current, _list ) )
					return true;
			}

			return false;
		}

		/// <summary>The TextBox of the edit template in the row of this record.</summary>
		private static TextBox? FindEditor( DependencyObject parent, object record )
		{
			for ( var i = 0; i < VisualTreeHelper.GetChildrenCount( parent ); i++ )
			{
				var child = VisualTreeHelper.GetChild( parent, i );
				if ( child is TextBox box && box.IsVisible && ReferenceEquals( box.DataContext, record ) )
					return box;

				if ( FindEditor( child, record ) is { } found )
					return found;
			}

			return null;
		}

		private void OnPreviewKeyDown( object? sender, KeyEventArgs e )
		{
			if ( e.Key is not (Key.Escape or Key.Enter) || e.OriginalSource is not DependencyObject origin || !IsInList( origin ) )
				return;

			var editor = Keyboard.FocusedElement as TextBox;
			var inEditor = editor != null && IsInList( editor );
			var editing = IsEditingNameCell;
			if ( !editing && !inEditor )
				return;

			e.Handled = true;
			var record = ( inEditor ? editor!.DataContext : null ) ?? CurrentRecord;

			if ( e.Key == Key.Escape )
			{
				// Cancelling until the list has finished this edit: an end-edit raised now or a moment later is never
				// taken as Enter (Herbert's test: Escape after a refused name tried to save that name again).
				_cancelling = true;
				EndEdit( false );
				if ( record != null && _source != null )
					_source.CancelInlineEdit( record );

				_list.Dispatcher.BeginInvoke( () => _cancelling = false, DispatcherPriority.ContextIdle );
			}
			else
			{
				// Keep the name; do not move to the next row
				EndEdit( true );
			}
		}

		/// <summary>The edit ended by Enter or by leaving the cell: the view model keeps or refuses the name.</summary>
		protected void OnEndEdit( object? record )
		{
			if ( _cancelling || _source == null || record == null )
				return;

			var source = _source;
			// Outside the list's own event: the save reloads the list, and a new row may be removed
			_list.Dispatcher.BeginInvoke( async () =>
			{
				_committing = true;
				bool done;
				try
				{
					done = await source.CommitInlineEditAsync( record );
				}
				catch ( Exception ex )
				{
					Trace.TraceWarning( $"InlineEdit: {ex.Message}" );
					done = true;
				}
				finally
				{
					_committing = false;
				}

				if ( !done )
					OpenEditor( record );
				else if ( SelectedRecord is { } selected )
					ScrollTo( selected );
			}, DispatcherPriority.Background );
		}
	}

	/// <summary>A flat list: brands, units, functions.</summary>
	private sealed class DataGridState : EditState
	{
		private readonly SfDataGrid _grid;

		public DataGridState( SfDataGrid grid ) : base( grid )
		{
			_grid = grid;
			grid.AllowEditing = true;
			grid.EditTrigger = EditTrigger.OnDoubleTap;
			grid.CurrentCellBeginEdit += ( _, e ) =>
			{
				if ( !OnBeginEdit( e.Column?.MappingName, _grid.GetRecordAtRowIndex( e.RowColumnIndex.RowIndex ) ) )
					e.Cancel = true;
			};
			grid.CurrentCellEndEdit += ( _, e ) => OnEndEdit( _grid.GetRecordAtRowIndex( e.RowColumnIndex.RowIndex ) );

			// KAN-392: right-click selects the line under the mouse, then shows add, rename and delete
			grid.RecordContextMenu = ContextMenu;
			grid.GridContextMenuOpening += ( _, e ) =>
			{
				if ( e.ContextMenuInfo is GridRecordContextMenuInfo { Record: { } record } )
					_grid.SelectedItem = record;
				FillContextMenu();
			};
		}

		private GridCurrentCellManager Manager => _grid.SelectionController.CurrentCellManager;

		protected override bool IsEditingNameCell =>
			Manager.CurrentCell?.IsEditing == true && Manager.CurrentCell.GridColumn?.MappingName == ColumnName;

		protected override object? CurrentRecord => _grid.GetRecordAtRowIndex( Manager.CurrentRowColumnIndex.RowIndex );
		protected override object? SelectedRecord => _grid.SelectedItem;

		protected override void EndEdit( bool commit ) => Manager.EndEdit( commit );
		protected override bool BeginEditNow() => Manager.BeginEdit();

		protected override bool ShowNameCell( object item )
		{
			var column = _grid.Columns.FirstOrDefault( c => c.MappingName == ColumnName );
			var rowIndex = column == null || _grid.View == null ? -1 : _grid.ResolveToRowIndex( item );
			if ( rowIndex < 0 )
				return false;

			var cell = new RowColumnIndex( rowIndex, _grid.ResolveToScrollColumnIndex( _grid.Columns.IndexOf( column! ) ) );
			_grid.ScrollInView( cell );
			_grid.SelectedItem = item;
			_grid.MoveCurrentCell( cell );
			_grid.Focus();
			return true;
		}

		protected override void ScrollTo( object item )
		{
			if ( _grid.ResolveToRowIndex( item ) is var row and >= 0 )
				_grid.ScrollInView( new RowColumnIndex( row, 0 ) );
		}
	}

	/// <summary>A tree: categories, storage locations, work types. A new sub item opens under its expanded parent.</summary>
	private sealed class TreeGridState : EditState
	{
		private readonly SfTreeGrid _tree;

		public TreeGridState( SfTreeGrid tree ) : base( tree )
		{
			_tree = tree;
			tree.AllowEditing = true;
			tree.EditTrigger = EditTrigger.OnDoubleTap;
			tree.CurrentCellBeginEdit += ( _, e ) =>
			{
				if ( !OnBeginEdit( e.Column?.MappingName, _tree.GetNodeAtRowIndex( e.RowColumnIndex.RowIndex )?.Item ) )
					e.Cancel = true;
			};
			tree.CurrentCellEndEdit += ( _, e ) => OnEndEdit( _tree.GetNodeAtRowIndex( e.RowColumnIndex.RowIndex )?.Item );

			// KAN-392: right-click selects the line under the mouse, then shows main item, sub item, rename and delete.
			// The tree never opened its RecordContextMenu here (Herbert's test, the log showed no opening at all), so the
			// mouse press selects the line and the release opens the menu at the mouse.
			tree.PreviewMouseRightButtonDown += ( _, e ) =>
			{
				if ( RecordUnder( e.OriginalSource as DependencyObject ) is { } record )
					_tree.SelectedItem = record;
			};
			tree.AddHandler( UIElement.MouseRightButtonUpEvent, new MouseButtonEventHandler( ( _, e ) =>
			{
				if ( RecordUnder( e.OriginalSource as DependencyObject ) == null )
					return;

				_tree.Dispatcher.BeginInvoke( () =>
				{
					if ( ContextMenu.IsOpen )
						return;

					FillContextMenu();
					ContextMenu.PlacementTarget = _tree;
					ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint;
					ContextMenu.IsOpen = true;
				}, DispatcherPriority.Input );
			} ), handledEventsToo: true );
		}

		/// <summary>The line of the tree under the mouse: the data item of the first cell found from the clicked element up.</summary>
		private object? RecordUnder( DependencyObject? element )
		{
			for ( var current = element; current != null && !ReferenceEquals( current, _tree ); current = VisualTreeHelper.GetParent( current ) )
			{
				if ( current is FrameworkElement { DataContext: { } data } && !ReferenceEquals( data, _tree.DataContext )
					&& _tree.ResolveToRowIndex( data ) >= 0 )
					return data;
			}

			return null;
		}

		private TreeGridCurrentCellManager Manager => _tree.SelectionController.CurrentCellManager;

		protected override bool IsEditingNameCell =>
			Manager.CurrentCell?.IsEditing == true && Manager.CurrentCell.TreeGridColumn?.MappingName == ColumnName;

		protected override object? CurrentRecord => _tree.GetNodeAtRowIndex( Manager.CurrentRowColumnIndex.RowIndex )?.Item;
		protected override object? SelectedRecord => _tree.SelectedItem;

		protected override void EndEdit( bool commit ) => Manager.EndEdit( commit );
		protected override bool BeginEditNow() => Manager.BeginEdit();

		protected override bool ShowNameCell( object item )
		{
			var column = _tree.Columns.FirstOrDefault( c => c.MappingName == ColumnName );
			if ( column == null || _tree.View == null )
				return false;

			// A new sub item: its parent opens, so the new row is in view
			ExpandParentOf( item );

			var rowIndex = _tree.ResolveToRowIndex( item );
			if ( rowIndex < 0 )
				return false;

			var cell = new RowColumnIndex( rowIndex, _tree.ResolveToScrollColumnIndex( _tree.Columns.IndexOf( column ) ) );
			_tree.ScrollInView( cell );
			_tree.SelectedItem = item;
			_tree.MoveCurrentCell( cell );
			_tree.Focus();
			return true;
		}

		private void ExpandParentOf( object item )
		{
			foreach ( var node in AllNodes( _tree.View.Nodes ) )
			{
				if ( ContainsItem( node, item ) )
				{
					if ( !node.IsExpanded )
						_tree.ExpandNode( node );
					return;
				}
			}
		}

		/// <summary>The item is one of the node's children in the data, also when the node was never opened.</summary>
		private static bool ContainsItem( TreeNode node, object item ) =>
			node.Item is { } data && data.GetType().GetProperty( "Children" )?.GetValue( data ) is System.Collections.IEnumerable children
			&& children.Cast<object>().Any( child => ReferenceEquals( child, item ) );

		private static IEnumerable<TreeNode> AllNodes( IEnumerable<TreeNode> nodes )
		{
			foreach ( var node in nodes )
			{
				yield return node;
				foreach ( var child in AllNodes( node.ChildNodes ) )
					yield return child;
			}
		}

		protected override void ScrollTo( object item )
		{
			if ( _tree.ResolveToRowIndex( item ) is var row and >= 0 )
				_tree.ScrollInView( new RowColumnIndex( row, 0 ) );
		}
	}
}
