using CommunityToolkit.Mvvm.Input;

using Syncfusion.UI.Xaml.TreeGrid;
using Syncfusion.Windows.Shared;

namespace Modelbouwer.ViewModels;

public partial class StorageLocationPageViewModel : EntityPageViewModel<StorageLocationModel>
{
	private readonly IStorageLocationService _dataService;

	// Collections
	public ObservableCollection<StorageLocationModel> StorageLocations { get; } = [ ];
	public ObservableCollection<StorageLocationModel> StorageLocationTree { get; } = [ ];

	/// <summary>Called around rebuilding the tree, so the view can keep the open branches (a save reloads the list).</summary>
	public Action? BeforeTreeRebuild { get; set; }
	public Action? AfterTreeRebuild { get; set; }

	// Commands
	public IRelayCommand AddStorageLocationCommand => AddCommand;
	public IAsyncRelayCommand SaveStorageLocationCommand => SaveCommand;
	public IRelayCommand DeleteStorageLocationCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );
	public IRelayCommand AddSubStorageLocationCommand { get; }

	private IRelayCommand? _clearSearchCommand;

	private ICommand? _expandCommand;

	public ICommand? ExpandCommand
	{
		get { return _expandCommand; }
		set { _expandCommand = value; }
	}

	private ICommand _collapseCommand = null!;

	public ICommand CollapseCommand
	{
		get { return _collapseCommand; }
		set { _collapseCommand = value; }
	}

	internal delegate void FilterChanged();
	internal FilterChanged? _filterChanged;

	// Constructor
	public StorageLocationPageViewModel( IStorageLocationService dataService, IEntityValidator<StorageLocationModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_dataService = dataService;

		AddSubStorageLocationCommand = new RelayCommand( AddSubStorageLocation, () => SelectedItem is { StorageId: > 0 } );

		ExpandCommand = new DelegateCommand<object>( ExpandExecute );
		CollapseCommand = new DelegateCommand<object>( CollapseExecute );

		// Started last: a load that finishes at once selects an item, which needs the commands above.
		ObserveBackgroundTask( ReloadAsync() );
	}

	protected override void OnPropertyChanged( System.ComponentModel.PropertyChangedEventArgs e )
	{
		base.OnPropertyChanged( e );

		if ( e.PropertyName == nameof( SearchText ) )
		{
			_filterChanged?.Invoke();
		}
	}

	protected override void OnSelectedItemChanged( StorageLocationModel? oldValue, StorageLocationModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		AddSubStorageLocationCommand.NotifyCanExecuteChanged();
	}

	public bool FilterStorageLocation( object obj )
	{
		if ( obj is not StorageLocationModel storagelocation )
			return false;

		if ( string.IsNullOrWhiteSpace( base.SearchText ) )
			return true;

		return storagelocation.StorageName?.Contains( base.SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	protected override Task<List<StorageLocationModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllStorageLocationsAsync( cancellationToken );
	protected override Task<int> InsertAsync( StorageLocationModel item, CancellationToken cancellationToken ) => _dataService.InsertNewStorageLocationAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( StorageLocationModel item, CancellationToken cancellationToken ) => _dataService.UpdateStorageLocationAsync( UpdateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( StorageLocationModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		if ( !ConfirmDelete( $"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.StorageName}' {Lang.toolbarButtonActionDeleteMessageQuestionStorageLocationSuffix}" ) )
			return;


		try
		{
			await _dataService.DeleteStorageLocationAsync( item.StorageId, cancellationToken );
		}
		catch ( EntityInUseException ex )
		{
			ShowMessage( ex.Message, MessageBoxImage.Information );
		}
	}

	private void ExpandExecute( object obj )
	{
		var treeGrid = obj as SfTreeGrid;
		treeGrid?.ExpandAllNodes();
	}

	private void CollapseExecute( object obj )
	{
		var treeGrid = obj as SfTreeGrid;
		treeGrid?.CollapseAllNodes();
	}

	public ObservableCollection<StorageLocationModel> BuildTree( IEnumerable<StorageLocationModel> flatList )
	{
		var lookup = flatList.ToDictionary(c => c.StorageId);

		foreach ( var c in lookup.Values )
			c.Children.Clear();

		foreach ( var storagelocation in lookup.Values )
		{
			if ( storagelocation.ParentId != null &&
				lookup.TryGetValue( storagelocation.ParentId.Value, out var parent ) )
			{
				parent.Children.Add( storagelocation );
			}
		}

		return new ObservableCollection<StorageLocationModel>( lookup.Values.Where( c => c.ParentId == null || c.ParentId == 0 ) );
	}

	protected override int GetId( StorageLocationModel item ) => item.StorageId;

	// Rearranging the tree by dragging (KAN-359)
	protected override bool SupportsMove => true;
	protected override int? GetParentId( StorageLocationModel item ) => item.ParentId;
	protected override void SetParentId( StorageLocationModel item, int? parentId ) => item.ParentId = parentId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.StorageLocation;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( StorageLocationModel item ) => item.StorageName ?? string.Empty;
	protected override void SetId( StorageLocationModel item, int id ) => item.StorageId = id;

	protected override StorageLocationModel CreateNewItem() => new()
	{
		StorageId = 0,
		ParentId = 0,
		StorageName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();

		BeforeTreeRebuild?.Invoke();
		StorageLocationTree.Clear();

		var tree = BuildTree(Items);
		foreach ( var root in tree )
			StorageLocationTree.Add( root );

		OnPropertyChanged( nameof( StorageLocationTree ) );
		AfterTreeRebuild?.Invoke();
	}

	/// <summary>A new storage location under the selected one, typed in the tree itself (KAN-384).</summary>
	private void AddSubStorageLocation()
	{
		if ( SelectedItem is not { StorageId: > 0 } parent )
			return;

		AddNewItem( () => new StorageLocationModel { StorageId = 0, StorageName = string.Empty, ParentId = parent.StorageId } );
	}

	// KAN-384: a storage location is only a name; added and renamed in the tree itself
	protected override bool UsesInlineEdit => true;
	/// <summary>The duplicate found when adding is shown again when the search hides it (CodeRabbit, PR #93).</summary>
	protected override bool IsShownBySearch( StorageLocationModel item ) => FilterRecords( item );
	protected override string? GetInlineName( StorageLocationModel item ) => item.StorageName;
	protected override void SetInlineName( StorageLocationModel item, string? name ) => item.StorageName = name ?? string.Empty;

	/// <summary>Names only have to differ under the same parent (StorageLocationService.NameExistsAsync).</summary>
	protected override bool InSameNameGroup( StorageLocationModel item, StorageLocationModel other ) =>
		( item.ParentId ?? 0 ) == ( other.ParentId ?? 0 );

	protected override void ShowNewItem( StorageLocationModel item )
	{
		if ( item.ParentId is > 0 && Items.FirstOrDefault( s => s.StorageId == item.ParentId ) is { } parent )
			parent.Children.Add( item );
		else
			StorageLocationTree.Add( item );
	}

	protected override void HideNewItem( StorageLocationModel item )
	{
		if ( item.ParentId is > 0 && Items.FirstOrDefault( s => s.StorageId == item.ParentId ) is { } parent )
			parent.Children.Remove( item );
		else
			StorageLocationTree.Remove( item );
	}

	#region Filtering
	public bool FilterRecords( object o )
	{
		if ( o is not StorageLocationModel storagelocation )
			return false;

		// A new storage location being typed in the tree stays visible, whatever the search (KAN-384)
		if ( string.IsNullOrWhiteSpace( SearchText ) || storagelocation.StorageId == 0 )
			return true;

		if ( storagelocation.StorageName?
			.Contains( SearchText, StringComparison.OrdinalIgnoreCase ) == true )
			return true;

		return HasMatchingChild( storagelocation );
	}

	private bool HasMatchingChild( StorageLocationModel parent )
	{
		if ( parent.Children == null || parent.Children.Count == 0 )
			return false;

		foreach ( var child in parent.Children )
		{
			if ( child.StorageName?
				.Contains( SearchText, StringComparison.OrdinalIgnoreCase ) == true )
				return true;

			if ( HasMatchingChild( child ) )
				return true;
		}

		return false;
	}
	#endregion

	private static Dictionary<string, object?> CreateParameters( StorageLocationModel c ) => new()
	{
		{ $"@{DBNames.StorageFieldNameParentId}", c.ParentId == 0 ? null : c.ParentId },
		{ $"@{DBNames.StorageFieldNameName}", c.StorageName?.Trim() }
	};

	private static Dictionary<string, object?> UpdateParameters( StorageLocationModel c ) => new()
	{
		{ $"@{DBNames.StorageFieldNameId}", c.StorageId },
		{ $"@{DBNames.StorageFieldNameParentId}", c.ParentId == 0 ? null : c.ParentId },
		{ $"@{DBNames.StorageFieldNameName}", c.StorageName?.Trim() }
	};
}