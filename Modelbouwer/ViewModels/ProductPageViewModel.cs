using System.ComponentModel;

using CommunityToolkit.Mvvm.Input;

using Microsoft.Win32;

using Modelbouwer.Model;

namespace Modelbouwer.ViewModels;

public partial class ProductPageViewModel : EntityPageViewModel<ProductModel>
{
	private readonly IProductService _dataService;
	private readonly IUnitService _unitService;
	private readonly IBrandService _brandService;
	private readonly ICategoryService _categoryService;
	private readonly IStorageLocationService _storageLocationService;
	private readonly ISupplierService _supplierService;
	private readonly IStockService _stockService;
	private int _stockHistoryVersion;

	#region Stock history tab (KAN-80)
	/// <summary>Newest first; the balance is the stock after each mutation.</summary>
	public ObservableCollection<StockHistoryItemModel> StockHistory { get; } = [ ];
	[ObservableProperty] private double _currentStock;
	[ObservableProperty] private bool _hasStockHistory;

	private async Task LoadStockHistoryAsync( ProductModel? product )
	{
		int version = ++_stockHistoryVersion;

		// The previous product's figures must not be shown as this product's while it loads.
		StockHistory.Clear();
		CurrentStock = 0d;
		HasStockHistory = false;

		List<StockHistoryItemModel> history = product == null || product.ProductId <= 0
			? [ ]
			: await _stockService.GetStockHistoryAsync( product.ProductId );

		// Another product may have been selected while this one loaded.
		if ( version != _stockHistoryVersion )
			return;

		StockHistory.Clear();
		for ( int i = history.Count - 1; i >= 0; i-- )
			StockHistory.Add( history [ i ] );

		CurrentStock = history.Count > 0 ? history [ ^1 ].Balance : 0d;
		HasStockHistory = history.Count > 0;
	}
	#endregion

	private int? _lastSelectedProductId;
	private void UpdateSelectedCategoryFromProduct()
	{
		if ( SelectedItem?.ProductCategoryId == null )
		{
			SelectedCategory = null;
			return;
		}

		SelectedCategory = AllCategories
			.FirstOrDefault( c => c.CategoryId == SelectedItem.ProductCategoryId );
	}

	/// <summary>
	/// Since suppliers is a nested part inside the productpage, it has to have
	/// its own "unsaved changes" tracking, otherwise when you change a
	/// supplier, it would mark the entire product as having unsaved changes,
	/// which is not ideal UX
	/// </summary>
	[ObservableProperty] private bool _hasUnsavedSupplierChanges;
	[ObservableProperty] private bool _isSavingSupplier;

	private void UpdateSelectedStorageLocationFromProduct()
	{
		if ( SelectedItem?.ProductStorageId == null )
		{
			SelectedStorageLocation = null;
			return;
		}

		SelectedStorageLocation = AllStorageLocations
			.FirstOrDefault( c => c.StorageId == SelectedItem.ProductStorageId );
	}

	private void HookSupplierPropertyChanged( ProductSupplierModel ps )
	{
		ps.PropertyChanged += ( s, e ) =>
		{
			// Only mark supplier changes, not product changes. The message shows when the selected supplier differs
			// from how it was selected or saved, so values the screen writes back unchanged (an empty field, a key
			// set by saving) leave it alone, and undoing an edit removes it again.
			if ( !IsSavingSupplier && ReferenceEquals( s, SelectedSupplier ) && IsUserEditableSupplierProperty( e.PropertyName ) )
				HasUnsavedSupplierChanges = SupplierState.Of( SelectedSupplier ) != _savedSupplierState;

			if ( e.PropertyName == nameof( ProductSupplierModel.SupplierId ) )
			{
				UpdateAvailableSuppliers();
			}
		};
	}

	/// <summary>The values of a supplier link a user edits; empty text and no text count as the same.</summary>
	private readonly record struct SupplierState( int SupplierId, string ProductNumber, string ProductName, double Price, string Url, bool DefaultSupplier )
	{
		public static SupplierState Of( ProductSupplierModel? s ) => s == null
			? default
			: new( s.SupplierId, s.ProductNumber ?? string.Empty, s.ProductName ?? string.Empty, s.Price, s.URL ?? string.Empty, s.DefaultSupplier ?? false );
	}

	/// <summary>The selected supplier as it was selected or last saved.</summary>
	private SupplierState _savedSupplierState;

	/// <summary>The supplier fields a user edits; ids, names and symbols follow from these or from saving.</summary>
	internal static bool IsUserEditableSupplierProperty( string? propertyName ) => propertyName is
		nameof( ProductSupplierModel.SupplierId ) or
		nameof( ProductSupplierModel.ProductNumber ) or
		nameof( ProductSupplierModel.ProductName ) or
		nameof( ProductSupplierModel.Price ) or
		nameof( ProductSupplierModel.URL ) or
		nameof( ProductSupplierModel.DefaultSupplier );

