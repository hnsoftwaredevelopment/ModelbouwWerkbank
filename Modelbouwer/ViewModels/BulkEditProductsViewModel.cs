using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

/// <summary>
/// The window to change several products at once (KAN-368). Each field has a "change" tick; only ticked fields are
/// changed. Choosing a value ticks its field, so a choice is never lost by forgetting the tick.
/// </summary>
public partial class BulkEditProductsViewModel : ObservableObject
{
	private readonly Func<CategoryModel?> _pickCategory;
	private readonly Func<StorageLocationModel?> _pickStorageLocation;

	public BulkEditProductsViewModel(
		int productCount,
		IEnumerable<BrandModel> brands,
		IEnumerable<UnitModel> units,
		Func<CategoryModel?> pickCategory,
		Func<StorageLocationModel?> pickStorageLocation )
	{
		ProductCount = productCount;
		Brands = [ .. brands ];
		Units = [ .. units ];
		_pickCategory = pickCategory;
		_pickStorageLocation = pickStorageLocation;
	}

	public int ProductCount { get; }
	public string Title => string.Format( CultureInfo.CurrentCulture, Lang.ProductBulkEditTitle, ProductCount );
	public string ApplyText => string.Format( CultureInfo.CurrentCulture, Lang.ProductBulkEditApply, ProductCount );

	public IReadOnlyList<BrandModel> Brands { get; }
	public IReadOnlyList<UnitModel> Units { get; }

	// ---- Category and storage location: chosen in the tree pickers ----

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( CategoryText ) )]
	private CategoryModel? _category;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( StorageLocationText ) )]
	private StorageLocationModel? _storageLocation;

	public string CategoryText => Category?.CategoryName ?? Lang.ProductBulkEditNoneChosen;
	public string StorageLocationText => StorageLocation?.StorageName ?? Lang.ProductBulkEditNoneChosen;

	[RelayCommand]
	private void PickCategory()
	{
		if ( _pickCategory() is { } category )
			Category = category;
	}

	[RelayCommand]
	private void PickStorageLocation()
	{
		if ( _pickStorageLocation() is { } location )
			StorageLocation = location;
	}

	// ---- The other values ----

	[ObservableProperty] private BrandModel? _brand;
	[ObservableProperty] private UnitModel? _unit;
	[ObservableProperty] private string _minimalStockText = string.Empty;
	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( Show ) )]
	[NotifyPropertyChangedFor( nameof( HideChosen ) )]
	private bool? _hide;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( NoProjectCosts ) )]
	[NotifyPropertyChangedFor( nameof( ProjectCostsChosen ) )]
	private bool? _projectCosts;

	/// <summary>The "show" choice of the pair Hide/Show; neither is chosen at first. Only a check counts; the other choice sets its own value.</summary>
	public bool Show
	{
		get => Hide == false;
		set { if ( value ) Hide = false; }
	}

	/// <summary>The "hide" choice: a plain yes/no for the radio button, which shows an empty choice as half selected.</summary>
	public bool HideChosen
	{
		get => Hide == true;
		set { if ( value ) Hide = true; }
	}

	/// <summary>The "counts" choice for project costs.</summary>
	public bool ProjectCostsChosen
	{
		get => ProjectCosts == true;
		set { if ( value ) ProjectCosts = true; }
	}

	/// <summary>The "does not count" choice of the pair for project costs.</summary>
	public bool NoProjectCosts
	{
		get => ProjectCosts == false;
		set { if ( value ) ProjectCosts = false; }
	}

	// ---- The "change" ticks ----

	[ObservableProperty] private bool _changeCategory;
	[ObservableProperty] private bool _changeStorageLocation;
	[ObservableProperty] private bool _changeBrand;
	[ObservableProperty] private bool _changeUnit;
	[ObservableProperty] private bool _changeMinimalStock;
	[ObservableProperty] private bool _changeHide;
	[ObservableProperty] private bool _changeProjectCosts;

	partial void OnCategoryChanged( CategoryModel? value ) => ChangeCategory = value != null;
	partial void OnStorageLocationChanged( StorageLocationModel? value ) => ChangeStorageLocation = value != null;
	partial void OnBrandChanged( BrandModel? value ) => ChangeBrand = value != null;
	partial void OnUnitChanged( UnitModel? value ) => ChangeUnit = value != null;
	partial void OnMinimalStockTextChanged( string value ) => ChangeMinimalStock = !string.IsNullOrWhiteSpace( value );
	partial void OnHideChanged( bool? value ) => ChangeHide = value != null;
	partial void OnProjectCostsChanged( bool? value ) => ChangeProjectCosts = value != null;

	/// <summary>Why the minimal stock cannot be used; empty when it is valid or not ticked.</summary>
	public string MinimalStockError =>
		ChangeMinimalStock && !TryParseMinimalStock( MinimalStockText, out _ ) ? Lang.ProductBulkEditMinimalStockInvalid : string.Empty;

	/// <summary>True when something is ticked and every ticked field has a valid value.</summary>
	public bool CanApply => BuildChanges() is { HasChanges: true };

	/// <summary>
	/// The changes for the ticked fields; null when a ticked field has no valid value (a category that is not chosen,
	/// a minimal stock that is not a number of zero or more).
	/// </summary>
	public ProductBulkChanges? BuildChanges()
	{
		if ( ChangeCategory && Category == null ) return null;
		if ( ChangeStorageLocation && StorageLocation == null ) return null;
		if ( ChangeBrand && Brand == null ) return null;
		if ( ChangeUnit && Unit == null ) return null;
		if ( ChangeHide && Hide == null ) return null;
		if ( ChangeProjectCosts && ProjectCosts == null ) return null;

		double minimal = 0;
		if ( ChangeMinimalStock && !TryParseMinimalStock( MinimalStockText, out minimal ) ) return null;

		return new ProductBulkChanges
		{
			CategoryId = ChangeCategory ? Category!.CategoryId : null,
			StorageId = ChangeStorageLocation ? StorageLocation!.StorageId : null,
			BrandId = ChangeBrand ? Brand!.BrandId : null,
			UnitId = ChangeUnit ? Unit!.UnitId : null,
			MinimalStock = ChangeMinimalStock ? minimal : null,
			Hide = ChangeHide ? Hide!.Value : null,
			ProjectCosts = ChangeProjectCosts ? ProjectCosts!.Value : null
		};
	}

	/// <summary>A minimal stock is a number of zero or more, in the notation of the region.</summary>
	internal static bool TryParseMinimalStock( string? text, out double value ) =>
		double.TryParse( text, NumberStyles.Number, CultureInfo.CurrentCulture, out value ) && value >= 0 && !double.IsInfinity( value );

	// Every change can change whether the window may be applied
	protected override void OnPropertyChanged( System.ComponentModel.PropertyChangedEventArgs e )
	{
		base.OnPropertyChanged( e );
		if ( e.PropertyName is not (nameof( CanApply ) or nameof( MinimalStockError )) )
		{
			base.OnPropertyChanged( new System.ComponentModel.PropertyChangedEventArgs( nameof( CanApply ) ) );
			base.OnPropertyChanged( new System.ComponentModel.PropertyChangedEventArgs( nameof( MinimalStockError ) ) );
		}
	}
}
