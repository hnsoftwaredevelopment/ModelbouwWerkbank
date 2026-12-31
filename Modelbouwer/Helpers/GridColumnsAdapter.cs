using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;

using ListSortDirection = System.ComponentModel.ListSortDirection;

namespace Modelbouwer.Helpers;

/// <summary>A column the user can show, hide and move (KAN-307); <paramref name="Sortable"/>: the list may sort on it (KAN-383).</summary>
public sealed record GridColumnInfo( string Name, string Header, bool Sortable = true );

/// <summary>
/// KAN-307: reads and sets the layout of an SfDataGrid or SfTreeGrid. Only columns with a header take part; hidden
/// technical columns (an id without a header, or with width 0) keep their place.
/// </summary>
public interface IGridColumnsAdapter
{
	IReadOnlyList<GridColumnInfo> Columns { get; }
	GridLayout Read();
	void Apply( GridLayout layout );
	bool SupportsGrouping { get; }
}

internal static class GridColumnsOrder
{
	/// <summary>
	/// Puts the chooseable columns in the order of <paramref name="names"/>, on the places they hold together;
	/// the other columns stay where they are.
	/// </summary>
	public static void Reorder<TColumn>( IList<TColumn> all, Func<TColumn, bool> chooseable, Func<TColumn, string> name,
		IReadOnlyList<string> names, Action<int, int> move )
	{
		var slots = Enumerable.Range( 0, all.Count ).Where( i => chooseable( all [ i ] ) ).ToList();
		var wanted = names
			.Select( n => all.FirstOrDefault( c => chooseable( c ) && name( c ) == n ) )
			.Where( c => c != null )
			.Select( c => c! )
			.Concat( slots.Select( i => all [ i ] ).Where( c => !names.Contains( name( c ) ) ) )
			.ToList();

		// The complete order: the other columns on their own index, the chooseable ones in the wanted order
		var target = all.ToList();
		for ( int k = 0; k < slots.Count; k++ )
			target [ slots [ k ] ] = wanted [ k ];

		// Index by index: everything before i is final, so moving a column to i only shifts columns after it
		for ( int i = 0; i < target.Count; i++ )
		{
			var from = all.IndexOf( target [ i ] );
			if ( from != i )
				move( from, i );
		}
	}
}

public sealed class DataGridColumnsAdapter : IGridColumnsAdapter
{
	private readonly SfDataGrid grid;
	private readonly ColumnWidths<GridColumn> _widths;

	public DataGridColumnsAdapter( SfDataGrid grid )
	{
		this.grid = grid;
		_widths = new( grid.Columns.Where( IsChooseable ), GridColumn.WidthProperty, c => c.MappingName, c => c.ActualWidth );
	}

	/// <summary>The user starts dragging a column edge.</summary>
	public void BeginResize() => _widths.Begin( grid.Columns.Where( IsChooseable ) );

	/// <summary>The drag ended; true when a column got another width.</summary>
	public bool EndResize() => _widths.End( grid.Columns.Where( IsChooseable ) );

	internal static bool IsChooseable( GridColumn c ) =>
		!string.IsNullOrWhiteSpace( c.MappingName ) && !string.IsNullOrWhiteSpace( c.HeaderText )
		&& !( c.IsHidden && c.Width == 0 );

	public bool SupportsGrouping => grid.AllowGrouping;

	public IReadOnlyList<GridColumnInfo> Columns =>
		grid.Columns.Where( IsChooseable ).Select( c => new GridColumnInfo( c.MappingName, c.HeaderText, c.AllowSorting ) ).ToList();

	// A grouped column is temporarily hidden by Syncfusion. Persisting that as a
	// user choice would remove the group when the column chooser is accepted.
	private bool IsVisibleInLayout( GridColumn column ) =>
		!column.IsHidden || ( grid.AllowGrouping && !grid.ShowColumnWhenGrouped && grid.GroupColumnDescriptions.Any( g => g.ColumnName == column.MappingName ) );

	public GridLayout Read() => new()
	{
		Columns = grid.Columns.Where( IsChooseable ).Select( c => new GridColumnState( c.MappingName, IsVisibleInLayout( c ), _widths.Get( c ) ) ).ToList(),
		Sort = grid.SortColumnDescriptions
			.Select( s => new GridSortState( s.ColumnName, s.SortDirection == ListSortDirection.Descending ) ).ToList(),
		Groups = grid.GroupColumnDescriptions.Select( g => g.ColumnName ).ToList()
	};

	public void Apply( GridLayout layout )
	{
		GridColumnsOrder.Reorder( grid.Columns, IsChooseable, c => c.MappingName, layout.Columns.Select( c => c.Name ).ToList(),
			( from, to ) => { var column = grid.Columns [ from ]; grid.Columns.RemoveAt( from ); grid.Columns.Insert( to, column ); } );
		ApplyColumns( layout );
		grid.GridColumnSizer?.Refresh();
	}

	private void ApplyColumns( GridLayout layout )
	{

		if ( grid.AllowGrouping )
			grid.GroupColumnDescriptions.Clear();

		foreach ( var column in grid.Columns.Where( IsChooseable ) )
		{
			var state = layout.Columns.FirstOrDefault( c => c.Name == column.MappingName );
			var fixedGroup = !grid.AllowGrouping && !grid.ShowColumnWhenGrouped
				&& grid.GroupColumnDescriptions.Any( g => g.ColumnName == column.MappingName );
			if ( fixedGroup )
				column.IsHidden = true;
			else if ( state != null && column.IsHidden == state.Visible )
				column.IsHidden = !state.Visible;
			_widths.Apply( column, state?.Width );
		}

		grid.SortColumnDescriptions.Clear();
		foreach ( var sort in layout.Sort )
			grid.SortColumnDescriptions.Add( new SortColumnDescription
			{
				ColumnName = sort.Name,
				SortDirection = sort.Descending ? ListSortDirection.Descending : ListSortDirection.Ascending
			} );

		if ( !grid.AllowGrouping )
			return;

		foreach ( var group in layout.Groups )
			grid.GroupColumnDescriptions.Add( new GroupColumnDescription { ColumnName = group } );
	}
}