	// Constructor
	public ProductPageViewModel
		(
			IProductService dataService,
			IUnitService unitService,
			IBrandService brandService,
			ICategoryService categoryService,
			IStorageLocationService storageLocationService,
			ISupplierService supplierService,
			IStockService stockService,
			IEntityValidator<ProductModel> validator, IWhereUsedService? whereUsedService = null,
			IWebPageClient? webPageClient = null,
			IBrowserPageLoader? browserPageLoader = null ) : base( validator, whereUsedService )
	{
		_webPageClient = webPageClient;
		_browserPageLoader = browserPageLoader;
		_stockService = stockService;
		_dataService = dataService;
		_brandService = brandService;
		_unitService = unitService;
		_categoryService = categoryService ?? throw new ArgumentNullException( nameof( categoryService ) );
		_storageLocationService = storageLocationService ?? throw new ArgumentNullException( nameof( storageLocationService ) );
		_supplierService = supplierService;

		OpenCategoryPickerCommand = new AsyncRelayCommand( OpenCategoryPickerAsync );
		OpenStorageLocationPickerCommand = new AsyncRelayCommand( OpenStorageLocationPickerAsync );

		ObserveBackgroundTask( InitializeAsync() );
	}

	private async Task InitializeAsync()
	{
		await LoadComboBoxesContentAsync();

		var suppliersTask = _supplierService.GetAllSuppliersAsync();
		var productSuppliersTask = _supplierService.GetAllProductSuppliersAsync();

		await Task.WhenAll( suppliersTask, productSuppliersTask );
		ApplySuppliers( await suppliersTask );
		ApplyProductSuppliers( await productSuppliersTask );

		// Then load products (this will trigger OnSelectedItemChanged with populated combo boxes)
		await ReloadAsync();
	}
	#region Collections & Selected Items
	public ObservableCollection<BrandModel> ProductBrand { get; } = [ ];
	public ObservableCollection<UnitModel> ProductUnit { get; } = [ ];
	public ObservableCollection<CategoryModel> ProductCategory { get; private set; } = [ ];
	public ObservableCollection<StorageLocationModel> ProductStorageLocation { get; private set; } = [ ];
	public ObservableCollection<SupplierModel> Suppliers { get; } = [ ];
	public ObservableCollection<ProductSupplierModel> ProductSuppliers { get; set; } = [ ];
	public ObservableCollection<ProductSupplierModel> FilteredSuppliers { get; } = [ ];
	public ObservableCollection<SupplierModel> AvailableSuppliers { get; } = [ ];

	private ProductSupplierModel? _selectedSupplier;

	public ProductSupplierModel? SelectedSupplier
	{
		get => _selectedSupplier;
		set
		{
			if ( SetProperty( ref _selectedSupplier, value ) )
			{
				_savedSupplierState = SupplierState.Of( value );
				HasUnsavedSupplierChanges = false;

				OnPropertyChanged( nameof( SelectedSupplierSupplier ) );
				UpdateAvailableSuppliers();
				OpenWebsiteCommand.NotifyCanExecuteChanged();
			}
		}
	}

	public SupplierModel? SelectedSupplierSupplier
	{
		get
		{
			if ( SelectedSupplier == null )
				return null;

			return Suppliers.FirstOrDefault( s => s.Id == SelectedSupplier.SupplierId );
		}
		set
		{
			if ( SelectedSupplier != null && value != null )
			{
				if ( SelectedSupplier.SupplierId == value.Id )
					return;

				SelectedSupplier.SupplierId = value.Id;
				SelectedSupplier.SupplierName = value.Name;
				SelectedSupplier.CurrencyId = value.CurrencyId;

				OnPropertyChanged( nameof( SelectedSupplier ) );
				OnPropertyChanged( nameof( SelectedSupplierSupplier ) );
				UpdateAvailableSuppliers();
			}
		}
	}

	private void Supplier_PropertyChanged( object? sender, PropertyChangedEventArgs e )
	{
		if ( e.PropertyName == nameof( ProductSupplierModel.URL ) )
		{
			OpenWebsiteCommand.NotifyCanExecuteChanged();
		}
	}

	public List<CategoryModel> AllCategories
	{
		get;
		private set
		{
			if ( SetProperty( ref field, value ) )
			{
				// When categories change, remap selected category for the current product
				UpdateSelectedCategoryFromProduct();
			}
		}
	} = [ ];

	public List<StorageLocationModel> AllStorageLocations
	{
		get;
		private set
		{
			if ( SetProperty( ref field, value ) )
			{
				// When storage location change, remap selected storagelocation for the current product
				UpdateSelectedStorageLocationFromProduct();
			}
		}
	} = [ ];

	public IRelayCommand RotateCommand => _rotateCommand ??= new RelayCommand( RotateImage );
	public IRelayCommand AddImageCommand => _addImageCommand ??= new RelayCommand( AddImage );
	public IRelayCommand DeleteImageCommand => _deleteImageCommand ??= new RelayCommand( DeleteImage );

	private IRelayCommand? _rotateCommand;
	private IRelayCommand? _addImageCommand;
	private IRelayCommand? _deleteImageCommand;


	public CategoryModel? SelectedCategory
	{
		get;
		set
		{
			if ( SetProperty( ref field, value ) )
			{
				if ( SelectedItem != null )
				{
					SelectedItem?.ProductCategoryId = value?.CategoryId ?? 0;
				}
			}
		}
	}

	public StorageLocationModel? SelectedStorageLocation
	{
		get;
		set
		{
			if ( SetProperty( ref field, value ) )
			{
				if ( SelectedItem != null )
				{
					SelectedItem?.ProductStorageId = value?.StorageId ?? 0;
				}
			}
		}
	}
	#endregion

