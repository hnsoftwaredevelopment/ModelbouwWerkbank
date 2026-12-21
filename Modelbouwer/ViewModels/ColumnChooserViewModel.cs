using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

/// <summary>A column in the column window: shown or not.</summary>
public partial class ColumnChoice( string name, string header, bool visible, double? width = null ) : ObservableObject
{
	public string Name { get; } = name;
	public string Header { get; } = header;

	/// <summary>The width the user gave the column in the list; kept as it is.</summary>
	public double? Width { get; } = width;
	[ObservableProperty] private bool _visible = visible;
}

/// <summary>
/// KAN-307: the window to show, hide and move the columns of a list, back to the standard layout, and (Products,
/// Stock) the named views. Works on a copy: nothing changes until Apply.
/// </summary>
public partial class ColumnChooserViewModel : ObservableObject
{
	private readonly IReadOnlyList<GridColumnInfo> _columns;
	private readonly GridLayout _defaults;
	private List<GridSortState> _sort;
	private List<string> _groups;
	private bool _loadingView;

	public ColumnChooserViewModel( GridLayoutController controller )
		: this( controller.Columns, controller.Defaults, controller.CurrentLayout, controller.Settings, controller.AllowViews )
	{
		StoreViews = controller.StoreViewsAsync;
	}

	public ColumnChooserViewModel( IReadOnlyList<GridColumnInfo> columns, GridLayout defaults, GridLayout current,
		GridLayoutSettings settings, bool allowViews )
	{
		_columns = columns;
		_defaults = defaults;
		AllowViews = allowViews;
		WorkingSettings = settings.Copy();
		_sort = [ .. current.Sort ];
		_groups = [ .. current.Groups ];
		LoadColumns( current );

		ViewNames = new ObservableCollection<string>( WorkingSettings.Views.Select( v => v.Name ) );
		_loadingView = true;
		SelectedView = WorkingSettings.FindView( WorkingSettings.ActiveView )?.Name;
		NewViewName = SelectedView ?? "";
		_loadingView = false;
	}

	public bool AllowViews { get; }

	/// <summary>The views as edited in the window; taken over on Apply.</summary>
	public GridLayoutSettings WorkingSettings { get; }

	public ObservableCollection<ColumnChoice> Items { get; } = [];
	public ObservableCollection<string> ViewNames { get; }

	/// <summary>
	/// Keeps the views at once when one is saved or deleted, so Cancel does not lose them (PR #85 review). Null: the
	/// views are only taken over on Apply.
	/// </summary>
	public Func<IReadOnlyList<GridNamedView>, Task>? StoreViews { get; set; }

	private void KeepViews()
	{
		if ( StoreViews != null )
			_ = StoreViews( WorkingSettings.Views.Select( v => new GridNamedView { Name = v.Name, Layout = v.Layout.Copy() } ).ToList() );
	}

