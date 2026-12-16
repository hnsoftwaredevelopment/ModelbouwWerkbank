using CommunityToolkit.Mvvm.Input;

using Syncfusion.UI.Xaml.TreeGrid;
using Syncfusion.Windows.Shared;

namespace Modelbouwer.ViewModels;

public partial class WorkTypePageViewModel : EntityPageViewModel<WorkTypeModel>
{
	private readonly IWorkTypeService _dataService;

	// Collections
	public ObservableCollection<WorkTypeModel> WorkTypes { get; } = [ ];
	public ObservableCollection<WorkTypeModel> WorkTypeTree { get; } = [ ];

	/// <summary>Called around rebuilding the tree, so the view can keep the open branches (a save reloads the list).</summary>
	public Action? BeforeTreeRebuild { get; set; }
	public Action? AfterTreeRebuild { get; set; }

	// Commands
	public IRelayCommand AddWorkTypeCommand => AddCommand;
	public IAsyncRelayCommand SaveWorkTypeCommand => SaveCommand;
	public IRelayCommand DeleteWorkTypeCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );
	public IRelayCommand AddSubWorkTypeCommand { get; }

	private IRelayCommand? _clearSearchCommand;

	private ICommand? _expandCommand;

	public ICommand? ExpandCommand
	{
		get { return _expandCommand; }
		set { _expandCommand = value; }
	}

	private ICommand? _collapseCommand;

	public ICommand? CollapseCommand
	{
		get { return _collapseCommand; }
		set { _collapseCommand = value; }
	}

	internal delegate void FilterChanged();
	internal FilterChanged? _filterChanged;

	// Constructor
	public WorkTypePageViewModel( IWorkTypeService dataService, IEntityValidator<WorkTypeModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_dataService = dataService;

		AddSubWorkTypeCommand = new RelayCommand( AddSubWorkType, () => SelectedItem is { WorktypeId: > 0 } );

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

	// Override SelectedItem changed om DefaultWorkType te zetten
	protected override void OnSelectedItemChanged( WorkTypeModel? oldValue, WorkTypeModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		AddSubWorkTypeCommand.NotifyCanExecuteChanged();
	}

	public bool FilterWorkType( object obj )
	{
		if ( obj is not WorkTypeModel worktype )
			return false;

		if ( string.IsNullOrWhiteSpace( base.SearchText ) )
			return true;

		return worktype.WorktypeName?.Contains( base.SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<WorkTypeModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllWorkTypesAsync( cancellationToken );
	protected override Task<int> InsertAsync( WorkTypeModel item, CancellationToken cancellationToken ) => _dataService.InsertNewWorkTypeAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( WorkTypeModel item, CancellationToken cancellationToken ) => _dataService.UpdateWorkTypeAsync( UpdateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( WorkTypeModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		if ( !ConfirmDelete( $"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.WorktypeName}' {Lang.toolbarButtonActionDeleteMessageQuestionWorkTypeSuffix}" ) )
			return;

		try
		{
			await _dataService.DeleteWorkTypeAsync( item.WorktypeId, cancellationToken );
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

	public ObservableCollection<WorkTypeModel> BuildTree( IEnumerable<WorkTypeModel> flatList )
	{
		var lookup = flatList.ToDictionary(c => c.WorktypeId);

		// Make sure Children are not doubled
		foreach ( var c in lookup.Values )
			c.Children.Clear();

		foreach ( var worktype in lookup.Values )
		{
			if ( worktype.ParentId != null &&
				lookup.TryGetValue( worktype.ParentId.Value, out var parent ) )
			{
				parent.Children.Add( worktype );
			}
		}

		return new ObservableCollection<WorkTypeModel>( lookup.Values.Where( c => c.ParentId == null || c.ParentId == 0 ) );
	}

	protected override int GetId( WorkTypeModel item ) => item.WorktypeId;

	// Rearranging the tree by dragging (KAN-359)
	protected override bool SupportsMove => true;
	protected override int? GetParentId( WorkTypeModel item ) => item.ParentId;
	protected override void SetParentId( WorkTypeModel item, int? parentId ) => item.ParentId = parentId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.WorkType;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( WorkTypeModel item ) => item.WorktypeName ?? string.Empty;
	protected override void SetId( WorkTypeModel item, int id ) => item.WorktypeId = id;

	protected override WorkTypeModel CreateNewItem() => new()
	{
		WorktypeId = 0,
		ParentId = 0,
		WorktypeName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();

		BeforeTreeRebuild?.Invoke();
		WorkTypeTree.Clear();

		var tree = BuildTree( Items );
		foreach ( var root in tree )
			WorkTypeTree.Add( root );

		OnPropertyChanged( nameof( WorkTypeTree ) );
		AfterTreeRebuild?.Invoke();
	}

	/// <summary>A new work type under the selected one, typed in the tree itself (KAN-384).</summary>
	private void AddSubWorkType()
	{
		if ( SelectedItem is not { WorktypeId: > 0 } parent )
			return;

		AddNewItem( () => new WorkTypeModel { WorktypeId = 0, WorktypeName = string.Empty, ParentId = parent.WorktypeId } );
	}

	// KAN-384: a work type is only a name; added and renamed in the tree itself
	protected override bool UsesInlineEdit => true;
	/// <summary>The duplicate found when adding is shown again when the search hides it (CodeRabbit, PR #93).</summary>
	protected override bool IsShownBySearch( WorkTypeModel item ) => FilterRecords( item );
	protected override string? GetInlineName( WorkTypeModel item ) => item.WorktypeName;
	protected override void SetInlineName( WorkTypeModel item, string? name ) => item.WorktypeName = name ?? string.Empty;

	/// <summary>Names only have to differ under the same parent (WorkTypeService.NameExistsAsync).</summary>
	protected override bool InSameNameGroup( WorkTypeModel item, WorkTypeModel other ) =>
		( item.ParentId ?? 0 ) == ( other.ParentId ?? 0 );

	protected override void ShowNewItem( WorkTypeModel item )
	{
		if ( item.ParentId is > 0 && Items.FirstOrDefault( w => w.WorktypeId == item.ParentId ) is { } parent )
			parent.Children.Add( item );
		else
			WorkTypeTree.Add( item );
	}

	protected override void HideNewItem( WorkTypeModel item )
	{
		if ( item.ParentId is > 0 && Items.FirstOrDefault( w => w.WorktypeId == item.ParentId ) is { } parent )
			parent.Children.Remove( item );
		else
			WorkTypeTree.Remove( item );
	}

	#region Filtering
	public bool FilterRecords( object o )
	{
		if ( o is not WorkTypeModel worktype )
			return false;

		// A new work type being typed in the tree stays visible, whatever the search (KAN-384)
		if ( string.IsNullOrWhiteSpace( SearchText ) || worktype.WorktypeId == 0 )
			return true;

		if ( worktype.WorktypeName?
			.Contains( SearchText, StringComparison.OrdinalIgnoreCase ) == true )
			return true;

		return HasMatchingChild( worktype );
	}

	private bool HasMatchingChild( WorkTypeModel parent )
	{
		if ( parent.Children == null || parent.Children.Count == 0 )
			return false;

		foreach ( var child in parent.Children )
		{
			if ( child.WorktypeName?
				.Contains( SearchText, StringComparison.OrdinalIgnoreCase ) == true )
				return true;

			if ( HasMatchingChild( child ) )
				return true;
		}

		return false;
	}
	#endregion

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( WorkTypeModel c ) => new()
	{
		{ $"@{DBNames.WorkTypeFieldNameParentId}", c.ParentId == 0 ? null : c.ParentId },
		{ $"@{DBNames.WorkTypeFieldNameName}", c.WorktypeName?.Trim() }
	};

	private static Dictionary<string, object?> UpdateParameters( WorkTypeModel c ) => new()
	{
		{ $"@{DBNames.WorkTypeFieldNameId}", c.WorktypeId == 0 ? null : c.WorktypeId },
		{ $"@{DBNames.WorkTypeFieldNameParentId}", c.ParentId == 0 ? null : c.ParentId },
		{ $"@{DBNames.WorkTypeFieldNameName}", c.WorktypeName?.Trim() }
	};
}