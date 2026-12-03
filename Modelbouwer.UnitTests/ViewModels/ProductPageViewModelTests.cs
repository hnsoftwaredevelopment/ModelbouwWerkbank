namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public class ProductPageViewModelTests
{
	private Mock<IProductService> _mockProductService = null!;
	private Mock<IUnitService> _mockUnitService = null!;
	private Mock<IBrandService> _mockBrandService = null!;
	private Mock<ICategoryService> _mockCategoryService = null!;
	private Mock<IEntityValidator<ProductModel>> _mockValidator = null!;
	private ProductPageViewModel _viewModel = null!;
	private Mock<IStorageLocationService> _mockStorageLocationService = null!;
	private Mock<ISupplierService> _mockSupplierService = null!;
	private Mock<IStockService> _mockStockService = null!;

	[TestInitialize]
	public void Setup()
	{
		_mockProductService = new Mock<IProductService>();
		_mockUnitService = new Mock<IUnitService>();
		_mockBrandService = new Mock<IBrandService>();
		_mockCategoryService = new Mock<ICategoryService>();
		_mockStorageLocationService = new Mock<IStorageLocationService>();
		_mockSupplierService = new Mock<ISupplierService>();
		_mockValidator = new Mock<IEntityValidator<ProductModel>>();
		_mockStockService = new Mock<IStockService>();
		_mockStockService.Setup( s => s.GetStockHistoryAsync( It.IsAny<int>() ) ).ReturnsAsync( new List<StockHistoryItemModel>() );

		// Setup default returns for async methods
		_mockProductService.Setup( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( new List<ProductModel>() );
		_mockUnitService.Setup( s => s.GetAllUnitsAsync() ).ReturnsAsync( new List<UnitModel>() );
		_mockBrandService.Setup( s => s.GetAllBrandsAsync() ).ReturnsAsync( new List<BrandModel>() );
		_mockCategoryService.Setup( s => s.GetAllCategorysAsync() ).ReturnsAsync( new List<CategoryModel>() );
		_mockStorageLocationService.Setup( s => s.GetAllStorageLocationsAsync() ).ReturnsAsync( new List<StorageLocationModel>() );
		_mockSupplierService.Setup( s => s.GetAllSuppliersAsync() ).ReturnsAsync( new List<SupplierModel>() );
		_mockSupplierService.Setup( s => s.GetAllProductSuppliersAsync() ).ReturnsAsync( new List<Modelbouwer.Model.ProductSupplierModel>() );

		_viewModel = new ProductPageViewModel(
			_mockProductService.Object,
			_mockUnitService.Object,
			_mockBrandService.Object,
			_mockCategoryService.Object,
			_mockStorageLocationService.Object,
			_mockSupplierService.Object,
			_mockStockService.Object,
			_mockValidator.Object );
	}

	[TestMethod]
	public void Constructor_InitializesCollections()
	{
		// Assert
		Assert.IsNotNull( _viewModel.ProductBrand );
		Assert.IsNotNull( _viewModel.ProductUnit );
		Assert.IsNotNull( _viewModel.ProductCategory );
		Assert.IsNotNull( _viewModel.Products );
	}

	[TestMethod]
	public async Task SelectingProduct_LoadsStockHistoryNewestFirstWithCurrentStock()
	{
		_mockStockService.Setup( s => s.GetStockHistoryAsync( 5 ) ).ReturnsAsync( new List<StockHistoryItemModel>
		{
			new() { Date = new DateTime( 2026, 3, 1 ), KindText = "Correctie", Balance = 4 },
			new() { Date = new DateTime( 2026, 3, 5 ), KindText = "Ontvangst", Balance = 10 },
			new() { Date = new DateTime( 2026, 3, 9 ), KindText = "Verbruik", Balance = 8 }
		} );

		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };

		for ( int i = 0; i < 40 && _viewModel.StockHistory.Count < 3; i++ )
			await Task.Delay( 25 );
		CollectionAssert.AreEqual( new[] { "Verbruik", "Ontvangst", "Correctie" }, _viewModel.StockHistory.Select( item => item.KindText ).ToArray() );
		Assert.AreEqual( 8d, _viewModel.CurrentStock );
		Assert.IsTrue( _viewModel.HasStockHistory );
	}

	[TestMethod]
	public async Task SelectingProduct_WithoutMovements_ReplacesThePreviousHistoryWithAnEmptyOne()
	{
		_mockStockService.Setup( s => s.GetStockHistoryAsync( 5 ) ).ReturnsAsync( new List<StockHistoryItemModel>
		{
			new() { Date = new DateTime( 2026, 3, 1 ), KindText = "Correctie", Balance = 4 }
		} );
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };
		for ( int i = 0; i < 40 && !_viewModel.HasStockHistory; i++ )
			await Task.Delay( 25 );
		Assert.AreEqual( 4d, _viewModel.CurrentStock );

		_viewModel.SelectedItem = new ProductModel { ProductId = 8, ProductName = "Brass rod" };
		for ( int i = 0; i < 40 && _viewModel.HasStockHistory; i++ )
			await Task.Delay( 25 );

		_mockStockService.Verify( s => s.GetStockHistoryAsync( 8 ), Times.Once );
		Assert.AreEqual( 0, _viewModel.StockHistory.Count );
		Assert.AreEqual( 0d, _viewModel.CurrentStock );
		Assert.IsFalse( _viewModel.HasStockHistory );
	}

	[TestMethod]
	public void SelectingProduct_ClearsThePreviousHistoryBeforeTheNewOneArrives()
	{
		var pending = new TaskCompletionSource<List<StockHistoryItemModel>>();
		_mockStockService.Setup( s => s.GetStockHistoryAsync( 5 ) ).ReturnsAsync( new List<StockHistoryItemModel>
		{
			new() { Date = new DateTime( 2026, 3, 1 ), KindText = "Correctie", Balance = 10 }
		} );
		_mockStockService.Setup( s => s.GetStockHistoryAsync( 8 ) ).Returns( pending.Task );
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };
		Assert.AreEqual( 10d, _viewModel.CurrentStock );

		_viewModel.SelectedItem = new ProductModel { ProductId = 8, ProductName = "Brass rod" };

		Assert.AreEqual( 0, _viewModel.StockHistory.Count, "Stock of product 5 is not shown as stock of product 8." );
		Assert.AreEqual( 0d, _viewModel.CurrentStock );
		Assert.IsFalse( _viewModel.HasStockHistory );
	}

	[TestMethod]
	public async Task Constructor_WhenBrandLoadFails_StoresAsyncError()
	{
		var expected = new InvalidOperationException( "Unable to load brands." );
		var brandService = new Mock<IBrandService>();
		brandService
			.Setup( service => service.GetAllBrandsAsync() )
			.Returns( Task.FromException<List<BrandModel>>( expected ) );

		var viewModel = CreateViewModel( brandService: brandService.Object );

		await WaitUntilAsync( () => ReferenceEquals( expected, viewModel.LastAsyncError ) );
		Assert.AreSame( expected, viewModel.LastAsyncError );
	}

	[TestMethod]
	public async Task Constructor_WhenProductSupplierLoadFails_StoresAsyncError()
	{
		var expected = new InvalidOperationException( "Unable to load product suppliers." );
		var supplierService = new Mock<ISupplierService>();
		supplierService.Setup( service => service.GetAllSuppliersAsync() ).ReturnsAsync( [ ] );
		supplierService
			.Setup( service => service.GetAllProductSuppliersAsync() )
			.Returns( Task.FromException<List<Modelbouwer.Model.ProductSupplierModel>>( expected ) );

		var viewModel = CreateViewModel( supplierService: supplierService.Object );

		await WaitUntilAsync( () => ReferenceEquals( expected, viewModel.LastAsyncError ) );
		Assert.AreSame( expected, viewModel.LastAsyncError );
	}

	[TestMethod]
	public async Task Constructor_WhenProductLoadFails_StoresAsyncError()
	{
		var expected = new InvalidOperationException( "Unable to load products." );
		var productService = new Mock<IProductService>();
		productService
			.Setup( service => service.GetAllProductsAsync( It.IsAny<CancellationToken>() ) )
			.Returns( Task.FromException<List<ProductModel>>( expected ) );

		var viewModel = CreateViewModel( productService: productService.Object );

		await WaitUntilAsync( () => ReferenceEquals( expected, viewModel.LastAsyncError ) );
		Assert.AreSame( expected, viewModel.LastAsyncError );
	}

	[TestMethod]
	public void Products_ReturnsItemsCollection()
	{
		// Assert
		Assert.AreSame( _viewModel.Items, _viewModel.Products );
	}

	[TestMethod]
	public void TotalProductCount_ReturnsTotalItemCount()
	{
		// Arrange
		_viewModel.Items.Add( new ProductModel { ProductId = 1 } );
		_viewModel.Items.Add( new ProductModel { ProductId = 2 } );

		// Act
		var count = _viewModel.TotalProductCount;

		// Assert
		Assert.AreEqual( 2, count );
	}

	[TestMethod]
	public void SelectedBrand_CanBeSetAndRetrieved()
	{
		// Arrange
		var brand = new BrandModel { BrandId = 5, BrandName = "Test Brand" };

		// Act
		_viewModel.SelectedBrand = brand;

		// Assert
		Assert.AreEqual( brand, _viewModel.SelectedBrand );
	}

	[TestMethod]
	public void SelectedUnit_CanBeSetAndRetrieved()
	{
		// Arrange
		var unit = new UnitModel { UnitId = 3, UnitName = "Test Unit" };

		// Act
		_viewModel.SelectedUnit = unit;

		// Assert
		Assert.AreEqual( unit, _viewModel.SelectedUnit );
	}

	[TestMethod]
	public void SelectedCategory_UpdatesProductCategoryId()
	{
		// Arrange
		var product = new ProductModel { ProductId = 1 };
		var category = new CategoryModel { CategoryId = 7, CategoryName = "Test Category" };
		_viewModel.SelectedItem = product;

		// Act
		_viewModel.SelectedCategory = category;

		// Assert
		Assert.AreEqual( 7, product.ProductCategoryId );
	}

	[TestMethod]
	public void FilterProduct_WithEmptySearchText_ReturnsTrue()
	{
		// Arrange
		var product = new ProductModel { ProductName = "Test Product" };
		_viewModel.SearchText = "";

		// Act
		var result = _viewModel.FilterProduct(product);

		// Assert
		Assert.IsTrue( result );
	}

	[TestMethod]
	public void FilterProduct_WithMatchingSearchText_ReturnsTrue()
	{
		// Arrange
		var product = new ProductModel { ProductName = "Test Product" };
		_viewModel.SearchText = "Test";

		// Act
		var result = _viewModel.FilterProduct(product);

		// Assert
		Assert.IsTrue( result );
	}

	[TestMethod]
	public void FilterProduct_WithNonMatchingSearchText_ReturnsFalse()
	{
		// Arrange
		var product = new ProductModel { ProductName = "Test Product" };
		_viewModel.SearchText = "XYZ";

		// Act
		var result = _viewModel.FilterProduct(product);

		// Assert
		Assert.IsFalse( result );
	}

	[TestMethod]
	public void FilterProduct_IsCaseInsensitive()
	{
		// Arrange
		var product = new ProductModel { ProductName = "Test Product" };
		_viewModel.SearchText = "test";

		// Act
		var result = _viewModel.FilterProduct(product);

		// Assert
		Assert.IsTrue( result );
	}

	[TestMethod]
	public void FilterProduct_WithNullProductName_ReturnsFalse()
	{
		// Arrange
		var product = new ProductModel { ProductName = null };
		_viewModel.SearchText = "Test";

		// Act
		var result = _viewModel.FilterProduct(product);

		// Assert
		Assert.IsFalse( result );
	}

	[TestMethod]
	public void FilterProduct_WithNonProductObject_ReturnsFalse()
	{
		// Arrange
		var notAProduct = new object();
		_viewModel.SearchText = "Test";

		// Act
		var result = _viewModel.FilterProduct(notAProduct);

		// Assert
		Assert.IsFalse( result );
	}

	[TestMethod]
	public void GetId_ReturnsProductId()
	{
		// Arrange
		var product = new ProductModel { ProductId = 42 };

		// Act
		var id = _viewModel.GetType()
			.GetMethod("GetId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
			?.Invoke(_viewModel, new object[] { product });

		// Assert
		Assert.AreEqual( 42, id );
	}

	[TestMethod]
	public void SetId_SetsProductId()
	{
		// Arrange
		var product = new ProductModel { ProductId = 0 };

		// Act
		_viewModel.GetType()
			.GetMethod( "SetId", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance )
			?.Invoke( _viewModel, new object [ ] { product, 99 } );

		// Assert
		Assert.AreEqual( 99, product.ProductId );
	}

	[TestMethod]
	public void CreateNewItem_ReturnsProductWithDefaultValues()
	{
		// Act
		var method = _viewModel.GetType()
			.GetMethod("CreateNewItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var product = method?.Invoke(_viewModel, null) as ProductModel;

		// Assert
		Assert.IsNotNull( product );
		Assert.AreEqual( 0, product.ProductId );
		Assert.AreEqual( string.Empty, product.ProductName );
	}

	[TestMethod]
	public async Task LoadItemsAsync_CallsGetAllProductsAsync()
	{
		// Arrange
		var products = new List<ProductModel>
		{
			new ProductModel { ProductId = 1, ProductName = "Product 1" }
		};
		_mockProductService.Setup( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( products );

		// Act
		var method = _viewModel.GetType()
			.GetMethod("LoadItemsAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var task = method?.Invoke(_viewModel, new object[] { CancellationToken.None }) as Task<List<ProductModel>>;
		var result = await task!;

		// Assert
		Assert.IsNotNull( result );
		Assert.AreEqual( 1, result.Count );
		_mockProductService.Verify( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ), Times.AtLeastOnce );
	}

	[TestMethod]
	public async Task InsertAsync_CallsInsertNewProductAsync()
	{
		// Arrange
		var product = new ProductModel { ProductId = 0, ProductName = "New Product" };
		_mockProductService.Setup( s => s.InsertNewProductAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( 123 );

		// Act
		var method = _viewModel.GetType()
			.GetMethod("InsertAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var task = method?.Invoke(_viewModel, new object[] { product, CancellationToken.None }) as Task<int>;
		var result = await task!;

		// Assert
		Assert.AreEqual( 123, result );
		_mockProductService.Verify( s => s.InsertNewProductAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Once );
	}

	[TestMethod]
	public void AddProductCommand_ReturnsAddCommand()
	{
		// Assert
		Assert.IsNotNull( _viewModel.AddProductCommand );
		Assert.AreSame( _viewModel.AddCommand, _viewModel.AddProductCommand );
	}

	[TestMethod]
	public void SaveProductCommand_ReturnsSaveCommand()
	{
		// Assert
		Assert.IsNotNull( _viewModel.SaveProductCommand );
		Assert.AreSame( _viewModel.SaveCommand, _viewModel.SaveProductCommand );
	}

	[TestMethod]
	public void DeleteProductCommand_ReturnsDeleteCommand()
	{
		// Assert
		Assert.IsNotNull( _viewModel.DeleteProductCommand );
		Assert.AreSame( _viewModel.DeleteCommand, _viewModel.DeleteProductCommand );
	}

	[TestMethod]
	public void VisibleProductCount_CanBeSetAndRetrieved()
	{
		// Act
		_viewModel.VisibleProductCount = 10;

		// Assert
		Assert.AreEqual( 10, _viewModel.VisibleProductCount );
	}

	[TestMethod]
	public void OnSelectedItemChanged_UpdatesSelectedCategoryAndStorageLocation()
	{
		// Arrange
		var category = new CategoryModel { CategoryId = 3, CategoryName = "Category 1" };
		var storageLocation = new StorageLocationModel { StorageId = 4, StorageName = "Shelf A" };

		_viewModel.ProductCategory.Add( category );
		_viewModel.ProductStorageLocation.Add( storageLocation );

		var product = new ProductModel
		{
			ProductId = 1,
			ProductCategoryId = 3,
			ProductStorageId = 4
		};

		// Act
		_viewModel.SelectedItem = product;

		// Assert
		Assert.AreEqual( category, _viewModel.SelectedCategory );
		Assert.AreEqual( storageLocation, _viewModel.SelectedStorageLocation );
	}

	[TestMethod]
	public void SearchText_PropertyChangedRaisesNotification()
	{
		// Arrange
		var propertyChanged = false;
		_viewModel.PropertyChanged += ( s, e ) =>
		{
			if ( e.PropertyName == nameof( _viewModel.SearchText ) )
				propertyChanged = true;
		};

		// Act
		_viewModel.SearchText = "Test";

		// Assert
		Assert.IsTrue( propertyChanged );
	}

	[TestMethod]
	public async Task UpdateAsync_PassesProductIdToProductService()
	{
		// Arrange
		var product = new ProductModel
		{
			ProductId = 42,
			ProductName = "Existing Product"
		};
		_viewModel.SelectedItem = product;

		Dictionary<string, object?>? capturedParameters = null;
		_mockProductService
			.Setup( s => s.UpdateProductAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.Callback<Dictionary<string, object?>, CancellationToken>( ( p, _ ) => capturedParameters = p )
			.Returns( Task.CompletedTask );

		// Act
		var method = _viewModel.GetType()
			.GetMethod( "UpdateAsync", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance );
		var task = method?.Invoke( _viewModel, new object[] { product, CancellationToken.None } ) as Task;
		await task!;

		// Assert
		Assert.IsNotNull( capturedParameters );
		Assert.IsTrue( capturedParameters.ContainsKey( $"@{DBNames.ProductFieldNameId}" ) );
		Assert.AreEqual( 42, capturedParameters [ $"@{DBNames.ProductFieldNameId}" ] );
	}

	[TestMethod]
	public void SelectedSupplierSupplier_UpdatesSupplierWithoutReplacingAvailableSuppliersCollection()
	{
		// Arrange
		var product = new ProductModel { ProductId = 10, ProductName = "Product" };
		var supplier = new SupplierModel { Id = 5, Name = "Supplier" };
		_viewModel.SelectedItem = product;
		_viewModel.Suppliers.Add( supplier );

		_viewModel.AddSupplierCommand.Execute( null );
		var selectedProductSupplier = _viewModel.SelectedSupplier;
		var availableSuppliers = _viewModel.AvailableSuppliers;

		// Act
		_viewModel.SelectedSupplierSupplier = supplier;

		// Assert
		Assert.IsNotNull( selectedProductSupplier );
		Assert.AreSame( availableSuppliers, _viewModel.AvailableSuppliers );
		Assert.AreEqual( supplier.Id, selectedProductSupplier.SupplierId );
		Assert.AreEqual( supplier.Name, selectedProductSupplier.SupplierName );
	}

	[TestMethod]
	public void ProductPageViewModel_SaveSupplierCommandIsGuardedAgainstParallelExecution()
	{
		var source = LoadSource( "Modelbouwer", "ViewModels", "ProductPageViewModel.cs" );

		StringAssert.Contains( source, "[ObservableProperty] private bool _isSavingSupplier;" );
		StringAssert.Contains( source, "new AsyncRelayCommand( SaveSupplierAsync, CanSaveSupplier )" );
		StringAssert.Contains( source, "private bool CanSaveSupplier() => HasUnsavedSupplierChanges && !IsSavingSupplier;" );
		StringAssert.Contains( source, "partial void OnIsSavingSupplierChanged( bool value ) => SaveSupplierCommand.NotifyCanExecuteChanged();" );
		StringAssert.Contains( source, "partial void OnHasUnsavedSupplierChangesChanged( bool value ) => SaveSupplierCommand.NotifyCanExecuteChanged();" );
		AssertMethodContains( source, "private async Task SaveSupplierAsync()", "if ( IsSavingSupplier )" );
		AssertMethodContains( source, "private async Task SaveSupplierAsync()", "IsSavingSupplier = true;" );
		AssertMethodContains( source, "private async Task SaveSupplierAsync()", "finally" );
	}

	[TestMethod]
	public void ProductPageViewModel_LoadComboBoxesStartsIndependentServiceCallsBeforeAwaiting()
	{
		var source = LoadSource( "Modelbouwer", "ViewModels", "ProductPageViewModel.cs" );

		AssertMethodContains( source, "private async Task LoadComboBoxesContentAsync()", "var brandsTask = _brandService.GetAllBrandsAsync();" );
		AssertMethodContains( source, "private async Task LoadComboBoxesContentAsync()", "var unitsTask = _unitService.GetAllUnitsAsync();" );
		AssertMethodContains( source, "private async Task LoadComboBoxesContentAsync()", "var categoriesTask = _categoryService.GetAllCategorysAsync();" );
		AssertMethodContains( source, "private async Task LoadComboBoxesContentAsync()", "var storageLocationsTask = _storageLocationService.GetAllStorageLocationsAsync();" );
		AssertMethodContains( source, "private async Task LoadComboBoxesContentAsync()", "await Task.WhenAll( brandsTask, unitsTask, categoriesTask, storageLocationsTask );" );
	}

	[TestMethod]
	public void ProductPageViewModel_InitializeStartsSupplierServiceCallsBeforeAwaiting()
	{
		var source = LoadSource( "Modelbouwer", "ViewModels", "ProductPageViewModel.cs" );

		AssertMethodContains( source, "private async Task InitializeAsync()", "var suppliersTask = _supplierService.GetAllSuppliersAsync();" );
		AssertMethodContains( source, "private async Task InitializeAsync()", "var productSuppliersTask = _supplierService.GetAllProductSuppliersAsync();" );
		AssertMethodContains( source, "private async Task InitializeAsync()", "await Task.WhenAll( suppliersTask, productSuppliersTask );" );
		AssertMethodContains( source, "private async Task InitializeAsync()", "ApplySuppliers( await suppliersTask );" );
		AssertMethodContains( source, "private async Task InitializeAsync()", "ApplyProductSuppliers( await productSuppliersTask );" );
	}

	[TestMethod]
	public void ProductPageViewModel_PickerMethodsAvoidUnnecessaryAsyncStateMachine()
	{
		var source = LoadSource( "Modelbouwer", "ViewModels", "ProductPageViewModel.cs" );

		AssertMethodContains( source, "public Task OpenCategoryPickerAsync()", "return Task.CompletedTask;" );
		AssertMethodContains( source, "public Task OpenStorageLocationPickerAsync()", "return Task.CompletedTask;" );
		Assert.IsFalse( source.Contains( "public async Task OpenCategoryPickerAsync()", StringComparison.Ordinal ) );
		Assert.IsFalse( source.Contains( "public async Task OpenStorageLocationPickerAsync()", StringComparison.Ordinal ) );
	}

	private static ProductPageViewModel CreateViewModel(
		IProductService? productService = null,
		IUnitService? unitService = null,
		IBrandService? brandService = null,
		ICategoryService? categoryService = null,
		IStorageLocationService? storageLocationService = null,
		ISupplierService? supplierService = null )
	{
		var defaultProductService = new Mock<IProductService>();
		var defaultUnitService = new Mock<IUnitService>();
		var defaultBrandService = new Mock<IBrandService>();
		var defaultCategoryService = new Mock<ICategoryService>();
		var defaultStorageLocationService = new Mock<IStorageLocationService>();
		var defaultSupplierService = new Mock<ISupplierService>();
		var validator = new Mock<IEntityValidator<ProductModel>>();

		defaultProductService.Setup( service => service.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		defaultUnitService.Setup( service => service.GetAllUnitsAsync() ).ReturnsAsync( [ ] );
		defaultBrandService.Setup( service => service.GetAllBrandsAsync() ).ReturnsAsync( [ ] );
		defaultCategoryService.Setup( service => service.GetAllCategorysAsync() ).ReturnsAsync( [ ] );
		defaultStorageLocationService.Setup( service => service.GetAllStorageLocationsAsync() ).ReturnsAsync( [ ] );
		defaultSupplierService.Setup( service => service.GetAllSuppliersAsync() ).ReturnsAsync( [ ] );
		defaultSupplierService.Setup( service => service.GetAllProductSuppliersAsync() ).ReturnsAsync( [ ] );

		return new ProductPageViewModel(
			productService ?? defaultProductService.Object,
			unitService ?? defaultUnitService.Object,
			brandService ?? defaultBrandService.Object,
			categoryService ?? defaultCategoryService.Object,
			storageLocationService ?? defaultStorageLocationService.Object,
			supplierService ?? defaultSupplierService.Object,
			DefaultStockService(),
			validator.Object );
	}

	private static IStockService DefaultStockService()
	{
		var stockService = new Mock<IStockService>();
		stockService.Setup( s => s.GetStockHistoryAsync( It.IsAny<int>() ) ).ReturnsAsync( new List<StockHistoryItemModel>() );
		return stockService.Object;
	}

	private static string LoadSource( params string [ ] relativeSegments )
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
		{
			directory = Directory.GetParent( directory )?.FullName;
		}

		var repositoryRoot = directory ?? throw new DirectoryNotFoundException( "Could not locate repository root." );
		var path = Path.Combine( [ repositoryRoot, .. relativeSegments ] );

		return File.ReadAllText( path );
	}

	private static void AssertMethodContains( string source, string methodSignature, string expectedContent )
	{
		var methodStart = source.IndexOf( methodSignature, StringComparison.Ordinal );
		Assert.IsTrue( methodStart >= 0, $"Method '{methodSignature}' was not found." );

		var nextMethod = source.IndexOf( "\n\tprivate ", methodStart + methodSignature.Length, StringComparison.Ordinal );
		if ( nextMethod < 0 )
			nextMethod = source.Length;

		var methodBody = source.Substring( methodStart, nextMethod - methodStart );
		StringAssert.Contains( methodBody, expectedContent );
	}

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 2 ) );

		while ( !condition() )
		{
			if ( timeout.IsCancellationRequested )
				Assert.Fail( "Condition was not met before timeout." );

			await Task.Delay( 10 );
		}
	}

	[TestMethod]
	public void AddSupplier_EmptyNewRow_DoesNotShowUnsavedMessage()
	{
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };

		_viewModel.AddSupplierCommand.Execute( null );

		Assert.IsNotNull( _viewModel.SelectedSupplier );
		Assert.IsFalse( _viewModel.HasUnsavedSupplierChanges );
	}

	[TestMethod]
	public void AddSupplier_FillingInTheRow_ShowsUnsavedMessage()
	{
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };
		_viewModel.AddSupplierCommand.Execute( null );

		_viewModel.SelectedSupplier!.ProductNumber = "13010";

		Assert.IsTrue( _viewModel.HasUnsavedSupplierChanges );
	}

	[TestMethod]
	public void AddSupplier_ValuesWrittenBackUnchanged_DoNotShowUnsavedMessage()
	{
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };
		_viewModel.AddSupplierCommand.Execute( null );

		// What a screen does when it binds an empty row: no text becomes empty text, zero stays zero.
		_viewModel.SelectedSupplier!.ProductNumber = null;
		_viewModel.SelectedSupplier.URL = null;
		_viewModel.SelectedSupplier.DefaultSupplier = null;
		_viewModel.SelectedSupplier.ProductNumber = string.Empty;

		Assert.IsFalse( _viewModel.HasUnsavedSupplierChanges );
	}

	[TestMethod]
	public void EditingSupplier_UndoingTheEdit_RemovesUnsavedMessage()
	{
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };
		_viewModel.AddSupplierCommand.Execute( null );

		_viewModel.SelectedSupplier!.Price = 2.5;
		Assert.IsTrue( _viewModel.HasUnsavedSupplierChanges );

		_viewModel.SelectedSupplier.Price = 0;
		Assert.IsFalse( _viewModel.HasUnsavedSupplierChanges );
	}

	[TestMethod]
	public async Task SaveSupplier_ClearsUnsavedMessage()
	{
		_mockSupplierService.Setup( s => s.UpsertProductSupplierAsync( It.IsAny<Modelbouwer.Model.ProductSupplierModel>() ) ).ReturnsAsync( 42 );
		_viewModel.SelectedItem = new ProductModel { ProductId = 5, ProductName = "Walnut dowel" };
		_viewModel.AddSupplierCommand.Execute( null );
		_viewModel.SelectedSupplier!.SupplierId = 3;
		_viewModel.SelectedSupplier.Price = 2.95;

		await _viewModel.SaveSupplierCommand.ExecuteAsync( null );

		Assert.AreEqual( 42, _viewModel.SelectedSupplier.ProductSupplierId );
		Assert.IsFalse( _viewModel.HasUnsavedSupplierChanges );
	}

	[TestMethod]
	public void IsUserEditableSupplierProperty_KeysAndDisplayValuesAreNoEdits()
	{
		Assert.IsTrue( ProductPageViewModel.IsUserEditableSupplierProperty( nameof( Modelbouwer.Model.ProductSupplierModel.Price ) ) );
		Assert.IsTrue( ProductPageViewModel.IsUserEditableSupplierProperty( nameof( Modelbouwer.Model.ProductSupplierModel.SupplierId ) ) );
		Assert.IsFalse( ProductPageViewModel.IsUserEditableSupplierProperty( nameof( Modelbouwer.Model.ProductSupplierModel.ProductSupplierId ) ) );
		Assert.IsFalse( ProductPageViewModel.IsUserEditableSupplierProperty( nameof( Modelbouwer.Model.ProductSupplierModel.ProductId ) ) );
		Assert.IsFalse( ProductPageViewModel.IsUserEditableSupplierProperty( nameof( Modelbouwer.Model.ProductSupplierModel.CurrencySymbol ) ) );
	}
}