	/// <summary>Asks before a view is overwritten or deleted; replaceable in tests.</summary>
	public Func<string, bool> Confirm { get; set; } =
		text => AppMessageBox.Show( text, Lang.ColumnChooserTitle, MessageBoxButton.YesNo, MessageBoxImage.Question ) == MessageBoxResult.Yes;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( MoveUpCommand ), nameof( MoveDownCommand ) )]
	private ColumnChoice? _selectedItem;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( DeleteViewCommand ) )]
	private string? _selectedView;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( SaveViewCommand ) )]
	private string _newViewName = "";

	public bool CanApply => Items.Any( i => i.Visible );

	partial void OnSelectedViewChanged( string? value )
	{
		if ( _loadingView || WorkingSettings.FindView( value ) is not { } view )
			return;

		var layout = GridLayoutMerger.Merge( _defaults, view.Layout );
		_sort = [ .. layout.Sort ];
		_groups = [ .. layout.Groups ];
		LoadColumns( layout );
		NewViewName = view.Name;
	}

	[RelayCommand( CanExecute = nameof( CanMoveUp ) )]
	private void MoveUp() => Move( -1 );

	private bool CanMoveUp() => SelectedItem != null && Items.IndexOf( SelectedItem ) > 0;

	[RelayCommand( CanExecute = nameof( CanMoveDown ) )]
	private void MoveDown() => Move( 1 );

	private bool CanMoveDown() => SelectedItem != null && Items.IndexOf( SelectedItem ) < Items.Count - 1;

	private void Move( int step )
	{
		if ( SelectedItem is not { } item )
			return;

		var index = Items.IndexOf( item );
		Items.Move( index, index + step );
		MoveUpCommand.NotifyCanExecuteChanged();
		MoveDownCommand.NotifyCanExecuteChanged();
	}

	/// <summary>The standard layout of the list, also its sorting and grouping. The views stay.</summary>
	[RelayCommand]
	private void RestoreDefault()
	{
		_sort = [ .. _defaults.Sort ];
		_groups = [ .. _defaults.Groups ];
		LoadColumns( _defaults );
		_loadingView = true;
		SelectedView = null;
		_loadingView = false;
	}

	/// <summary>Stores the columns as they are in the window under the typed name; an existing name is overwritten.</summary>
	[RelayCommand( CanExecute = nameof( CanSaveView ) )]
	private void SaveView()
	{
		var name = NewViewName.Trim();
		var view = new GridNamedView { Name = name, Layout = BuildLayout() };
		if ( WorkingSettings.FindView( name ) is { } existing )
		{
			if ( !Confirm( string.Format( CultureInfo.CurrentCulture, Lang.ColumnChooserOverwriteView, existing.Name ) ) )
				return;

			view = new GridNamedView { Name = existing.Name, Layout = view.Layout };
			WorkingSettings.Views [ WorkingSettings.Views.IndexOf( existing ) ] = view;
		}
		else
		{
			WorkingSettings.Views.Add( view );
			ViewNames.Add( name );
		}

		_loadingView = true;
		SelectedView = view.Name;
		_loadingView = false;
		KeepViews();
	}

	private bool CanSaveView() => AllowViews && !string.IsNullOrWhiteSpace( NewViewName ) && CanApply;

	[RelayCommand( CanExecute = nameof( CanDeleteView ) )]
	private void DeleteView()
	{
		if ( WorkingSettings.FindView( SelectedView ) is not { } view
			|| !Confirm( string.Format( CultureInfo.CurrentCulture, Lang.ColumnChooserDeleteView, view.Name ) ) )
			return;

		WorkingSettings.Views.Remove( view );
		ViewNames.Remove( view.Name );
		_loadingView = true;
		SelectedView = null;
		_loadingView = false;
		NewViewName = "";
		KeepViews();
	}

	private bool CanDeleteView() => AllowViews && SelectedView != null;

	/// <summary>The layout of the window; the view that is chosen in it becomes the chosen view of the list.</summary>
	public GridLayout BuildLayout()
	{
		WorkingSettings.ActiveView = SelectedView;
		var shown = Items.Select( i => i.Name ).ToHashSet();
		return new GridLayout
		{
			Columns = Items.Select( i => new GridColumnState( i.Name, i.Visible, i.Width ) ).ToList(),
			// A hidden column can stay sorted, but a grouped column that is hidden would confuse: keep only shown ones
			Sort = _sort.Where( s => shown.Contains( s.Name ) ).ToList(),
			Groups = _groups.Where( g => Items.Any( i => i.Name == g && i.Visible ) ).ToList()
		};
	}

	private void LoadColumns( GridLayout layout )
	{
		foreach ( var item in Items )
			item.PropertyChanged -= OnItemChanged;

		Items.Clear();
		foreach ( var state in layout.Columns )
		{
			if ( _columns.FirstOrDefault( c => c.Name == state.Name ) is { } column )
				Items.Add( new ColumnChoice( column.Name, column.Header, state.Visible, state.Width ) );
		}

		// Columns the layout does not know (yet): at the end, as in the list
		foreach ( var column in _columns.Where( c => Items.All( i => i.Name != c.Name ) ) )
			Items.Add( new ColumnChoice( column.Name, column.Header, _defaults.Columns.FirstOrDefault( d => d.Name == column.Name )?.Visible ?? false ) );

		foreach ( var item in Items )
			item.PropertyChanged += OnItemChanged;

		SelectedItem = null;
		OnPropertyChanged( nameof( CanApply ) );
		SaveViewCommand.NotifyCanExecuteChanged();
	}

	private void OnItemChanged( object? sender, System.ComponentModel.PropertyChangedEventArgs e )
	{
		OnPropertyChanged( nameof( CanApply ) );
		SaveViewCommand.NotifyCanExecuteChanged();
	}
}
