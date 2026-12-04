using System.ComponentModel;

using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public abstract partial class EntityPageViewModel<T> : AsyncObservableObject, IExcelExportSource<T>
{
	protected readonly IEntityValidator<T> Validator;
	private readonly IWhereUsedService? _whereUsedService;

	protected EntityPageViewModel( IEntityValidator<T> validator, IWhereUsedService? whereUsedService = null )
	{
		Validator = validator;
		_whereUsedService = whereUsedService;
	}

	// -----------------------------
	// Excel export (KAN-306)
	// -----------------------------

	/// <summary>All data of an item for the Excel export; empty exports the grid columns.</summary>
	public virtual IReadOnlyList<ExcelColumn<T>> ExcelColumns => [ ];

	/// <summary>Name of the Excel table; the screen gives a readable name, such as "Producten".</summary>
	public virtual string ExcelTableName => typeof( T ).Name.EndsWith( "Model", StringComparison.Ordinal ) ? typeof( T ).Name [ ..^5 ] : typeof( T ).Name;

	/// <summary>Extra worksheets for the export; none by default.</summary>
	public virtual Task<IReadOnlyList<ExcelSheet>> GetExtraSheetsAsync( IReadOnlyList<T> items, CancellationToken cancellationToken ) =>
		Task.FromResult<IReadOnlyList<ExcelSheet>>( [ ] );

	/// <summary>The "Used" column: empty while the count is unknown, as on the screen.</summary>
	protected ExcelColumn<T> UsageColumn() =>
		new( Lang.WhereUsedColumnHeader, item => UsageCounts is { } counts ? counts.GetValueOrDefault( GetId( item ) ) : ( object? ) null );

	/// <summary>A yes/no value in the language of the user.</summary>
	protected static string YesNo( bool value ) => value ? Lang.ExcelValueYes : Lang.ExcelValueNo;

	// -----------------------------
	// Where used & go to item (KAN-149)
	// -----------------------------

	/// <summary>The screen this view model belongs to, for "go to item" and the used count. Null when neither applies.</summary>
	protected virtual MasterDataKind? NavigationKind => null;

	/// <summary>True when this screen shows a "Used" column.</summary>
	protected virtual bool ShowsUsageCount => false;

	/// <summary>
	/// Number of places each item is used, by id. Kept apart from the models so loading it never marks an item as changed.
	/// Null while the count is unknown (not loaded yet, or loading failed): the column then stays empty instead of showing 0.
	/// </summary>
	[ObservableProperty]
	private IReadOnlyDictionary<int, int>? _usageCounts;

	/// <summary>Only the latest count load may set <see cref="UsageCounts"/>, whatever order the loads finish in.</summary>
	private int _usageCountsGeneration;

	public IAsyncRelayCommand<object?> ShowWhereUsedCommand => _showWhereUsedCommand ??= new AsyncRelayCommand<object?>( ShowWhereUsedAsync );
	private IAsyncRelayCommand<object?>? _showWhereUsedCommand;

	/// <summary>Shows the where-used list; returns the line the user wants to open, or null. Replaced in tests.</summary>
	internal Func<string, List<WhereUsedItemModel>, WhereUsedItemModel?> ShowWhereUsedDialog { get; set; } = WhereUsedDialogs.Show;

	private async Task LoadUsageCountsAsync( CancellationToken cancellationToken )
	{
		if ( !ShowsUsageCount || _whereUsedService == null || NavigationKind is not { } kind )
			return;

		var generation = Interlocked.Increment( ref _usageCountsGeneration );
		try
		{
			var counts = await _whereUsedService.GetUsageCountsAsync( kind, cancellationToken ) ?? new Dictionary<int, int>();
			if ( generation == Volatile.Read( ref _usageCountsGeneration ) )
				UsageCounts = counts;
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			// The count is extra information; the screen must keep working without it, but must not show stale or zero counts.
			Debug.WriteLine( $"Error loading usage counts for {kind}: {ex.Message}" );
			if ( generation == Volatile.Read( ref _usageCountsGeneration ) )
				UsageCounts = null;
		}
	}

	private async Task ShowWhereUsedAsync( object? parameter, CancellationToken cancellationToken )
	{
		if ( parameter is not T item || _whereUsedService == null || NavigationKind is not { } kind )
			return;

		var id = GetId( item );
		if ( id == 0 )
			return;

		List<WhereUsedItemModel> usages;
		try
		{
			usages = await _whereUsedService.GetUsagesAsync( kind, id, cancellationToken ) ?? [];
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			// A failing lookup must not take the application down.
			MessageBox.Show( ex.Message, Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Error );
			return;
		}

		var target = ShowWhereUsedDialog( GetDisplayName( item ), usages );
		if ( target != null )
			ItemNavigator.Request( target.Kind, target.TargetId );
	}

	/// <summary>Name of the item for the where-used window title.</summary>
	protected virtual string GetDisplayName( T item ) => item?.ToString() ?? string.Empty;

	/// <summary>
	/// Takes the "go to item" request for this screen, if any. Called before loading, so a request belongs to the load
	/// it was made for and never lingers for a later, unrelated reload when this load fails.
	/// </summary>
	private int? TakePendingSelection() =>
		NavigationKind is { } kind && ItemNavigator.TryTake( kind, out var id ) ? id : null;

	/// <summary>Selects the requested item after loading.</summary>
	private void ApplyPendingSelection( int? id )
	{
		if ( id == null )
			return;

		var target = Items.FirstOrDefault( i => GetId( i ) == id.Value );
		if ( target != null )
			SelectedItem = target;
	}

	// -----------------------------
	// Collections & selection
	// -----------------------------
	public ObservableCollection<T> Items { get; } = new();

	public T? SelectedItem
	{
		get;
		set
		{
			if ( !EqualityComparer<T?>.Default.Equals( field, value ) )
			{
				var oldValue = field;

				if ( SetProperty( ref field, value ) )
				{
					OnSelectedItemChanged( oldValue, value );
					NotifyDeleteCommandsCanExecuteChanged();
				}
			}
		}
	}

	// -----------------------------
	// State
	// -----------------------------
	[ObservableProperty] protected bool _isLoading;
	[ObservableProperty] protected bool _isSaving;
	[ObservableProperty] protected bool _isDeleting;
	[ObservableProperty] protected bool _isImporting;
	[ObservableProperty] protected string _searchText = string.Empty;
	[ObservableProperty] protected string _importStatus = string.Empty;
	[ObservableProperty]
	private bool hasUnsavedChanges;

	public int TotalItemCount => Items.Count;

	private int _visibleItemCount;
	public int VisibleItemCount
	{
		get => _visibleItemCount;
		set => SetProperty( ref _visibleItemCount, value );
	}

	// Grid filtering hook
	public Action? RefreshGridFilter { get; set; }

	// -----------------------------
	// Commands
	// -----------------------------
	public IRelayCommand AddCommand => _addCommand ??= new RelayCommand( Add );
	public IAsyncRelayCommand DeleteCommand => _deleteCommand ??= new AsyncRelayCommand( DeleteCommandAsync, CanDelete );
	public IAsyncRelayCommand SaveCommand => _saveCommand ??= new AsyncRelayCommand( SaveAsync, CanSave );
	public IAsyncRelayCommand ReloadCommand => _reloadCommand ??= new AsyncRelayCommand( cancellationToken => ReloadAsync( cancellationToken ) );
	public IAsyncRelayCommand ReloadContactsCommand => _reloadContactsCommand ??= new AsyncRelayCommand( cancellationToken => ReloadAsync( cancellationToken ) );
	public IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );

	private IRelayCommand? _addCommand;
	private IAsyncRelayCommand? _deleteCommand;
	private IAsyncRelayCommand? _saveCommand;
	private IAsyncRelayCommand? _reloadCommand;
	private IAsyncRelayCommand? _reloadContactsCommand;
	private IRelayCommand? _clearSearchCommand;

	// -----------------------------
	// Abstract hooks for child
	// -----------------------------
	protected abstract Task<List<T>> LoadItemsAsync( CancellationToken cancellationToken );
	protected abstract Task<int> InsertAsync( T item, CancellationToken cancellationToken );
	protected abstract Task UpdateAsync( T item, CancellationToken cancellationToken );
	protected abstract Task DeleteAsync( T item, CancellationToken cancellationToken );
	protected abstract int GetId( T item );
	protected abstract void SetId( T item, int id );
	protected abstract T CreateNewItem();

	protected virtual void OnSelectedItemChanged( T? oldValue, T? newValue )
	{
		if ( oldValue is INotifyPropertyChanged oldNpc )
			oldNpc.PropertyChanged -= Item_PropertyChanged;

		if ( newValue is INotifyPropertyChanged newNpc )
			newNpc.PropertyChanged += Item_PropertyChanged;

		HasUnsavedChanges = false;
	}

	private void Item_PropertyChanged( object? sender, PropertyChangedEventArgs e )
	{
		HasUnsavedChanges = true;
	}

	// -----------------------------
	// Default implementations
	// -----------------------------
	private void Add()
	{
		var existing = Items.FirstOrDefault(i => GetId(i) == 0);
		if ( existing != null )
		{
			SelectedItem = existing;
			return;
		}

		var item = CreateNewItem();
		Items.Add( item );
		SelectedItem = item;

		HasUnsavedChanges = true;
	}

	private async Task SaveAsync( CancellationToken cancellationToken )
	{
		if ( IsSaving )
			return;

		if ( SelectedItem == null )
			return;

		var validation = await Validator.ValidateAsync( SelectedItem, cancellationToken );
		if ( !validation.IsValid )
		{
			MessageBox.Show(
				string.Join( "\n", validation.Errors ),
				Lang.generalMessageboxWarningTitle,
				MessageBoxButton.OK,
				MessageBoxImage.Error, MessageBoxResult.Abort );
			return;
		}

		IsSaving = true;
		try
		{
			if ( GetId( SelectedItem ) == 0 )
			{
				var id = await InsertAsync( SelectedItem, cancellationToken );
				SetId( SelectedItem, id );
			}
			else
			{
				await UpdateAsync( SelectedItem, cancellationToken );
			}

			await ReloadAsync( cancellationToken );
		}
		finally
		{
			IsSaving = false;
		}

		HasUnsavedChanges = false;
	}

	partial void OnIsSavingChanged( bool value ) => NotifySaveCommandsCanExecuteChanged();
	partial void OnHasUnsavedChangesChanged( bool value ) => NotifySaveCommandsCanExecuteChanged();
	partial void OnIsDeletingChanged( bool value ) => NotifyDeleteCommandsCanExecuteChanged();

	private bool CanSave() => HasUnsavedChanges && !IsSaving;
	private bool CanDelete() => SelectedItem != null && !IsDeleting;

	private void NotifySaveCommandsCanExecuteChanged()
	{
		_saveCommand?.NotifyCanExecuteChanged();
	}

	private void NotifyDeleteCommandsCanExecuteChanged()
	{
		_deleteCommand?.NotifyCanExecuteChanged();
	}

	protected Task ReloadAsync() => ReloadAsync( CancellationToken.None );

	protected async Task ReloadAsync( CancellationToken cancellationToken )
	{
		var pendingSelection = TakePendingSelection();
		IsLoading = true;
		try
		{
			var items = await PerformanceTrace.MeasureAsync( $"{nameof( EntityPageViewModel<T> )}.{nameof( ReloadAsync )}", () => LoadItemsAsync( cancellationToken ) );
			cancellationToken.ThrowIfCancellationRequested();
			Items.Clear();
			foreach ( var item in items )
				Items.Add( item );

			if ( Items.Any() )
				SelectedItem = Items.First();

			OnItemsLoaded();
			ApplyPendingSelection( pendingSelection );
		}
		finally
		{
			IsLoading = false;
		}

		await LoadUsageCountsAsync( cancellationToken );
	}

	private async Task DeleteCommandAsync( CancellationToken cancellationToken )
	{
		if ( IsDeleting )
			return;

		if ( SelectedItem == null )
			return;

		IsDeleting = true;
		try
		{
			await DeleteAsync( SelectedItem, cancellationToken );
			await ReloadAsync( cancellationToken );
		}
		catch ( Exception ex )
		{
			// fallback logging, mocht er toch iets misgaan
			MessageBox.Show( $"{Lang.generalMessageboxDeleteError}: {ex.Message}" );
		}
		finally
		{
			IsDeleting = false;
		}
	}


	partial void OnSearchTextChanged( string value )
	{
		RefreshGridFilter?.Invoke();
		OnPropertyChanged( nameof( _visibleItemCount ) );
	}

	protected virtual void OnItemsLoaded()
	{
		OnPropertyChanged( nameof( TotalItemCount ) );
	}
}