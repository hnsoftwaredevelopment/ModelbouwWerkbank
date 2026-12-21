namespace Modelbouwer.Helpers;

/// <summary>Where the layouts of the lists are kept (KAN-307).</summary>
public interface IGridLayoutStore
{
	Task<string?> LoadAsync( string key );
	Task SaveAsync( string key, string json );
}

/// <summary>The layouts in the settings table, one row per list: GridLayout.&lt;list&gt;.</summary>
public sealed class SettingsGridLayoutStore( ISettingsService settings ) : IGridLayoutStore
{
	public const string KeyPrefix = "GridLayout.";

	/// <summary>The store the lists use; set at start-up. Without it (designer, tests) layouts are not kept.</summary>
	public static IGridLayoutStore? Current { get; set; }

	public Task<string?> LoadAsync( string key ) => settings.GetSettingsAsync( KeyPrefix + key );

	public Task SaveAsync( string key, string json ) => settings.SaveSettingAsync( KeyPrefix + key, json );
}

/// <summary>
/// KAN-307: the layout of one list. Remembers the standard layout from the XAML, applies the stored layout, keeps
/// track of what the user changes (dragging, sorting, grouping, the column window) and of the named views.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage( "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The SemaphoreSlim uses no wait handle, so it holds nothing that needs releasing; IDisposable would have to pass through every grid (KAN-438)." )]
public sealed class GridLayoutController
{
	private readonly IGridColumnsAdapter _adapter;
	private readonly IGridLayoutStore? _store;
	private readonly SemaphoreSlim _saveLock = new( 1, 1 );
	private bool _applying;

	// Saving before the stored settings were read would replace the views with an empty list (PR #85 review)
	private bool _loaded;

	public GridLayoutController( string key, IGridColumnsAdapter adapter, IGridLayoutStore? store, bool allowViews )
	{
		Key = key;
		_adapter = adapter;
		_store = store;
		AllowViews = allowViews;
		Defaults = GridLayoutMerger.WithDefaultSort( adapter.Read(), IsSortable );
	}

	public string Key { get; }
	public bool AllowViews { get; }

	/// <summary>
	/// The layout of the list as the XAML defines it; without sorting in the XAML it is sorted ascending on the first
	/// visible column (KAN-383).
	/// </summary>
	public GridLayout Defaults { get; }

	public GridLayoutSettings Settings { get; private set; } = new();

	public IReadOnlyList<GridColumnInfo> Columns => _adapter.Columns;

	/// <summary>The layout on screen.</summary>
	public GridLayout CurrentLayout => _adapter.Read();

	public bool SupportsGrouping => _adapter.SupportsGrouping;

	/// <summary>The views, the chosen view or the layout changed.</summary>
	public event EventHandler? Changed;

	/// <summary>Shown when a layout could not be stored; replaceable in tests.</summary>
	public static Action<Exception> ReportSaveError { get; set; } =
		ex => AppMessageBox.Show( $"{Lang.GridLayoutSaveFailed}: {ex.Message}", Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Warning );

	/// <summary>The chosen view differs from what is on screen.</summary>
	public bool IsViewModified =>
		Settings.FindView( Settings.ActiveView ) is { } view && !Fit( view.Layout ).SameAs( CurrentLayout );

	/// <summary>The list differs from what the picker would show: the chosen view, or the standard layout.</summary>
	public bool IsModified => Settings.FindView( Settings.ActiveView ) != null ? IsViewModified : Settings.Current != null;

	public async Task LoadAsync()
	{
		if ( _store == null )
		{
			// Nothing stored to read: the standard layout, with its default sorting
			Apply( Defaults );
			return;
		}

		Settings = GridLayoutSettings.FromJson( await _store.LoadAsync( Key ) );
		_loaded = true;
		if ( !AllowViews )
		{
			Settings.Views.Clear();
			Settings.ActiveView = null;
		}
		else if ( Settings.FindView( Settings.ActiveView ) is { } view )
			Settings.ActiveView = view.Name;
		else
			Settings.ActiveView = null;

		Apply( Fit( Settings.Current ) );
		Changed?.Invoke( this, EventArgs.Empty );
	}