public sealed class TreeGridColumnsAdapter : IGridColumnsAdapter
{
	private readonly SfTreeGrid grid;
	private readonly ColumnWidths<TreeGridColumn> _widths;

	public TreeGridColumnsAdapter( SfTreeGrid grid )
	{
		this.grid = grid;
		_widths = new( grid.Columns.Where( IsChooseable ), TreeGridColumn.WidthProperty, c => c.MappingName, c => c.ActualWidth );
	}

	public void BeginResize() => _widths.Begin( grid.Columns.Where( IsChooseable ) );

	public bool EndResize() => _widths.End( grid.Columns.Where( IsChooseable ) );

	internal static bool IsChooseable( TreeGridColumn c ) =>
		!string.IsNullOrWhiteSpace( c.MappingName ) && !string.IsNullOrWhiteSpace( c.HeaderText )
		&& !( c.IsHidden && c.Width == 0 );

	public bool SupportsGrouping => false;

	public IReadOnlyList<GridColumnInfo> Columns =>
		grid.Columns.Where( IsChooseable ).Select( c => new GridColumnInfo( c.MappingName, c.HeaderText, c.AllowSorting ) ).ToList();

	public GridLayout Read() => new()
	{
		Columns = grid.Columns.Where( IsChooseable ).Select( c => new GridColumnState( c.MappingName, !c.IsHidden, _widths.Get( c ) ) ).ToList(),
		Sort = grid.SortColumnDescriptions
			.Select( s => new GridSortState( s.ColumnName, s.SortDirection == ListSortDirection.Descending ) ).ToList()
	};

	public void Apply( GridLayout layout )
	{
		GridColumnsOrder.Reorder( grid.Columns, IsChooseable, c => c.MappingName, layout.Columns.Select( c => c.Name ).ToList(),
			( from, to ) => { var column = grid.Columns [ from ]; grid.Columns.RemoveAt( from ); grid.Columns.Insert( to, column ); } );
		ApplyColumns( layout );
		grid.TreeGridColumnSizer?.Refresh();
	}

	private void ApplyColumns( GridLayout layout )
	{

		foreach ( var column in grid.Columns.Where( IsChooseable ) )
		{
			var state = layout.Columns.FirstOrDefault( c => c.Name == column.MappingName );
			if ( state != null && column.IsHidden == state.Visible )
				column.IsHidden = !state.Visible;
			_widths.Apply( column, state?.Width );
		}

		grid.SortColumnDescriptions.Clear();
		foreach ( var sort in layout.Sort )
			grid.SortColumnDescriptions.Add( new SortColumnDescription
			{
				ColumnName = sort.Name,
				SortDirection = sort.Descending ? ListSortDirection.Descending : ListSortDirection.Ascending
			} );
	}
}

/// <summary>
/// KAN-307: the widths the user gave columns by dragging their edge. Only those are kept; the other columns stay sized
/// by the list. Back to the standard layout restores the width from the XAML.
/// </summary>
internal sealed class ColumnWidths<TColumn> where TColumn : DependencyObject
{
	private readonly DependencyProperty _widthProperty;
	private readonly Func<TColumn, string> _name;
	private readonly Func<TColumn, double> _actualWidth;
	private readonly Dictionary<string, object> _xamlWidth = new( StringComparer.Ordinal );
	private readonly Dictionary<string, double> _userWidth = new( StringComparer.Ordinal );
	private Dictionary<string, double> _start = new( StringComparer.Ordinal );

	public ColumnWidths( IEnumerable<TColumn> columns, DependencyProperty widthProperty, Func<TColumn, string> name, Func<TColumn, double> actualWidth )
	{
		_widthProperty = widthProperty;
		_name = name;
		_actualWidth = actualWidth;
		foreach ( var column in columns )
			_xamlWidth.TryAdd( name( column ), column.ReadLocalValue( widthProperty ) );
	}

	public double? Get( TColumn column ) => _userWidth.TryGetValue( _name( column ), out var width ) ? width : null;

	public void Begin( IEnumerable<TColumn> columns )
	{
		_start = new( StringComparer.Ordinal );
		foreach ( var column in columns )
			_start.TryAdd( _name( column ), _actualWidth( column ) );
	}

	public bool End( IEnumerable<TColumn> columns )
	{
		var changed = false;
		foreach ( var column in columns )
		{
			var width = _actualWidth( column );
			if ( width > 0 && _start.TryGetValue( _name( column ), out var before ) && Math.Abs( width - before ) > 0.5 )
			{
				_userWidth [ _name( column ) ] = Math.Round( width );
				changed = true;
			}
		}

		return changed;
	}

	public void Apply( TColumn column, double? width )
	{
		var name = _name( column );
		if ( width is > 0 )
		{
			column.SetValue( _widthProperty, width.Value );
			_userWidth [ name ] = width.Value;
		}
		else if ( _userWidth.Remove( name ) )
		{
			if ( _xamlWidth.TryGetValue( name, out var xaml ) && xaml != DependencyProperty.UnsetValue )
				column.SetValue( _widthProperty, xaml );
			else
				column.ClearValue( _widthProperty );
		}
	}
}