	#region Load Methods
	private async Task LoadComboBoxesContentAsync()
	{
		ProductBrand.Clear();
		ProductUnit.Clear();
		ProductCategory.Clear();
		ProductStorageLocation.Clear();

		var brandsTask = _brandService.GetAllBrandsAsync();
		var unitsTask = _unitService.GetAllUnitsAsync();
		var categoriesTask = _categoryService.GetAllCategorysAsync();
		var storageLocationsTask = _storageLocationService.GetAllStorageLocationsAsync();

		await Task.WhenAll( brandsTask, unitsTask, categoriesTask, storageLocationsTask );

		var brands = await brandsTask;
		foreach ( var brand in brands )
		{
			ProductBrand.Add( brand );
		}

		var units = await unitsTask;
		foreach ( var unit in units )
		{
			ProductUnit.Add( unit );
		}

		var categories = await categoriesTask;
		AllCategories = categories;
		foreach ( var category in categories )
		{
			ProductCategory.Add( category );
		}

		var storageLocations = await storageLocationsTask;
		AllStorageLocations = storageLocations;
		foreach ( var location in storageLocations )
		{
			ProductStorageLocation.Add( location );
		}


		// If a product is already selected, map its category now that AllCategories is available
		if ( SelectedItem != null )
		{
			UpdateSelectedCategoryFromProduct();
		}

		FillRelatedNames( Items );
	}

	/// <summary>The names of brand, category, unit and storage location for the extra list columns (KAN-307).</summary>
	internal void FillRelatedNames( IEnumerable<ProductModel> products )
	{
		foreach ( var product in products )
		{
			product.BrandName = ProductBrand.FirstOrDefault( b => b.BrandId == product.ProductBrandId )?.BrandName;
			product.CategoryName = AllCategories.FirstOrDefault( c => c.CategoryId == product.ProductCategoryId )?.CategoryName;
			product.UnitName = ProductUnit.FirstOrDefault( u => u.UnitId == product.ProductUnitId )?.UnitName;
			product.StorageName = AllStorageLocations.FirstOrDefault( s => s.StorageId == product.ProductStorageId )?.StorageName;
		}
	}

	private int _stockVersion;

	/// <summary>The latest loading of stock and amount in order; an export waits for it (PR #85 review).</summary>
	internal Task StockLoaded { get; private set; } = Task.CompletedTask;

	/// <summary>
	/// Waits until the stock of the products is there, so an export never writes 0 for stock that is still loading.
	/// False when it could not be loaded: then the export stops instead of writing wrong figures.
	/// </summary>
	public async Task<bool> WaitForStockAsync()
	{
		try
		{
			// A reload (bulk edit) can start a newer load while waiting: wait until the latest one is done
			Task loading;
			do
			{
				loading = StockLoaded;
				await loading;
			}
			while ( !ReferenceEquals( loading, StockLoaded ) );

			return true;
		}
		catch ( Exception ex ) when ( ex is not OutOfMemoryException )
		{
			ShowMessage( $"{Lang.ProductStockNotLoaded}: {ex.Message}", MessageBoxImage.Warning );
			return false;
		}
	}

	/// <summary>Stock and amount in order of every product, for the extra list columns and the export (PR #85 review).</summary>
	internal async Task FillStockAsync()
	{
		// Only the latest request is applied: an older answer that arrives later must not overwrite newer figures
		var version = ++_stockVersion;
		var stock = await _stockService.GetStockPerProductAsync( CancellationToken.None ) ?? [ ];
		if ( version != _stockVersion )
			return;

		foreach ( var product in Items.ToList() )
		{
			var (current, inOrder) = stock.GetValueOrDefault( product.ProductId );
			product.CurrentInventory = current;
			product.InOrder = inOrder;
		}
	}

	protected override bool IsDisplayOnly( string? propertyName ) =>
		propertyName != null && ProductModel.DisplayOnlyProperties.Contains( propertyName );

	/// <summary>The open product got another brand, category, unit or storage location: show its new name in the list.</summary>
	private void OnOpenProductChanged( object? sender, System.ComponentModel.PropertyChangedEventArgs e )
	{
		if ( sender is ProductModel product && e.PropertyName is nameof( ProductModel.ProductBrandId ) or nameof( ProductModel.ProductCategoryId )
			or nameof( ProductModel.ProductUnitId ) or nameof( ProductModel.ProductStorageId ) )
			FillRelatedNames( [ product ] );
	}
	#endregion

	#region SelectedProduct + Filter
	#endregion


	// Commands
	public IRelayCommand AddProductCommand => AddCommand;

	#region Product from URL (KAN-303)
	private readonly IWebPageClient? _webPageClient;

	/// <summary>Loads the page through the built-in browser when a shop refuses the plain request (KAN-304).</summary>
	private readonly IBrowserPageLoader? _browserPageLoader;

	/// <summary>The supplier link of a product taken over from a URL; saved right after the product is inserted.</summary>
	private ProductSupplierModel? _pendingSupplierLink;

	/// <summary>A link that could not be saved with its product; shown as unsaved, so Save under Suppliers tries again.</summary>
	private ProductSupplierModel? _unsavedSupplierLink;

	public IAsyncRelayCommand ProductFromUrlCommand => _productFromUrlCommand ??= new AsyncRelayCommand( ProductFromUrlAsync, () => _webPageClient != null );
	private IAsyncRelayCommand? _productFromUrlCommand;

	/// <summary>Shows the window; returns what the user takes over, or null. Replaced in tests.</summary>
	internal Func<ProductFromUrlViewModel, ProductFromUrlResult?> ShowProductFromUrl { get; set; } = viewModel =>
	{
		var window = new ProductFromUrlWindow( viewModel ) { Owner = Application.Current?.MainWindow };
		return window.ShowDialog() == true ? window.Result : null;
	};

