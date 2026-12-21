using System.ComponentModel;

using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public abstract partial class EntityPageViewModel<T> : AsyncObservableObject, IExcelExportSource<T>, ILeaveGuard, IInlineEditSource
{
	private protected readonly IEntityValidator<T> Validator;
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
		if ( await TrySaveAsync( SelectedItem, CancellationToken.None ) )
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
	[ObservableProperty] private protected bool _isLoading;
	[ObservableProperty] private protected bool _isSaving;
	[ObservableProperty] private protected bool _isDeleting;
	[ObservableProperty] private protected bool _isImporting;
	[ObservableProperty] private protected string _searchText = string.Empty;
	[ObservableProperty] private protected string _importStatus = string.Empty;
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
	public IRelayCommand RenameCommand => _renameCommand ??= new RelayCommand( Rename, CanRename );
	public IAsyncRelayCommand DeleteCommand => _deleteCommand ??= new AsyncRelayCommand( DeleteCommandAsync, CanDelete );
	public IAsyncRelayCommand SaveCommand => _saveCommand ??= new AsyncRelayCommand( SaveAsync, CanSave );
	public IAsyncRelayCommand ReloadCommand => _reloadCommand ??= new AsyncRelayCommand( cancellationToken => ReloadAsync( cancellationToken ) );
	public IAsyncRelayCommand ReloadContactsCommand => _reloadContactsCommand ??= new AsyncRelayCommand( cancellationToken => ReloadAsync( cancellationToken ) );
	public IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );

	private IRelayCommand? _addCommand;
	private IRelayCommand? _renameCommand;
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

		// A name that was refused stays marked when the list selects its line again to open the cell (CodeRabbit, PR #93)
		if ( newValue != null && _inlineOriginalNames.TryGetValue( newValue, out var original )
			&& !string.Equals( GetInlineName( newValue ), original, StringComparison.Ordinal ) )
			HasUnsavedChanges = true;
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
	private void Add() => AddNewItem( CreateNewItem );

	/// <summary>
	/// Adds a new item and selects it; on a screen with <see cref="UsesInlineEdit"/> the list opens its name. While a new
	/// item is not saved yet, that one is selected again instead of adding a second one. The tree screens use this for
	/// "new sub item" as well (KAN-384).
	/// </summary>
	protected void AddNewItem( Func<T> create )
	{
		var existing = Items.FirstOrDefault(i => GetId(i) == 0);
		if ( existing != null )
		{
			SelectedItem = existing;
			if ( UsesInlineEdit )
				InlineEditRequested?.Invoke( this, existing );
			return;
		}

		_selectionBeforeAdd = SelectedItem;
		var item = create();
		Items.Add( item );
		ShowNewItem( item );
		SelectedItem = item;

		HasUnsavedChanges = true;
		if ( UsesInlineEdit && item is not null )
			InlineEditRequested?.Invoke( this, item );
	}

	/// <summary>Puts a new item where the list shows it; the tree screens place it under its parent (KAN-384).</summary>
	protected virtual void ShowNewItem( T item ) { }

	/// <summary>Takes a new item that is not saved away from where <see cref="ShowNewItem"/> put it.</summary>
	protected virtual void HideNewItem( T item ) { }

	/// <summary>
	/// Two items whose names must differ. All items of a flat list; in the tree screens only items under the same parent,
	/// as the database checks it (KAN-384).
	/// </summary>
	protected virtual bool InSameNameGroup( T item, T other ) => true;

	// -----------------------------
	// Adding and renaming in the list itself (KAN-384)
	// -----------------------------

	/// <summary>True for a screen whose items only have a name: added and renamed in the list, without a detail panel.</summary>
	protected virtual bool UsesInlineEdit => false;

	/// <summary>The name of an item, edited in the list. Only used when <see cref="UsesInlineEdit"/> is true.</summary>
	protected virtual string? GetInlineName( T item ) => null;

	/// <summary>Sets the name of an item. Only used when <see cref="UsesInlineEdit"/> is true.</summary>
	protected virtual void SetInlineName( T item, string? name ) { }

	public event EventHandler<object>? InlineEditRequested;

	/// <summary>
	/// True when the search shows this item. A duplicate that the search hides is shown again before it is selected
	/// (CodeRabbit, PR #93). The screens pass their own list filter.
	/// </summary>
	protected virtual bool IsShownBySearch( T item ) =>
		string.IsNullOrWhiteSpace( SearchText )
		|| GetInlineName( item )?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;

	private T? _selectionBeforeAdd;

	// The name of each item from before its edit started. Per item, so a commit that runs late (the list asks for it
	// on the background) still knows its own original after the next row has started an edit (CodeRabbit, PR #93).
	private readonly Dictionary<object, string?> _inlineOriginalNames = new( ReferenceEqualityComparer.Instance );

	private bool CanRename() => UsesInlineEdit && SelectedItem is { } item && GetId( item ) != 0 && !IsSaving;

	private void Rename()
	{
		if ( CanRename() && SelectedItem is { } item )
			InlineEditRequested?.Invoke( this, item );
	}

	void IInlineEditSource.BeginInlineEdit( object item )
	{
		if ( item is not T typed )
			return;

		// The cell opens again after a refused name: the name from before the first edit stays the one to restore
		_inlineOriginalNames.TryAdd( typed, GetInlineName( typed ) );
	}

	Task<bool> IInlineEditSource.CommitInlineEditAsync( object item ) =>
		item is T typed ? CommitInlineEditAsync( typed, CancellationToken.None ) : Task.FromResult( true );

	void IInlineEditSource.CancelInlineEdit( object item )
	{
		if ( item is T typed )
			CancelInlineEdit( typed );
	}

	ICommand IInlineEditSource.AddCommand => AddCommand;
	ICommand IInlineEditSource.RenameCommand => RenameCommand;
	ICommand IInlineEditSource.DeleteCommand => DeleteCommand;

	/// <summary>
	/// Enter in the name cell. An empty name cancels. A new item with the name of an existing one is not added: the
	/// existing one is selected. A rename to an existing name keeps the cell open with a message. Otherwise the item is
	/// saved as usual (validation, reload, the saved item selected). True when the edit is done.
	/// </summary>
	internal async Task<bool> CommitInlineEditAsync( T item, CancellationToken cancellationToken )
	{
		var isNew = GetId( item ) == 0;
		var editing = _inlineOriginalNames.TryGetValue( item!, out var original );

		// A late end-edit after Escape or after a finished edit: the item is no longer being edited
		if ( !isNew && !editing && !HasUnsavedChanges )
			return true;

		var name = GetInlineName( item )?.Trim();

		if ( string.IsNullOrEmpty( name ) )
		{
			CancelInlineEdit( item );
			return true;
		}

		if ( !isNew && string.Equals( name, original?.Trim(), StringComparison.Ordinal ) )
		{
			// Only spaces added: the list shows the name as it is in the database again (CodeRabbit, PR #93)
			if ( editing && !string.Equals( GetInlineName( item ), original, StringComparison.Ordinal ) )
				SetInlineName( item, original );

			EndInlineEdit( item );
			HasUnsavedChanges = false;
			return true;
		}

		var duplicate = Items.FirstOrDefault( i => !ReferenceEquals( i, item ) && InSameNameGroup( item, i )
			&& string.Equals( GetInlineName( i )?.Trim(), name, StringComparison.CurrentCultureIgnoreCase ) );
		if ( duplicate != null )
		{
			if ( isNew )
			{
				// Herbert (KAN-384): adding a name that exists cancels the new line and selects the existing one
				RemoveNewItem( item );

				// The existing one may be hidden by the search: show it before selecting it (CodeRabbit, PR #93)
				if ( !IsShownBySearch( duplicate ) )
					SearchText = string.Empty;

				SelectedItem = duplicate;
				return true;
			}

			ShowMessage( string.Format( CultureInfo.CurrentCulture, Lang.InlineEditNameExists, name ), MessageBoxImage.Information );
			return false;
		}

		SetInlineName( item, name );
		SelectedItem = item;
		if ( !await TrySaveAsync( item, cancellationToken ) )
		{
			// Not saved: leaving the screen warns about it until Escape or a save that works (CodeRabbit, PR #93)
			HasUnsavedChanges = true;
			return false;
		}

		// A saved name the search does not match would vanish from the list: show it (Herbert's test, PR #93)
		if ( SelectedItem is { } saved && !IsShownBySearch( saved ) )
			SearchText = string.Empty;

		EndInlineEdit( item );
		return true;
	}

	/// <summary>Escape in the name cell: a new item disappears, a renamed item gets its old name back.</summary>
	internal void CancelInlineEdit( T item )
	{
		if ( GetId( item ) == 0 )
			RemoveNewItem( item );
		else if ( _inlineOriginalNames.TryGetValue( item!, out var original ) )
			SetInlineName( item, original );

		EndInlineEdit( item );
		HasUnsavedChanges = false;
	}

	private void RemoveNewItem( T item )
	{
		HideNewItem( item );
		Items.Remove( item );
		var before = _selectionBeforeAdd;
		SelectedItem = before != null && Items.Contains( before ) ? before : Items.FirstOrDefault();
		EndInlineEdit( item );
		HasUnsavedChanges = false;
	}

	private void EndInlineEdit( T item )
	{
		_inlineOriginalNames.Remove( item! );
		_selectionBeforeAdd = default;
	}

	private Task SaveAsync( CancellationToken cancellationToken ) => TrySaveAsync( SelectedItem, cancellationToken );

	/// <summary>Validates and saves an item, normally the selected one; true only when it was saved.</summary>
	private async Task<bool> TrySaveAsync( T? item, CancellationToken cancellationToken )
	{
		if ( IsSaving )
			return false;

		if ( item == null )
			return false;

		// The selection can change or clear while the save runs; keep working on the item being saved.
		var saving = item;

		// Busy from the validation on (it can query the database), so a second save of a new item cannot slip in
		// and insert it twice (CodeRabbit, PR #74)
		IsSaving = true;
		try
		{
			ValidationResult validation;
			try
			{
				validation = await Validator.ValidateAsync( saving, cancellationToken );
			}
			catch ( Exception ex ) when ( ex is not OperationCanceledException )
			{
				// The validation asks the database whether the name exists; without a connection nothing was saved.
				// Show it and keep the changes, so the name can be saved again (CodeRabbit, PR #93)
				Debug.WriteLine( $"Validation failed: {ex}" );
				ShowMessage( $"{Lang.generalSaveFailedMessage}\n\n{ex.Message}", MessageBoxImage.Error );
				return false;
			}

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
			try
			{
				await ReloadAsync( cancellationToken );
			}
			catch ( Exception ex ) when ( ex is not OperationCanceledException )
			{
				// Saved, only the list could not be read again: that is no failed save (CodeRabbit, PR #93)
				Debug.WriteLine( $"Reload after save failed: {ex}" );
				ShowMessage( $"{Lang.ProductBulkEditReloadFailed}\n\n{ex.Message}", MessageBoxImage.Warning );
			}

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
		_renameCommand?.NotifyCanExecuteChanged();
	}

	private void NotifyDeleteCommandsCanExecuteChanged()
	{
		_deleteCommand?.NotifyCanExecuteChanged();
		_renameCommand?.NotifyCanExecuteChanged();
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

			if ( Items.Count > 0 )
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