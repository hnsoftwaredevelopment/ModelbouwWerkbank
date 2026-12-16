using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public partial class BrandPageViewModel : EntityPageViewModel<BrandModel>
{
	private readonly IBrandService _dataService;

	// SelectedBrand als type-safe alias
	public BrandModel? SelectedBrand
	{
		get => SelectedItem;
		set => SelectedItem = value;
	}

	// Commands
	public IRelayCommand AddBrandCommand => AddCommand;
	public IAsyncRelayCommand SaveBrandCommand => SaveCommand;
	public IRelayCommand DeleteBrandCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );

	private IRelayCommand? _clearSearchCommand;

	// Constructor
	public BrandPageViewModel(
		IBrandService dataService,
		IEntityValidator<BrandModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_dataService = dataService;

		ObserveBackgroundTask( ReloadAsync() );
	}

	// Override SelectedItem changed om DefaultBrand te zetten
	protected override void OnSelectedItemChanged( BrandModel? oldValue, BrandModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		if ( newValue == null )
			return;

		OnPropertyChanged( nameof( SelectedBrand ) );
		OnPropertyChanged( nameof( SelectedBrand.BrandName ) );
		OnPropertyChanged( nameof( SelectedBrand.BrandId ) );
	}

	// Properties voor UI binding
	public ObservableCollection<BrandModel> Brands => Items;
	public int TotalBrandCount => TotalItemCount;
	public int VisibleBrandCount
	{
		get => base.VisibleItemCount;
		set => base.VisibleItemCount = value;
	}

	// Filtering
	public bool FilterBrand( object obj )
	{
		if ( obj is not BrandModel brand )
			return false;

		// A new brand being typed in the list stays visible, whatever the search (KAN-384)
		if ( string.IsNullOrWhiteSpace( SearchText ) || brand.BrandId == 0 )
			return true;

		return brand.BrandName?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<BrandModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllBrandsAsync( cancellationToken );
	protected override Task<int> InsertAsync( BrandModel item, CancellationToken cancellationToken ) => _dataService.InsertNewBrandAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( BrandModel item, CancellationToken cancellationToken ) => _dataService.UpdateBrandAsync( CreateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( BrandModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		var result = AppMessageBox.Show(
			$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.BrandName}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
			$"{Lang.toolbarButtonActionDeleteMessageButtonText}",
			MessageBoxButton.YesNo,
			MessageBoxImage.Warning
		);

		if ( result != MessageBoxResult.Yes )
			return;
		try
		{
			await _dataService.DeleteBrandAsync( item.BrandId, cancellationToken );
		}
		catch ( EntityInUseException ex )
		{
			AppMessageBox.Show(
				ex.Message,
				Lang.generalMessageboxWarningTitle,
				MessageBoxButton.OK,
				MessageBoxImage.Information
			);
		}
	}

	protected override int GetId( BrandModel item ) => item.BrandId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.Brand;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( BrandModel item ) => item.BrandName ?? string.Empty;

	// KAN-384: a brand is only a name; added and renamed in the list
	protected override bool UsesInlineEdit => true;
	/// <summary>The duplicate found when adding is shown again when the search hides it (CodeRabbit, PR #93).</summary>
	protected override bool IsShownBySearch( BrandModel item ) => FilterBrand( item );
	protected override string? GetInlineName( BrandModel item ) => item.BrandName;
	protected override void SetInlineName( BrandModel item, string? name ) => item.BrandName = name ?? string.Empty;
	protected override void SetId( BrandModel item, int id ) => item.BrandId = id;

	protected override BrandModel CreateNewItem() => new()
	{
		BrandId = 0,
		BrandName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();
		OnPropertyChanged( nameof( TotalBrandCount ) );
	}

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( BrandModel c ) => new()
	{
		{ $"@{DBNames.BrandFieldNameId}", c.BrandId },
		{ $"@{DBNames.BrandFieldNameName}", c.BrandName?.Trim() }
	};
}