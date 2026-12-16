using CommunityToolkit.Mvvm.Input;

using Syncfusion.UI.Xaml.TreeGrid;
using Syncfusion.Windows.Shared;

namespace Modelbouwer.ViewModels;

public partial class CategoryPageViewModel : EntityPageViewModel<CategoryModel>
{
	private readonly ICategoryService _dataService;

	// Collections
	public ObservableCollection<CategoryModel> Categories { get; } = [ ];
	public ObservableCollection<CategoryModel> CategoryTree { get; } = [ ];

	/// <summary>Called around rebuilding the tree, so the view can keep the open branches (a save reloads the list).</summary>
	public Action? BeforeTreeRebuild { get; set; }
	public Action? AfterTreeRebuild { get; set; }

	// Commands
	public IRelayCommand AddCategoryCommand => AddCommand;
	public IAsyncRelayCommand SaveCategoryCommand => SaveCommand;
	public IRelayCommand DeleteCategoryCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );
	public IRelayCommand AddSubCategoryCommand { get; }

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
	public CategoryPageViewModel( ICategoryService dataService, IEntityValidator<CategoryModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_dataService = dataService;

		AddSubCategoryCommand = new RelayCommand( AddSubCategory, () => SelectedItem is { CategoryId: > 0 } );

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

	// Override SelectedItem changed om DefaultCategory te zetten
	protected override void OnSelectedItemChanged( CategoryModel? oldValue, CategoryModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		AddSubCategoryCommand.NotifyCanExecuteChanged();
	}

	public bool FilterCategory( object obj )
	{
		if ( obj is not CategoryModel category )
			return false;

		if ( string.IsNullOrWhiteSpace( base.SearchText ) )
			return true;

		return category.CategoryName?.Contains( base.SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<CategoryModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllCategorysAsync( cancellationToken );
	protected override Task<int> InsertAsync( CategoryModel item, CancellationToken cancellationToken ) => _dataService.InsertNewCategoryAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( CategoryModel item, CancellationToken cancellationToken ) => _dataService.UpdateCategoryAsync( UpdateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( CategoryModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		if ( !ConfirmDelete( $"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.CategoryName}' {Lang.toolbarButtonActionDeleteMessageQuestionCategorySuffix}" ) )
			return;

		try
		{
			await _dataService.DeleteCategoryAsync( item.CategoryId, cancellationToken );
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


	public ObservableCollection<CategoryModel> BuildTree( IEnumerable<CategoryModel> flatList )
	{
		var lookup = flatList.ToDictionary(c => c.CategoryId);

		// Make sure Children are not doubled
		foreach ( var c in lookup.Values )
			c.Children.Clear();

		foreach ( var category in lookup.Values )
		{
			if ( category.ParentId != null &&
				lookup.TryGetValue( category.ParentId.Value, out var parent ) )
			{
				parent.Children.Add( category );
			}
		}

		return new ObservableCollection<CategoryModel>( lookup.Values.Where( c => c.ParentId == null || c.ParentId == 0 ) );
	}

	protected override int GetId( CategoryModel item ) => item.CategoryId;

	// Rearranging the tree by dragging (KAN-359)
	protected override bool SupportsMove => true;
	protected override int? GetParentId( CategoryModel item ) => item.ParentId;
	protected override void SetParentId( CategoryModel item, int? parentId ) => item.ParentId = parentId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.Category;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( CategoryModel item ) => item.CategoryName ?? string.Empty;
	protected override void SetId( CategoryModel item, int id ) => item.CategoryId = id;

	protected override CategoryModel CreateNewItem() => new()
	{
		CategoryId = 0,
		ParentId = 0,
		CategoryName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();

		BeforeTreeRebuild?.Invoke();
		CategoryTree.Clear();

		var tree = BuildTree( Items );
		foreach ( var root in tree )
			CategoryTree.Add( root );

		OnPropertyChanged( nameof( CategoryTree ) );
		AfterTreeRebuild?.Invoke();
	}

	/// <summary>A new category under the selected one, typed in the tree itself (KAN-384).</summary>
	private void AddSubCategory()
	{
		if ( SelectedItem is not { CategoryId: > 0 } parent )
			return;

		AddNewItem( () => new CategoryModel { CategoryId = 0, CategoryName = string.Empty, ParentId = parent.CategoryId } );
	}

	// KAN-384: a category is only a name; added and renamed in the tree itself
	protected override bool UsesInlineEdit => true;
	/// <summary>The duplicate found when adding is shown again when the search hides it (CodeRabbit, PR #93).</summary>
	protected override bool IsShownBySearch( CategoryModel item ) => FilterRecords( item );
	protected override string? GetInlineName( CategoryModel item ) => item.CategoryName;
	protected override void SetInlineName( CategoryModel item, string? name ) => item.CategoryName = name ?? string.Empty;

	/// <summary>Names only have to differ under the same parent (CategoryService.NameExistsAsync).</summary>
	protected override bool InSameNameGroup( CategoryModel item, CategoryModel other ) =>
		( item.ParentId ?? 0 ) == ( other.ParentId ?? 0 );

	protected override void ShowNewItem( CategoryModel item )
	{
		if ( item.ParentId is > 0 && Items.FirstOrDefault( c => c.CategoryId == item.ParentId ) is { } parent )
			parent.Children.Add( item );
		else
			CategoryTree.Add( item );
	}

	protected override void HideNewItem( CategoryModel item )
	{
		if ( item.ParentId is > 0 && Items.FirstOrDefault( c => c.CategoryId == item.ParentId ) is { } parent )
			parent.Children.Remove( item );
		else
			CategoryTree.Remove( item );
	}

	#region Filtering
	public bool FilterRecords( object o )
	{
		if ( o is not CategoryModel category )
			return false;

		// A new category being typed in the tree stays visible, whatever the search (KAN-384)
		if ( string.IsNullOrWhiteSpace( SearchText ) || category.CategoryId == 0 )
			return true;

		if ( category.CategoryName?
			.Contains( SearchText, StringComparison.OrdinalIgnoreCase ) == true )
			return true;

		return HasMatchingChild( category );
	}

	private bool HasMatchingChild( CategoryModel parent )
	{
		if ( parent.Children == null || parent.Children.Count == 0 )
			return false;

		foreach ( var child in parent.Children )
		{
			if ( child.CategoryName?
				.Contains( SearchText, StringComparison.OrdinalIgnoreCase ) == true )
				return true;

			if ( HasMatchingChild( child ) )
				return true;
		}

		return false;
	}
	#endregion

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( CategoryModel c ) => new()
	{
		{ $"@{DBNames.CategoryFieldNameParentId}", c.ParentId == 0 ? null : c.ParentId },
		{ $"@{DBNames.CategoryFieldNameName}", c.CategoryName?.Trim() }
	};

	private static Dictionary<string, object?> UpdateParameters( CategoryModel c ) => new()
	{
		{ $"@{DBNames.CategoryFieldNameId}", c.CategoryId == 0 ? null : c.CategoryId },
		{ $"@{DBNames.CategoryFieldNameParentId}", c.ParentId == 0 ? null : c.ParentId },
		{ $"@{DBNames.CategoryFieldNameName}", c.CategoryName?.Trim() }
	};
}