	/// <summary>Shows a message after taking a product over. Replaced in tests.</summary>
	internal Action<string> ShowProductFromUrlMessage { get; set; } = message =>
		AppMessageBox.Show( message, Lang.ProductFromUrlWindowTitle, MessageBoxButton.OK, MessageBoxImage.Information );

	/// <summary>The ISO code of the user's currency (from the language setting), for the cost price rule.</summary>
	internal static string? UserCurrency()
	{
		try
		{
			return new RegionInfo( CultureInfo.CurrentCulture.Name ).ISOCurrencySymbol;
		}
		catch ( ArgumentException )
		{
			return null;
		}
	}

	private async Task ProductFromUrlAsync( CancellationToken cancellationToken )
	{
		if ( _webPageClient == null )
			return;

		// The proposal fills a new product; a new product the user is still working on is not overwritten.
		if ( Items.Any( p => p.ProductId == 0 ) )
		{
			ShowProductFromUrlMessage( Lang.ProductFromUrlUnsavedDraft );
			return;
		}

		var dialog = new ProductFromUrlViewModel( _webPageClient, ProductBrand, Suppliers, Items.Select( p => p.ProductCode ), UserCurrency(), _browserPageLoader );
		var result = ShowProductFromUrl( dialog );
		if ( result == null )
			return;

		await ApplyProductFromUrlAsync( result, cancellationToken );
	}

	/// <summary>
	/// Takes a product from a URL over as a new, unsaved product: brand and supplier are created when asked, the
	/// supplier link waits until the product is saved. The user completes category, unit and storage and saves.
	/// </summary>
	internal async Task ApplyProductFromUrlAsync( ProductFromUrlResult result, CancellationToken cancellationToken )
	{
		var brand = result.Brand;
		if ( brand == null && !string.IsNullOrWhiteSpace( result.NewBrandName ) )
		{
			var brandId = await _brandService.InsertNewBrandAsync(
				new Dictionary<string, object?> { { $"@{DBNames.BrandFieldNameName}", result.NewBrandName } }, cancellationToken );
			brand = new BrandModel { BrandId = brandId, BrandName = result.NewBrandName };
			ProductBrand.Add( brand );
		}

		var supplier = result.Supplier;
		if ( supplier == null && !string.IsNullOrWhiteSpace( result.NewSupplierName ) )
			supplier = await CreateSupplierAsync( result, cancellationToken );

		// The unit price is kept in the supplier's currency: a page price in another currency is not stored as such.
		var unitPrice = result.UnitPrice;
		string? priceNote = null;
		if ( unitPrice != null && supplier is { CurrencyId: > 0 } && !string.IsNullOrWhiteSpace( result.Currency ) )
		{
			var currencies = await _supplierService.GetAllCurrenciesAsync( cancellationToken ) ?? [];
			var supplierCurrency = currencies.FirstOrDefault( c => c.CurrencyId == supplier.CurrencyId )?.CurrencyCode;
			if ( !string.IsNullOrWhiteSpace( supplierCurrency ) && !string.Equals( supplierCurrency, result.Currency, StringComparison.OrdinalIgnoreCase ) )
			{
				unitPrice = null;
				priceNote = string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlUnitPriceOtherCurrency, result.Currency, supplierCurrency );
			}
		}

		AddCommand.Execute( null );
		if ( SelectedItem is not { ProductId: 0 } product )
			return;

		product.ProductCode = result.Code;
		product.ProductName = result.Name;
		product.ProductDimensions = result.Dimensions;
		product.ProductPrice = result.CostPrice ?? 0;
		product.ProductBrandId = brand?.BrandId ?? 0;
		product.ProductImage = result.Image;
		product.ProductImageRotationAngle = 0;
		product.ProductMemo = string.IsNullOrWhiteSpace( result.Description ) ? null : RtfText.FromPlainText( result.Description );
		SelectedBrand = brand;
		OnPropertyChanged( nameof( SelectedBrand ) );

		_pendingSupplierLink = null;
		if ( supplier != null )
		{
			var link = new ProductSupplierModel
			{
				ProductSupplierId = 0,
				ProductId = 0,
				SupplierId = supplier.Id,
				SupplierName = supplier.Name,
				CurrencyId = supplier.CurrencyId,
				ProductNumber = result.ArticleNumber ?? string.Empty,
				ProductName = result.SupplierDescription ?? result.Name,
				Price = unitPrice ?? 0,
				URL = result.Url,
				DefaultSupplier = true
			};
			ProductSuppliers.Add( link );
			FilteredSuppliers.Add( link );
			HookSupplierPropertyChanged( link );
			SelectedSupplier = link;
			_pendingSupplierLink = link;
			UpdateAvailableSuppliers();
			RaiseSupplierCounters();
		}

