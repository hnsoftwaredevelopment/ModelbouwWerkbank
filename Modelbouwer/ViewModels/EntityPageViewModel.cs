using System.ComponentModel;

using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public abstract partial class EntityPageViewModel<T> : AsyncObservableObject, IExcelExportSource<T>, ILeaveGuard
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
	// Messages (KAN-90: replaceable, so the delete and save flows can be tested without a message box)
	// -----------------------------

	/// <summary>Asks whether the item may be deleted; true for yes. Replaced in tests.</summary>
	internal Func<string, bool> ConfirmDelete { get; set; } = message =>
		AppMessageBox.Show( message, Lang.toolbarButtonActionDeleteMessageButtonText, MessageBoxButton.YesNo, MessageBoxImage.Warning ) == MessageBoxResult.Yes;

	/// <summary>Shows a message, such as the reasons a save is refused or why an item cannot be deleted. Replaced in tests.</summary>
	internal Action<string, MessageBoxImage> ShowMessage { get; set; } = ( message, image ) =>
		AppMessageBox.Show( message, Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, image );

	// -----------------------------
	// Leaving the screen with unsaved changes (KAN-315)
	// -----------------------------

	/// <summary>Asks Save, Discard or Cancel. Replaced in tests.</summary>
	internal Func<string, UnsavedChoice> AskUnsaved { get; set; } = UnsavedChangesDialog.Ask;

	/// <summary>
	/// Called by the navigation before another screen opens. With unsaved changes the user chooses: save (the screen
	/// saves and opens the next screen itself when the save succeeds), discard (the next screen opens; the screen and
	/// its view model are made new next time, so nothing of the edit remains) or stay.
	/// </summary>
	public virtual bool ConfirmLeave( Action continueLeaving )
	{
		if ( !HasUnsavedChanges || SelectedItem == null )
			return true;

		// A save is running: stay until it is done, so the same item is not saved twice
		if ( IsSaving )
			return false;

		switch ( AskUnsaved( Lang.generalUnsavedLeaveQuestion ) )
		{
			case UnsavedChoice.Discard:
				HasUnsavedChanges = false;
				return true;

			case UnsavedChoice.Save:
				ObserveBackgroundTask( SaveThenLeaveAsync( continueLeaving ) );
				return false;

			default:
				return false;
		}
	}

	private async Task SaveThenLeaveAsync( Action continueLeaving )
	{
		// Only a save that succeeded may leave: a refused save keeps the changes and shows why, so the user stays to
		// correct them. Not read from HasUnsavedChanges, which a row selection during the save can reset (PR #74).
		if ( await TrySaveAsync( CancellationToken.None ) )
			continueLeaving();
	}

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
			ShowMessage( ex.Message, MessageBoxImage.Error );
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
		if ( IsDisplayOnly( e.PropertyName ) )
			return;

		HasUnsavedChanges = true;
	}

	/// <summary>A property that only shows data (a looked-up name for a list column) and is not saved (KAN-307).</summary>
	protected virtual bool IsDisplayOnly( string? propertyName ) => false;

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

	private Task SaveAsync( CancellationToken cancellationToken ) => TrySaveAsync( cancellationToken );

	/// <summary>Validates and saves the selected item; true only when it was saved.</summary>
	private async Task<bool> TrySaveAsync( CancellationToken cancellationToken )
	{
		if ( IsSaving )
			return false;

		if ( SelectedItem == null )
			return false;

		// The selection can change or clear while the save runs; keep working on the item being saved.
		var saving = SelectedItem;

		// Busy from the validation on (it can query the database), so a second save of a new item cannot slip in
		// and insert it twice (CodeRabbit, PR #74)
		IsSaving = true;
		try
		{
			var validation = await Validator.ValidateAsync( saving, cancellationToken );
			if ( !validation.IsValid )
			{
				ShowMessage( string.Join( "\n", validation.Errors ), MessageBoxImage.Error );
				return false;
			}

			try
			{
				if ( GetId( saving ) == 0 )
				{
					var id = await InsertAsync( saving, cancellationToken );
					SetId( saving, id );
				}
				else
				{
					await UpdateAsync( saving, cancellationToken );
				}
			}
			catch ( Exception ex ) when ( ex is not OperationCanceledException && ex is not EntityInUseException )
			{
				// The database refused the save: show why and keep the changes, instead of stopping the app (KAN-321)
				Debug.WriteLine( $"Save failed: {ex}" );
				ShowMessage( $"{Lang.generalSaveFailedMessage}\n\n{ex.Message}", MessageBoxImage.Error );
				return false;
			}

			// The reload selects the first item; the item just saved stays selected instead (KAN-90).
			var savedId = GetId( saving );
			await ReloadAsync( cancellationToken );
			if ( savedId != 0 && Items.FirstOrDefault( i => GetId( i ) == savedId ) is { } saved )
				SelectedItem = saved;
		}
		finally
		{
			IsSaving = false;
		}

		HasUnsavedChanges = false;
		return true;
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

			// The counter under the list ("12 of 61") counts the rows the grid shows; recount after a load (KAN-321)
			RefreshGridFilter?.Invoke();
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
			// Any other failure: tell the user instead of taking the application down.
			ShowMessage( $"{Lang.generalMessageboxDeleteError}: {ex.Message}", MessageBoxImage.Error );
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