	/// <summary>The user dragged, sorted or grouped in the list itself.</summary>
	public void OnGridChanged()
	{
		if ( _applying )
			return;

		Settings.Current = CurrentOrNull( CurrentLayout );
		Changed?.Invoke( this, EventArgs.Empty );
		_ = SaveAsync();
	}

	/// <summary>The outcome of the column window: the views as edited there and the layout to show.</summary>
	public Task UpdateAsync( GridLayoutSettings settings, GridLayout layout )
	{
		Settings = settings;
		if ( Settings.FindView( Settings.ActiveView ) is { } view )
			Settings.ActiveView = view.Name;
		else
			Settings.ActiveView = null;

		var merged = Fit( layout );
		Apply( merged );
		Settings.Current = CurrentOrNull( merged );
		Changed?.Invoke( this, EventArgs.Empty );
		return SaveAsync();
	}

	/// <summary>Keeps the views of the column window at once; the layout on screen does not change.</summary>
	public Task StoreViewsAsync( IReadOnlyList<GridNamedView> views )
	{
		Settings.Views.Clear();
		Settings.Views.AddRange( views );
		if ( Settings.FindView( Settings.ActiveView ) == null )
			Settings.ActiveView = null;
		Changed?.Invoke( this, EventArgs.Empty );
		return SaveAsync();
	}

	/// <summary>Back to the standard layout; the views stay.</summary>
	public Task ResetAsync()
	{
		Apply( Defaults );
		Settings.Current = null;
		Settings.ActiveView = null;
		Changed?.Invoke( this, EventArgs.Empty );
		return SaveAsync();
	}

	/// <summary>Shows a named view; null shows the standard layout.</summary>
	public Task SelectViewAsync( string? name )
	{
		if ( Settings.FindView( name ) is not { } view )
			return ResetAsync();

		var merged = Fit( view.Layout );
		Apply( merged );
		Settings.Current = CurrentOrNull( merged );
		Settings.ActiveView = view.Name;
		Changed?.Invoke( this, EventArgs.Empty );
		return SaveAsync();
	}

	/// <summary>Stores what is on screen in the chosen view.</summary>
	public Task SaveActiveViewAsync()
	{
		if ( Settings.FindView( Settings.ActiveView ) is not { } view )
			return Task.CompletedTask;

		Settings.Views [ Settings.Views.IndexOf( view ) ] = new GridNamedView { Name = view.Name, Layout = CurrentLayout };
		Changed?.Invoke( this, EventArgs.Empty );
		return SaveAsync();
	}

	private bool IsSortable( string name ) => _adapter.Columns.Any( c => c.Name == name && c.Sortable );

	/// <summary>A stored layout on the columns the list has now; without sorting it is sorted on its first column (KAN-383).</summary>
	private GridLayout Fit( GridLayout? stored ) => GridLayoutMerger.WithDefaultSort( GridLayoutMerger.Merge( Defaults, stored ), IsSortable );

	private GridLayout? CurrentOrNull( GridLayout layout ) => layout.SameAs( Defaults ) ? null : layout;

	private void Apply( GridLayout layout )
	{
		_applying = true;
		try
		{
			_adapter.Apply( layout );
		}
		finally
		{
			_applying = false;
		}
	}

	private async Task SaveAsync()
	{
		if ( _store == null || !_loaded )
			return;

		await _saveLock.WaitAsync();
		try
		{
			// Read inside the lock: the last save always writes the latest layout
			await _store.SaveAsync( Key, Settings.ToJson() );
		}
		catch ( Exception ex )
		{
			ReportSaveError( ex );
		}
		finally
		{
			_saveLock.Release();
		}
	}
}