		HasUnsavedChanges = true;
		ShowProductFromUrlMessage( priceNote == null ? Lang.ProductFromUrlCompleteHint : $"{Lang.ProductFromUrlCompleteHint}\n\n{priceNote}" );
	}

	private async Task<SupplierModel> CreateSupplierAsync( ProductFromUrlResult result, CancellationToken cancellationToken )
	{
		var currencies = await _supplierService.GetAllCurrenciesAsync( cancellationToken ) ?? [];
		var currencyId = currencies.FirstOrDefault( c => string.Equals( c.CurrencyCode, result.Currency, StringComparison.OrdinalIgnoreCase ) )?.CurrencyId;
		// The shop's home page as the supplier's website, so the next product of this shop finds the supplier.
		var url = Uri.TryCreate( result.Url, UriKind.Absolute, out var page ) ? $"{page.Scheme}://{page.Host}/" : result.Url;

		var parameters = new Dictionary<string, object?>
		{
			{ $"@{DBNames.SupplierFieldNameId}", 0 },
			{ $"@{DBNames.SupplierFieldNameCode}", result.NewSupplierCode },
			{ $"@{DBNames.SupplierFieldNameName}", result.NewSupplierName },
			{ $"@{DBNames.SupplierFieldNameAddress1}", null },
			{ $"@{DBNames.SupplierFieldNameAddress2}", null },
			{ $"@{DBNames.SupplierFieldNameZip}", null },
			{ $"@{DBNames.SupplierFieldNameCity}", null },
			{ $"@{DBNames.SupplierFieldNameUrl}", url },
			{ $"@{DBNames.SupplierFieldNameShippingCosts}", 0d },
			{ $"@{DBNames.SupplierFieldNameMinShippingCosts}", 0d },
			{ $"@{DBNames.SupplierFieldNameOrderCosts}", 0d },
			{ $"@{DBNames.SupplierFieldNameMinOrderCosts}", 0d },
			{ $"@{DBNames.SupplierFieldNameCurrencyId}", currencyId },
			{ $"@{DBNames.SupplierFieldNameCountryId}", null },
			{ $"@{DBNames.SupplierFieldNameGeneralEmail}", null },
			{ $"@{DBNames.SupplierFieldNameGeneralPhone}", null },
			{ $"@{DBNames.SupplierFieldNameMemo}", null }
		};

		var id = await _supplierService.InsertNewSupplierAsync( parameters, cancellationToken );
		var supplier = new SupplierModel { Id = id, Code = result.NewSupplierCode, Name = result.NewSupplierName, Url = url, CurrencyId = currencyId ?? 0 };
		Suppliers.Add( supplier );
		UpdateAvailableSuppliers();
		return supplier;
	}

	/// <summary>Inserts the product and then the waiting supplier link of a product from a URL (KAN-303).</summary>
	private async Task<int> InsertProductAsync( ProductModel item, CancellationToken cancellationToken )
	{
		var id = await _dataService.InsertNewProductAsync( CreateParameters( item ), cancellationToken );
		_lastSelectedProductId = id;

		var link = _pendingSupplierLink;
		_pendingSupplierLink = null;
		if ( link == null || !ProductSuppliers.Contains( link ) )
			return id;

		// The product is in the database now: a failing link must not fail the save, or saving again would add the
		// product twice. The link stays on the screen, unsaved, so Save under Suppliers tries again.
		link.ProductId = id;
		try
		{
			link.ProductSupplierId = await _supplierService.UpsertProductSupplierAsync( link, cancellationToken );
			if ( ReferenceEquals( link, SelectedSupplier ) )
				_savedSupplierState = SupplierState.Of( link );
			HasUnsavedSupplierChanges = false;
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			_unsavedSupplierLink = link;
			ShowProductFromUrlMessage( string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlSupplierLinkFailed, ex.Message ) );
		}

		return id;
	}
	#endregion
	public IAsyncRelayCommand SaveProductCommand => SaveCommand;
	public IRelayCommand DeleteProductCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );
	private IRelayCommand? _clearSearchCommand;
	public IAsyncRelayCommand OpenCategoryPickerCommand { get; }
	public IAsyncRelayCommand OpenStorageLocationPickerCommand { get; }

	#region CRUD Contacts
	private IRelayCommand? _addSupplierCommand;
	public IRelayCommand AddSupplierCommand => _addSupplierCommand ??= new RelayCommand( AddSupplier );
	private IAsyncRelayCommand? _saveSupplierCommand;
	public IAsyncRelayCommand SaveSupplierCommand => _saveSupplierCommand ??= new AsyncRelayCommand( SaveSupplierAsync, CanSaveSupplier );
	private IRelayCommand? _deleteSupplierCommand;
	public IRelayCommand DeleteSupplierCommand => _deleteSupplierCommand ??= new RelayCommand( DeleteSupplier );

	partial void OnIsSavingSupplierChanged( bool value ) => SaveSupplierCommand.NotifyCanExecuteChanged();
	partial void OnHasUnsavedSupplierChangesChanged( bool value ) => SaveSupplierCommand.NotifyCanExecuteChanged();

	#region Relay command for going to the supplier website
	[RelayCommand( CanExecute = nameof( CanOpenWebsite ) )]
	private void OpenWebsite()
	{
		if ( string.IsNullOrWhiteSpace( SelectedSupplier?.URL ) )
			return;

		ProcessStartInfo startInfo = new()
		{
			FileName = SelectedSupplier.URL,
			UseShellExecute = true
		};

		Process.Start( startInfo );
	}

	private bool CanOpenWebsite()
	{
		return !string.IsNullOrWhiteSpace( SelectedSupplier?.URL );
	}
	#endregion


	private void AddSupplier()
	{
		if ( SelectedItem == null )
			return;

		var newSupplier = new ProductSupplierModel
		{
			ProductSupplierId = 0,
			SupplierId = 0,
			SupplierName = string.Empty,
			ProductId = SelectedItem.ProductId,
			ProductName = string.Empty,
			ProductNumber = string.Empty,
			CurrencyId = 0,
			CurrencySymbol = string.Empty,
			Price = 0,
			URL = string.Empty,
			DefaultSupplier = false
		};
		ProductSuppliers.Add( newSupplier );
		FilteredSuppliers.Add( newSupplier );

		HookSupplierPropertyChanged( newSupplier );

		// An empty new row is no change yet: the message appears once the user fills it in.
		SelectedSupplier = newSupplier;

		UpdateAvailableSuppliers();

		RaiseSupplierCounters();
	}

	private void DeleteSupplier()
	{
		if ( SelectedSupplier == null )
			return;

		if ( ReferenceEquals( SelectedSupplier, _unsavedSupplierLink ) )
			_unsavedSupplierLink = null;

		ProductSuppliers.Remove( SelectedSupplier );
		FilteredSuppliers.Remove( SelectedSupplier );

		UpdateAvailableSuppliers();

		HasUnsavedSupplierChanges = false;

		RaiseSupplierCounters();
	}

	private async Task SaveSupplierAsync()
	{
		if ( IsSavingSupplier )
			return;

		if ( SelectedItem == null || SelectedSupplier == null || SelectedSupplier.SupplierId <= 0 )
			return;

		IsSavingSupplier = true;
		try
		{
			SelectedSupplier.ProductId = SelectedItem.ProductId;
			SelectedSupplier.ProductName ??= string.Empty;
			SelectedSupplier.ProductNumber ??= string.Empty;
			SelectedSupplier.URL ??= string.Empty;

			var id = await _supplierService.UpsertProductSupplierAsync( SelectedSupplier );
			SelectedSupplier.ProductSupplierId = id;
			_savedSupplierState = SupplierState.Of( SelectedSupplier );
			HasUnsavedSupplierChanges = false;
			if ( ReferenceEquals( SelectedSupplier, _unsavedSupplierLink ) )
				_unsavedSupplierLink = null;

			RaiseSupplierCounters();
		}
		finally
		{
			IsSavingSupplier = false;
		}
	}

	private bool CanSaveSupplier() => HasUnsavedSupplierChanges && !IsSavingSupplier;

	private void UpdateFilteredSuppliers()
	{
		FilteredSuppliers.Clear();

		if ( SelectedItem == null )
		{
			RaiseSupplierCounters();
			return;
		}

		foreach ( var c in ProductSuppliers.Where( c => c.ProductId == SelectedItem.ProductId ) )
			FilteredSuppliers.Add( c );

		UpdateAvailableSuppliers();

		RaiseSupplierCounters();
	}

	private void RaiseSupplierCounters()
	{
		OnPropertyChanged( nameof( TotalSupplierCount ) );
	}

	private void UpdateAvailableSuppliers()
	{
		AvailableSuppliers.Clear();

		if ( SelectedItem == null )
		{
			foreach ( var supplier in Suppliers )
				AvailableSuppliers.Add( supplier );
			return;
		}

		var selectedSupplierId = SelectedSupplier?.SupplierId ?? 0;
		var unavailableSupplierIds = FilteredSuppliers
			.Where( ps => ps.SupplierId != 0 && ps.SupplierId != selectedSupplierId )
			.Select( ps => ps.SupplierId )
			.ToHashSet();

		foreach ( var supplier in Suppliers.Where( s => !unavailableSupplierIds.Contains( s.Id ) ) )
			AvailableSuppliers.Add( supplier );
	}

	public int TotalSupplierCount => FilteredSuppliers.Count;
	#endregion


	// Commands


	public Task OpenCategoryPickerAsync()
	{
		var vm = new CategoryPickerViewModel(_categoryService, SelectedCategory);

		var dlg = new CategoryPickerDialog(vm);
		bool? result = dlg.ShowDialog();

		if ( result == true && vm.SelectedCategory != null )
		{
			SelectedCategory = vm.SelectedCategory;
		}

		return Task.CompletedTask;
	}

	// -----------------------------
	// Bulk edit (KAN-368)
	// -----------------------------

	/// <summary>The products selected in the list (Ctrl/Shift-click); set by the view.</summary>
	public IReadOnlyList<ProductModel> BulkSelection
	{
		get => _bulkSelection;
		set
		{
			if ( SetProperty( ref _bulkSelection, value ?? [ ] ) )
			{
				OnPropertyChanged( nameof( BulkEditButtonText ) );
				BulkEditCommand.NotifyCanExecuteChanged();
			}
		}
	}
	private IReadOnlyList<ProductModel> _bulkSelection = [ ];

	/// <summary>"Bulk bewerken (3)": the text of the button, with the number of selected products.</summary>
	public string BulkEditButtonText => BulkSelectedIds().Count > 1
		? $"{Lang.ProductBulkEditButton} ({BulkSelectedIds().Count})"
		: Lang.ProductBulkEditButton;

	public IAsyncRelayCommand BulkEditCommand => _bulkEditCommand ??= new AsyncRelayCommand( BulkEditAsync, () => BulkSelectedIds().Count > 1 && !IsSaving );
	private IAsyncRelayCommand? _bulkEditCommand;

	/// <summary>Shows the bulk edit window; true when it is applied. Replaced in tests.</summary>
	internal Func<BulkEditProductsViewModel, bool> ShowBulkEditDialog { get; set; } = viewModel =>
	{
		var dialog = new BulkEditProductsDialog( viewModel ) { Owner = Application.Current?.MainWindow };
		return dialog.ShowDialog() == true;
	};

	/// <summary>The saved products in the selection (a new, unsaved product has no id yet).</summary>
	private List<int> BulkSelectedIds() =>
		BulkSelection.Where( p => p.ProductId > 0 ).Select( p => p.ProductId ).Distinct().ToList();

	private async Task BulkEditAsync()
	{
		var ids = BulkSelectedIds();
		if ( ids.Count < 2 )
			return;

		// The open product and its supplier line would be overwritten by the reload after the bulk change
		// (supplier changes: PR #84 review)
		if ( HasUnsavedChanges || HasUnsavedSupplierChanges )
		{
			ShowMessage( Lang.ProductBulkEditSaveFirst, MessageBoxImage.Warning );
			return;
		}

		var editor = new BulkEditProductsViewModel( ids.Count, ProductBrand, ProductUnit, PickCategoryForBulk, PickStorageLocationForBulk );
		if ( !ShowBulkEditDialog( editor ) || editor.BuildChanges() is not { HasChanges: true } changes )
			return;

		IsSaving = true;
		try
		{
			await _dataService.UpdateProductsAsync( ids, changes );
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			ShowMessage( $"{Lang.ProductBulkEditFailed}: {ex.Message}", MessageBoxImage.Error );
			return;
		}
		finally
		{
			IsSaving = false;
			BulkEditCommand.NotifyCanExecuteChanged();
		}

		// Show the new values: reload, and keep the product that was open
		var openId = SelectedItem?.ProductId;
		try
		{
			await ReloadAsync();
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			// The changes are saved; only the list still shows the old values (PR #84 review)
			ShowMessage( $"{Lang.ProductBulkEditReloadFailed}: {ex.Message}", MessageBoxImage.Warning );
			return;
		}

		if ( openId != null && Items.FirstOrDefault( p => p.ProductId == openId ) is { } open )
			SelectedItem = open;

		ShowMessage( string.Format( CultureInfo.CurrentCulture, Lang.ProductBulkEditDone, ids.Count ), MessageBoxImage.Information );
	}

	private static Window? ActiveWindow() =>
		Application.Current?.Windows.OfType<Window>().FirstOrDefault( w => w.IsActive ) ?? Application.Current?.MainWindow;

	private CategoryModel? PickCategoryForBulk()
	{
		var vm = new CategoryPickerViewModel( _categoryService, null );
		var dialog = new CategoryPickerDialog( vm ) { Owner = ActiveWindow() };
		return dialog.ShowDialog() == true ? vm.SelectedCategory : null;
	}

	private StorageLocationModel? PickStorageLocationForBulk()
	{
		var vm = new StorageLocationPickerViewModel( _storageLocationService, null );
		var dialog = new StorageLocationPickerDialog( vm ) { Owner = ActiveWindow() };
		return dialog.ShowDialog() == true ? vm.SelectedStorageLocation : null;
	}

	public Task OpenStorageLocationPickerAsync()
	{
		var vm = new StorageLocationPickerViewModel(_storageLocationService, SelectedStorageLocation);

		var dlg = new StorageLocationPickerDialog(vm);
		bool? result = dlg.ShowDialog();

		if ( result == true && vm.SelectedStorageLocation != null )
		{
			SelectedStorageLocation = vm.SelectedStorageLocation;
		}

		return Task.CompletedTask;
	}

	// Override SelectedItem changed om DefaultProduct te zetten
	protected override void OnSelectedItemChanged( ProductModel? oldValue, ProductModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		if ( oldValue != null )
			oldValue.PropertyChanged -= OnOpenProductChanged;
		if ( newValue != null )
			newValue.PropertyChanged += OnOpenProductChanged;

		HasUnsavedSupplierChanges = false;

		SelectedCategory = ProductCategory.FirstOrDefault( c => c.CategoryId == newValue?.ProductCategoryId );
		SelectedStorageLocation = ProductStorageLocation.FirstOrDefault( c => c.StorageId == newValue?.ProductStorageId );

		UpdateFilteredSuppliers();

		if ( _unsavedSupplierLink is { } unsaved && newValue != null && unsaved.ProductId == newValue.ProductId && FilteredSuppliers.Contains( unsaved ) )
		{
			SelectedSupplier = unsaved;
			HasUnsavedSupplierChanges = true;
		}

		ObserveBackgroundTask( LoadStockHistoryAsync( newValue ) );
	}


	// Properties voor UI binding
	public ObservableCollection<ProductModel> Products => Items;
	public int TotalProductCount => TotalItemCount;

	public int VisibleProductCount
	{
		get => base.VisibleItemCount;
		set => base.VisibleItemCount = value;
	}

	// Filtering
	public bool FilterProduct( object obj )
	{
		if ( obj is not ProductModel Product )
			return false;

		if ( string.IsNullOrWhiteSpace( SearchText ) )
			return true;

		return Product.Name?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<ProductModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllProductsAsync( cancellationToken );
	protected override Task<int> InsertAsync( ProductModel item, CancellationToken cancellationToken ) => InsertProductAsync( item, cancellationToken );
	protected override Task UpdateAsync( ProductModel item, CancellationToken cancellationToken )
	{
		if ( SelectedItem == null )
			return Task.CompletedTask;

		_lastSelectedProductId = SelectedItem.ProductId;

		return _dataService.UpdateProductAsync( CreateParameters( SelectedItem ), cancellationToken );
	}
	protected override async Task DeleteAsync( ProductModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		var result = AppMessageBox.Show(
			$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.Name}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
			$"{Lang.toolbarButtonActionDeleteMessageButtonText}",
			MessageBoxButton.YesNo,
			MessageBoxImage.Warning
		);

		if ( result != MessageBoxResult.Yes )
			return;
		try
		{
			await _dataService.DeleteProductAsync( item.ProductId, cancellationToken );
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

	protected override int GetId( ProductModel item ) => item.ProductId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.Product;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( ProductModel item ) => item.ProductName ?? string.Empty;
	protected override void SetId( ProductModel item, int id ) => item.ProductId = id;

	protected override ProductModel CreateNewItem() => new()
	{
		ProductId = 0,
		ProductName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();
		FillRelatedNames( Items );
		StockLoaded = FillStockAsync();
		ObserveBackgroundTask( StockLoaded );

		OnPropertyChanged( nameof( TotalProductCount ) );
		OnPropertyChanged( nameof( TotalSupplierCount ) );

		if ( _lastSelectedProductId.HasValue )
		{
			var match = Products.FirstOrDefault( p => p.ProductId == _lastSelectedProductId.Value );

			if ( match != null )
			{
				SelectedItem = match;
				return;
			}

			_lastSelectedProductId = null;
		}

		// Default Product selection (Highest Id)
		SelectProductWithHighestId();
	}

	private void SelectProductWithHighestId()
	{
		if ( Products.Count == 0 )
		{
			SelectedItem = null;
			return;
		}

		// Select the first product in the list by default (better UX than selecting the last/highest id)
		SelectedItem = Products.First();
	}

	private void RotateImage()
	{
		if ( SelectedItem == null )
			return;

		SelectedItem.ProductImageRotationAngle = ( SelectedItem.ProductImageRotationAngle + 90 ) % 360;
		Debug.WriteLine( SelectedItem.ProductImageRotationAngle );
	}

	private void AddImage()
	{

		if ( SelectedItem == null )
			return;

		var dialog = new OpenFileDialog
		{
			Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp",
			Title = "Select image"
		};

		if ( dialog.ShowDialog() != true )
			return;

		SelectedItem.ProductImage = File.ReadAllBytes( dialog.FileName );
		SelectedItem.ProductImageRotationAngle = 0;
	}

	private void DeleteImage()
	{
		if ( SelectedItem == null )
			return;

		SelectedItem.ProductImage = null;
		SelectedItem.ProductImageRotationAngle = 0;
	}

	private void ApplySuppliers( IEnumerable<SupplierModel> allSuppliers )
	{
		Suppliers.Clear();
		foreach ( var c in allSuppliers )
			Suppliers.Add( c );
		UpdateAvailableSuppliers();
	}

	private void ApplyProductSuppliers( IEnumerable<ProductSupplierModel> allProductSuppliers )
	{
		ProductSuppliers.Clear();
		foreach ( var c in allProductSuppliers )
		{
			ProductSuppliers.Add( c );
			HookSupplierPropertyChanged( c );
		}

		UpdateFilteredSuppliers();
	}

	private int _totalProductSupplierCount;

	public int TotalProductSupplierCount
	{
		get => _totalProductSupplierCount;
		set
		{
			_totalProductSupplierCount = value;
			OnPropertyChanged();
		}
	}

	public BrandModel? SelectedBrand { get; set; }
	public UnitModel? SelectedUnit { get; set; }


	/// <summary>
	/// Not chosen (0) is stored as empty (NULL): 0 is no row in brand, category, storage or unit, so the foreign key refused
	/// the product and the app stopped (KAN-321).
	/// </summary>
	internal static object? IdOrNull( int? id ) => id is > 0 ? id : null;

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( ProductModel c ) => new()
	{
		{ $"@{DBNames.ProductFieldNameId}", c.ProductId },
		{ $"@{DBNames.ProductFieldNameBrandId}", IdOrNull( c.ProductBrandId ) },
		{ $"@{DBNames.ProductFieldNameCategoryId}", IdOrNull( c.ProductCategoryId ) },
		{ $"@{DBNames.ProductFieldNameCode}", c.ProductCode },
		{ $"@{DBNames.ProductFieldNameDimensions}", c.ProductDimensions },
		{ $"@{DBNames.ProductFieldNameHide}", c.ProductHide },
		{ $"@{DBNames.ProductFieldNameImage}", c.ProductImage },
		{ $"@{DBNames.ProductFieldNameImageRotationAngle}", c.ProductImageRotationAngle },
		{ $"@{DBNames.ProductFieldNameMemo}", c.ProductMemo },
		{ $"@{DBNames.ProductFieldNameMinimalStock}", c.ProductMinimalStock },
		{ $"@{DBNames.ProductFieldNameName}" , c.ProductName },
		{ $"@{DBNames.ProductFieldNamePrice}", c.ProductPrice },
		{ $"@{DBNames.ProductFieldNameProjectCosts}", c.ProductProjectCosts },
		{ $"@{DBNames.ProductFieldNameStandardOrderQuantity}", c.ProductStandardQuantity },
		{ $"@{DBNames.ProductFieldNameStorageId}", IdOrNull( c.ProductStorageId ) },
		{ $"@{DBNames.ProductFieldNameUnitId}", IdOrNull( c.ProductUnitId ) }
	};

}