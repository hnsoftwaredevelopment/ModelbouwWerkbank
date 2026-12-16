using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.Grid.Helpers;
using Syncfusion.UI.Xaml.ScrollAxis;

namespace Modelbouwer.Helpers;

/// <summary>
/// KAN-384: adds and renames items in the list itself. Set <c>helpers:InlineEdit.Column="BrandName"</c> on an
/// SfDataGrid whose data context is an <see cref="IInlineEditSource"/>; the column needs an EditTemplate with a TextBox.
/// Only that column can be edited: F2, a double click, the Rename button or a new item open it. Enter keeps the name,
/// Escape cancels; the view model decides what happens (save, select an existing item, or keep the cell open).
/// </summary>
public static class InlineEdit
{
	public static readonly DependencyProperty ColumnProperty = DependencyProperty.RegisterAttached(
		"Column", typeof( string ), typeof( InlineEdit ), new PropertyMetadata( null, OnColumnChanged ) );

	public static string? GetColumn( DependencyObject d ) => (string?)d.GetValue( ColumnProperty );
	public static void SetColumn( DependencyObject d, string? value ) => d.SetValue( ColumnProperty, value );

	private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
		"State", typeof( DataGridState ), typeof( InlineEdit ), new PropertyMetadata( null ) );

	private static void OnColumnChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is not SfDataGrid grid || e.OldValue != null || e.NewValue is not string )
			return;

		var state = new DataGridState( grid );
		grid.SetValue( StateProperty, state );
	}

	/// <summary>The inline editing of one grid.</summary>
	private sealed class DataGridState
	{
		private readonly SfDataGrid _grid;
		private IInlineEditSource? _source;
		private bool _cancelling;
		private bool _committing;

		public DataGridState( SfDataGrid grid )
		{
			_grid = grid;
			grid.AllowEditing = true;
			grid.EditTrigger = EditTrigger.OnDoubleTap;
			grid.CurrentCellBeginEdit += OnBeginEdit;
			grid.CurrentCellEndEdit += OnEndEdit;
			grid.DataContextChanged += ( _, _ ) => Attach();
			grid.Loaded += ( _, _ ) => HookKeys();
			grid.Unloaded += ( _, _ ) => UnhookKeys();
			Attach();
		}

		// The grid handles Enter and Escape itself before its own PreviewKeyDown handlers run (Herbert's test: the log
		// showed no key at all, and Escape ended the edit as a save). The key passes the parent of the grid first.
		private UIElement? _keyHost;

		private void HookKeys()
		{
			UnhookKeys();
			_keyHost = VisualTreeHelper.GetParent( _grid ) as UIElement;
			if ( _keyHost != null )
				_keyHost.PreviewKeyDown += OnPreviewKeyDown;
		}

		private void UnhookKeys()
		{
			if ( _keyHost != null )
				_keyHost.PreviewKeyDown -= OnPreviewKeyDown;
			_keyHost = null;
		}

		private string? ColumnName => GetColumn( _grid );

		private void Attach()
		{
			if ( _source != null )
				_source.InlineEditRequested -= OnEditRequested;

			_source = _grid.DataContext as IInlineEditSource;
			if ( _source != null )
				_source.InlineEditRequested += OnEditRequested;
		}

		/// <summary>The view model asks to edit an item: a new one, or Rename.</summary>
		private void OnEditRequested( object? sender, object item ) =>
			// After the grid has added the new row to its view
			_grid.Dispatcher.BeginInvoke( () => OpenEditor( item ), DispatcherPriority.Background );

		private void OpenEditor( object item )
		{
			var column = _grid.Columns.FirstOrDefault( c => c.MappingName == ColumnName );
			if ( column == null || _grid.View == null )
			{
				Log( "open: no column or view" );
				return;
			}

			var rowIndex = _grid.ResolveToRowIndex( item );
			Log( $"open: row {rowIndex}, focus on {Describe( Keyboard.FocusedElement )}" );
			if ( rowIndex < 0 )
				return;

			var cell = new RowColumnIndex( rowIndex, _grid.ResolveToScrollColumnIndex( _grid.Columns.IndexOf( column ) ) );
			_grid.ScrollInView( cell );
			_grid.SelectedItem = item;
			_grid.MoveCurrentCell( cell );
			_grid.Focus();

			// After the scroll the row is drawn; only then can the cell open its editor
			_grid.Dispatcher.BeginInvoke( () =>
			{
				var manager = _grid.SelectionController.CurrentCellManager;
				if ( manager.CurrentCell?.IsEditing == true )
					return;

				var focused = _grid.Focus();
				var begun = manager.BeginEdit();
				Log( $"open: grid focus {focused}, begin edit {begun}, editing {manager.CurrentCell?.IsEditing}, focus on {Describe( Keyboard.FocusedElement )}" );
			}, DispatcherPriority.Loaded );
		}

		private static string Describe( object? element ) => element switch
		{
			null => "nothing",
			TextBox box => $"TextBox '{box.Text}'",
			FrameworkElement fe => $"{fe.GetType().Name} {fe.Name}",
			_ => element.GetType().Name
		};

		/// <summary>Test versions only: what the inline editing did, for KAN-384 (Herbert's tests).</summary>
		[Conditional( "DEBUG" )]
		private static void Log( string text )
		{
			try
			{
				var path = Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData ), "Modelbouwer", "inline-edit.log" );
				Directory.CreateDirectory( Path.GetDirectoryName( path )! );
				File.AppendAllText( path, $"{DateTime.Now:HH:mm:ss.fff} {text}{Environment.NewLine}" );
			}
			catch ( IOException )
			{
			}
		}

		/// <summary>Only the name column can be edited; the view model remembers the name to restore on Escape.</summary>
		private void OnBeginEdit( object? sender, CurrentCellBeginEditEventArgs e )
		{
			if ( e.Column?.MappingName != ColumnName || _source == null || _committing )
			{
				Log( $"begin edit refused: column {e.Column?.MappingName}, committing {_committing}" );
				e.Cancel = true;
				return;
			}

			Log( $"begin edit: row {e.RowColumnIndex.RowIndex}" );

			var record = _grid.GetRecordAtRowIndex( e.RowColumnIndex.RowIndex );
			if ( record != null )
				_source.BeginInlineEdit( record );

			// The editor in focus with the whole name selected, so typing replaces it. The first time the grid still
			// builds the editor, and the focus can land too early (Herbert's test): a second try puts it there.
			_editorFocused = false;
			_grid.Dispatcher.BeginInvoke( () => FocusEditor( record ), DispatcherPriority.Input );
			_grid.Dispatcher.BeginInvoke( () => FocusEditor( record ), DispatcherPriority.ContextIdle );
		}

		/// <summary>Set once the editor of the current edit has the focus; then the user may already be typing.</summary>
		private bool _editorFocused;

		private void FocusEditor( object? record )
		{
			if ( _editorFocused || _grid.SelectionController.CurrentCellManager.CurrentCell?.IsEditing != true )
			{
				Log( $"focus editor skipped: already {_editorFocused}, editing {_grid.SelectionController.CurrentCellManager.CurrentCell?.IsEditing}" );
				return;
			}

			var editor = Keyboard.FocusedElement is TextBox focused && IsInGrid( focused )
				? focused
				: record == null ? null : FindEditor( _grid, record );
			var gotFocus = editor != null && ( editor.IsKeyboardFocused || editor.Focus() );
			Log( $"focus editor: found {editor != null}, focused {gotFocus}, focus on {Describe( Keyboard.FocusedElement )}" );
			if ( editor == null || !gotFocus )
				return;

			editor.SelectAll();
			_editorFocused = true;
		}

		private bool IsInGrid( DependencyObject element )
		{
			for ( var current = element; current != null; current = VisualTreeHelper.GetParent( current ) )
			{
				if ( ReferenceEquals( current, _grid ) )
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
			if ( e.Key is not (Key.Escape or Key.Enter) || e.OriginalSource is not DependencyObject origin || !IsInGrid( origin ) )
				return;

			var manager = _grid.SelectionController.CurrentCellManager;
			var editor = Keyboard.FocusedElement as TextBox;
			var inEditor = editor != null && IsInGrid( editor );
			var editing = manager.CurrentCell?.IsEditing == true && manager.CurrentCell.GridColumn?.MappingName == ColumnName;
			Log( $"key {e.Key}: editing {editing}, focus in editor {inEditor}, text '{editor?.Text}'" );
			if ( !editing && !inEditor )
				return;

			e.Handled = true;
			var record = ( inEditor ? editor!.DataContext : null ) ?? _grid.GetRecordAtRowIndex( manager.CurrentRowColumnIndex.RowIndex );

			if ( e.Key == Key.Escape )
			{
				// Cancelling until the grid has finished this edit: an end-edit the grid raises now or a moment later is
				// never taken as Enter (Herbert's test: Escape after a refused name tried to save that name again).
				_cancelling = true;
				manager.EndEdit( false );
				if ( record != null && _source != null )
					_source.CancelInlineEdit( record );

				_grid.Dispatcher.BeginInvoke( () => _cancelling = false, DispatcherPriority.ContextIdle );
			}
			else
			{
				// Keep the name; do not move to the next row
				manager.EndEdit();
			}
		}

		/// <summary>The edit ended by Enter or by leaving the cell: the view model keeps or refuses the name.</summary>
		private void OnEndEdit( object? sender, CurrentCellEndEditEventArgs e )
		{
			Log( $"end edit: cancelling {_cancelling}, row {e.RowColumnIndex.RowIndex}" );
			if ( _cancelling || _source == null )
				return;

			var record = _grid.GetRecordAtRowIndex( e.RowColumnIndex.RowIndex );
			if ( record == null )
				return;

			var source = _source;
			// Outside the grid's own event: the save reloads the list, and a new row may be removed
			_grid.Dispatcher.BeginInvoke( async () =>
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

				Log( $"commit: done {done}" );
				if ( !done )
					OpenEditor( record );
				else if ( _grid.SelectedItem is { } selected && _grid.ResolveToRowIndex( selected ) is var row and >= 0 )
					_grid.ScrollInView( new RowColumnIndex( row, 0 ) );
			}, DispatcherPriority.Background );
		}
	}
}
