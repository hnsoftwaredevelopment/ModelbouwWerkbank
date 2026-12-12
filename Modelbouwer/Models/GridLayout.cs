using System.Text.Json;

namespace Modelbouwer.Models;

// KAN-307: the columns of a list as the user arranged them, and the named views of a list. Stored as JSON in the
// settings table (one row per list), so every computer on the same database shows the same layout.

/// <summary>
/// One column of a list: its mapping name, whether it is shown and the width the user gave it by dragging its edge.
/// No width: the list sizes the column itself.
/// </summary>
public sealed record GridColumnState( string Name, bool Visible, double? Width = null );

/// <summary>A sorted column.</summary>
public sealed record GridSortState( string Name, bool Descending );

/// <summary>Order and visibility of the columns, with the sorting and grouping of the list.</summary>
public sealed class GridLayout
{
	public List<GridColumnState> Columns { get; init; } = [];
	public List<GridSortState> Sort { get; init; } = [];
	public List<string> Groups { get; init; } = [];

	public GridLayout Copy() => new() { Columns = [ .. Columns ], Sort = [ .. Sort ], Groups = [ .. Groups ] };

	/// <summary>Same columns in the same order and visibility, same sorting and grouping.</summary>
	public bool SameAs( GridLayout? other ) =>
		other != null && Columns.SequenceEqual( other.Columns ) && Sort.SequenceEqual( other.Sort )
		&& Groups.SequenceEqual( other.Groups, StringComparer.Ordinal );
}

/// <summary>A layout saved under a name the user chose ("Minimale lijst", "Mooi voor mijn schoonmoeder").</summary>
public sealed class GridNamedView
{
	public string Name { get; init; } = "";
	public GridLayout Layout { get; init; } = new();
}

/// <summary>What is stored for one list: the layout on screen, the views and the view that was chosen last.</summary>
public sealed class GridLayoutSettings
{
	private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };

	/// <summary>The layout on screen; null means the standard layout of the list.</summary>
	public GridLayout? Current { get; set; }

	/// <summary>The view the user chose last; null when the list shows no view (or the view was deleted).</summary>
	public string? ActiveView { get; set; }

	public List<GridNamedView> Views { get; init; } = [];

	public GridNamedView? FindView( string? name ) =>
		string.IsNullOrWhiteSpace( name ) ? null
		: Views.FirstOrDefault( v => string.Equals( v.Name, name.Trim(), StringComparison.CurrentCultureIgnoreCase ) );

	public GridLayoutSettings Copy() => new()
	{
		Current = Current?.Copy(),
		ActiveView = ActiveView,
		Views = Views.Select( v => new GridNamedView { Name = v.Name, Layout = v.Layout.Copy() } ).ToList()
	};

	private static GridLayout? Clean( GridLayout? layout ) => layout == null ? null : new GridLayout
	{
		Columns = ( layout.Columns ?? [ ] ).Where( c => c != null && !string.IsNullOrWhiteSpace( c.Name ) ).ToList(),
		Sort = ( layout.Sort ?? [ ] ).Where( s => s != null && !string.IsNullOrWhiteSpace( s.Name ) ).ToList(),
		Groups = ( layout.Groups ?? [ ] ).Where( g => !string.IsNullOrWhiteSpace( g ) ).ToList()
	};

	public string ToJson() => JsonSerializer.Serialize( this, JsonOptions );

	/// <summary>Reads stored settings; anything unreadable gives empty settings (the standard layout).</summary>
	public static GridLayoutSettings FromJson( string? json )
	{
		if ( string.IsNullOrWhiteSpace( json ) )
			return new();

		try
		{
			var stored = JsonSerializer.Deserialize<GridLayoutSettings>( json, JsonOptions ) ?? new();

			// Older or hand-edited rows: no null lists or entries anywhere (PR #85 review)
			return new GridLayoutSettings
			{
				Current = Clean( stored.Current ),
				ActiveView = stored.ActiveView,
				Views = ( stored.Views ?? [ ] )
					.Where( v => v != null && !string.IsNullOrWhiteSpace( v.Name ) && v.Layout != null )
					.Select( v => new GridNamedView { Name = v.Name, Layout = Clean( v.Layout )! } )
					.ToList()
			};
		}
		catch ( JsonException )
		{
			return new();
		}
	}
}
