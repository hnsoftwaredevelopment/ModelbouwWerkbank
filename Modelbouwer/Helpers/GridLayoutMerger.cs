namespace Modelbouwer.Helpers;

/// <summary>
/// KAN-307: fits a stored layout onto the columns a list has now. A column that no longer exists is dropped, a column
/// that was added to the list later appears where it stands in the standard layout, and a list always keeps at least
/// one visible column.
/// </summary>
public static class GridLayoutMerger
{
	/// <summary>
	/// KAN-383: a list without sorting is sorted ascending on its first visible column that can be sorted. A layout
	/// with its own sorting (from the XAML, or chosen by the user) keeps it.
	/// </summary>
	public static GridLayout WithDefaultSort( GridLayout layout, Func<string, bool> sortable )
	{
		if ( layout.Sort.Count > 0 )
			return layout;

		var first = layout.Columns.FirstOrDefault( c => c.Visible && sortable( c.Name ) );
		if ( first == null )
			return layout;

		var sorted = layout.Copy();
		sorted.Sort.Add( new GridSortState( first.Name, false ) );
		return sorted;
	}

	public static GridLayout Merge( GridLayout defaults, GridLayout? stored )
	{
		if ( stored == null || stored.Columns.Count == 0 )
			return defaults.Copy();

		var known = defaults.Columns.Select( c => c.Name ).ToHashSet( StringComparer.Ordinal );
		var columns = new List<GridColumnState>();
		foreach ( var column in stored.Columns )
		{
			if ( column != null && known.Contains( column.Name ) && columns.All( c => c.Name != column.Name ) )
				columns.Add( column );
		}

		// New columns: right after the column that precedes them in the standard layout
		for ( int i = 0; i < defaults.Columns.Count; i++ )
		{
			var column = defaults.Columns [ i ];
			if ( columns.Any( c => c.Name == column.Name ) )
				continue;

			var after = i == 0 ? -1 : columns.FindIndex( c => c.Name == defaults.Columns [ i - 1 ].Name );
			columns.Insert( after + 1, column );
		}

		if ( !columns.Any( c => c.Visible ) )
			return defaults.Copy();

		return new GridLayout
		{
			Columns = columns,
			Sort = stored.Sort.Where( s => s != null && known.Contains( s.Name ) ).ToList(),
			Groups = stored.Groups.Where( g => g != null && known.Contains( g ) ).Distinct( StringComparer.Ordinal ).ToList()
		};
	}
}
