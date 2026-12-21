using System.Windows;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-368: change several products at once.</summary>
[TestClass]
public class BulkEditProductsTests
{
	// ---- The UPDATE statement (KAN-374) ----

	[TestMethod]
	public void BulkUpdate_SetsOnlyTheChosenFields_ForEveryId()
	{
		var (query, parameters) = ProductService.BuildBulkUpdate( [ 4, 9, 4 ], new ProductBulkChanges { CategoryId = 12, MinimalStock = 2.5, Hide = true } );

		Assert.IsNotNull( query );
		StringAssert.Contains( query, $"{DBNames.ProductFieldNameCategoryId} = @{DBNames.ProductFieldNameCategoryId}" );
		StringAssert.Contains( query, $"{DBNames.ProductFieldNameMinimalStock} = @{DBNames.ProductFieldNameMinimalStock}" );
		StringAssert.Contains( query, $"{DBNames.ProductFieldNameHide} = @{DBNames.ProductFieldNameHide}" );
		Assert.IsFalse( query.Contains( DBNames.ProductFieldNameBrandId ), "Brand is not chosen and stays as it is." );
		Assert.IsFalse( query.Contains( DBNames.ProductFieldNameStorageId ) );
		StringAssert.Contains( query, $"WHERE {DBNames.ProductFieldNameId} IN (@BulkProductId0, @BulkProductId1);" );

		Assert.AreEqual( 12, parameters [ DBNames.ProductFieldNameCategoryId ] );
		Assert.AreEqual( 2.5, parameters [ DBNames.ProductFieldNameMinimalStock ] );
		Assert.AreEqual( 1, parameters [ DBNames.ProductFieldNameHide ] );
		Assert.AreEqual( 4, parameters [ "BulkProductId0" ] );
		Assert.AreEqual( 9, parameters [ "BulkProductId1" ] );
	}

	[TestMethod]
	public void BulkUpdate_ShowAndNoProjectCostsAreZero()
	{
		var (_, parameters) = ProductService.BuildBulkUpdate( [ 1 ], new ProductBulkChanges { Hide = false, ProjectCosts = false } );

		Assert.AreEqual( 0, parameters [ DBNames.ProductFieldNameHide ] );
		Assert.AreEqual( 0, parameters [ DBNames.ProductFieldNameProjectCosts ] );
	}

	[TestMethod]
	public void BulkUpdate_WithoutChangesOrProducts_IsNothing()
	{
		Assert.IsNull( ProductService.BuildBulkUpdate( [ 1, 2 ], new ProductBulkChanges() ).Query );
		Assert.IsNull( ProductService.BuildBulkUpdate( [ ], new ProductBulkChanges { BrandId = 3 } ).Query );
	}

	[TestMethod]
	public void Changes_ApplyOnlyTheChosenFields()
	{
		var product = new ProductModel { ProductCategoryId = 1, ProductBrandId = 2, ProductUnitId = 3, ProductHide = 1, ProductProjectCosts = 0 };

		new ProductBulkChanges { BrandId = 7, Hide = false, ProjectCosts = true }.ApplyTo( product );

		Assert.AreEqual( 1, product.ProductCategoryId );
		Assert.AreEqual( 7, product.ProductBrandId );
		Assert.AreEqual( 3, product.ProductUnitId );
		Assert.AreEqual( 0, product.ProductHide );
		Assert.AreEqual( 1, product.ProductProjectCosts );
	}

	// ---- The window (KAN-373) ----

	[TestMethod]
	public void Window_StartsWithNothingToApply()
	{
		var editor = Editor();

		Assert.IsFalse( editor.CanApply );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.ProductBulkEditApply, 3 ), editor.ApplyText );
		Assert.IsNull( editor.Hide, "Neither Hide nor Show is chosen at first." );
		Assert.IsFalse( editor.HideChosen || editor.Show, "No radio button looks chosen." );
		Assert.IsFalse( editor.ProjectCostsChosen || editor.NoProjectCosts );
	}

	[TestMethod]
	public void RadioPairs_SetTheirValue()
	{
		var editor = Editor();

		editor.HideChosen = true;
		Assert.AreEqual( true, editor.Hide );
		editor.Show = true;
		Assert.AreEqual( false, editor.Hide );
		Assert.IsFalse( editor.HideChosen );
		editor.HideChosen = false; // the unchecked radio button changes nothing
		Assert.AreEqual( false, editor.Hide );

		editor.NoProjectCosts = true;
		Assert.AreEqual( false, editor.ProjectCosts );
		editor.ProjectCostsChosen = true;
		Assert.AreEqual( true, editor.ProjectCosts );
		Assert.IsTrue( editor.ChangeHide && editor.ChangeProjectCosts );
	}

	[TestMethod]
	public void ChoosingAValue_TicksItsField()
	{
		var editor = Editor();

		editor.Brand = editor.Brands [ 1 ];
		editor.Unit = editor.Units [ 0 ];
		editor.MinimalStockText = "4";
		editor.Show = true;
		editor.ProjectCosts = true;

		Assert.IsTrue( editor.ChangeBrand && editor.ChangeUnit && editor.ChangeMinimalStock && editor.ChangeHide && editor.ChangeProjectCosts );
		Assert.IsFalse( editor.ChangeCategory );
		Assert.IsTrue( editor.CanApply );
		var changes = editor.BuildChanges()!;
		Assert.AreEqual( 20, changes.BrandId );
		Assert.AreEqual( 30, changes.UnitId );
		Assert.AreEqual( 4d, changes.MinimalStock );
		Assert.AreEqual( false, changes.Hide );
		Assert.AreEqual( true, changes.ProjectCosts );
		Assert.IsNull( changes.CategoryId );
	}

	[TestMethod]
	public void UntickingAField_LeavesItOut()
	{
		var editor = Editor();
		editor.Brand = editor.Brands [ 0 ];
		editor.MinimalStockText = "2";

		editor.ChangeBrand = false;

		Assert.IsNull( editor.BuildChanges()!.BrandId );
		Assert.AreEqual( 2d, editor.BuildChanges()!.MinimalStock );
	}

	[TestMethod]
	public void TickedFieldWithoutAValidValue_CannotBeApplied()
	{
		var editor = Editor();

		editor.ChangeCategory = true;
		Assert.IsFalse( editor.CanApply, "A category that is not chosen." );
		editor.ChangeCategory = false;

		editor.MinimalStockText = "-1";
		Assert.IsFalse( editor.CanApply );
		Assert.AreEqual( Lang.ProductBulkEditMinimalStockInvalid, editor.MinimalStockError );

		editor.MinimalStockText = "abc";
		Assert.IsFalse( editor.CanApply );

		editor.MinimalStockText = "0";
		Assert.IsTrue( editor.CanApply );
		Assert.AreEqual( string.Empty, editor.MinimalStockError );

		editor.ChangeHide = true;
		Assert.IsFalse( editor.CanApply, "Hide or Show is not chosen." );
	}

	[TestMethod]
	public void Pickers_SetCategoryAndStorageLocation()
	{
		var editor = new BulkEditProductsViewModel( 2, [ ], [ ],
			() => new CategoryModel { CategoryId = 8, CategoryName = "Lijm" },
			() => new StorageLocationModel { StorageId = 5 } );

		editor.PickCategoryCommand.Execute( null );
		editor.PickStorageLocationCommand.Execute( null );

		Assert.AreEqual( "Lijm", editor.CategoryText );
		Assert.AreEqual( 8, editor.BuildChanges()!.CategoryId );
		Assert.AreEqual( 5, editor.BuildChanges()!.StorageId );
	}

	[TestMethod]
	public void CancelledPicker_ChangesNothing()
	{
		var editor = new BulkEditProductsViewModel( 2, [ ], [ ], () => null, () => null );

		editor.PickCategoryCommand.Execute( null );

		Assert.IsFalse( editor.ChangeCategory );
		Assert.AreEqual( Lang.ProductBulkEditNoneChosen, editor.CategoryText );
	}

	// ---- The product screen (KAN-372, KAN-374) ----

	[TestMethod]
	public async Task BulkEdit_NeedsTwoSavedProducts()
	{
		var (vm, _, _) = await ScreenAsync();

		vm.BulkSelection = [ vm.Products [ 0 ] ];
		Assert.IsFalse( vm.BulkEditCommand.CanExecute( null ) );
		Assert.AreEqual( Lang.ProductBulkEditButton, vm.BulkEditButtonText );

		vm.BulkSelection = [ vm.Products [ 0 ], new ProductModel { ProductId = 0 } ];
		Assert.IsFalse( vm.BulkEditCommand.CanExecute( null ), "A new product without an id does not count." );

		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 2 ] ];
		Assert.IsTrue( vm.BulkEditCommand.CanExecute( null ) );
		Assert.AreEqual( $"{Lang.ProductBulkEditButton} (2)", vm.BulkEditButtonText );
	}

	[TestMethod]
	public async Task BulkEdit_SavesTheChangesForTheSelection_ReloadsAndReports()
	{
		var (vm, products, messages) = await ScreenAsync();
		vm.SelectedItem = vm.Products [ 1 ];
		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 2 ] ];
		vm.ShowBulkEditDialog = editor =>
		{
			editor.MinimalStockText = "3";
			return true;
		};

		await vm.BulkEditCommand.ExecuteAsync( null );

		products.Verify( s => s.UpdateProductsAsync(
			It.Is<IReadOnlyCollection<int>>( ids => ids.SequenceEqual( new [ ] { 1, 3 } ) ),
			It.Is<ProductBulkChanges>( c => c.MinimalStock == 3 && c.BrandId == null ) ), Times.Once );
		products.Verify( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ), Times.Exactly( 2 ), "Loaded, then reloaded." );
		Assert.AreEqual( 2, vm.SelectedItem!.ProductId, "The open product stays open." );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.ProductBulkEditDone, 2 ), messages.Single().Text );
	}

	[TestMethod]
	public async Task BulkEdit_Cancelled_ChangesNothing()
	{
		var (vm, products, messages) = await ScreenAsync();
		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 1 ] ];
		vm.ShowBulkEditDialog = _ => false;

		await vm.BulkEditCommand.ExecuteAsync( null );

		products.Verify( s => s.UpdateProductsAsync( It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<ProductBulkChanges>() ), Times.Never );
		Assert.AreEqual( 0, messages.Count );
	}

	[TestMethod]
	public async Task BulkEdit_WithUnsavedChangesOnTheOpenProduct_AsksToSaveFirst()
	{
		var (vm, products, messages) = await ScreenAsync();
		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 1 ] ];
		vm.HasUnsavedChanges = true;
		var opened = false;
		vm.ShowBulkEditDialog = _ => opened = true;

		await vm.BulkEditCommand.ExecuteAsync( null );

		Assert.IsFalse( opened );
		Assert.AreEqual( Lang.ProductBulkEditSaveFirst, messages.Single().Text );
		products.Verify( s => s.UpdateProductsAsync( It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<ProductBulkChanges>() ), Times.Never );
	}

	[TestMethod]
	public async Task BulkEdit_WhenSavingFails_SaysNothingChanged()
	{
		var (vm, products, messages) = await ScreenAsync();
		products.Setup( s => s.UpdateProductsAsync( It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<ProductBulkChanges>() ) ).ThrowsAsync( new InvalidOperationException( "database weg" ) );
		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 1 ] ];
		vm.ShowBulkEditDialog = editor => { editor.Show = true; return true; };

		await vm.BulkEditCommand.ExecuteAsync( null );

		var message = messages.Single();
		StringAssert.StartsWith( message.Text, Lang.ProductBulkEditFailed );
		StringAssert.Contains( message.Text, "database weg" );
		Assert.AreEqual( MessageBoxImage.Error, message.Image );
		products.Verify( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ), Times.Once, "No reload after a failure." );
	}

	[TestMethod]
	public async Task BulkEdit_WithUnsavedSupplierChanges_AsksToSaveFirst()
	{
		var (vm, products, messages) = await ScreenAsync();
		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 1 ] ];
		vm.HasUnsavedSupplierChanges = true;
		var opened = false;
		vm.ShowBulkEditDialog = _ => opened = true;

		await vm.BulkEditCommand.ExecuteAsync( null );

		Assert.IsFalse( opened );
		Assert.AreEqual( Lang.ProductBulkEditSaveFirst, messages.Single().Text );
		products.Verify( s => s.UpdateProductsAsync( It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<ProductBulkChanges>() ), Times.Never );
	}

	[TestMethod]
	public async Task BulkEdit_WhenReloadFailsAfterSaving_SaysTheChangesAreSaved()
	{
		var (vm, products, messages) = await ScreenAsync();
		products.Setup( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ThrowsAsync( new InvalidOperationException( "verbinding weg" ) );
		vm.BulkSelection = [ vm.Products [ 0 ], vm.Products [ 1 ] ];
		vm.ShowBulkEditDialog = editor => { editor.Show = true; return true; };

		await vm.BulkEditCommand.ExecuteAsync( null );

		products.Verify( s => s.UpdateProductsAsync( It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<ProductBulkChanges>() ), Times.Once );
		var message = messages.Single();
		StringAssert.StartsWith( message.Text, Lang.ProductBulkEditReloadFailed );
		StringAssert.Contains( message.Text, "verbinding weg" );
		Assert.AreEqual( MessageBoxImage.Warning, message.Image );
		Assert.IsFalse( vm.IsSaving );
	}

	// ---- Extra list columns (KAN-307) ----

	[TestMethod]
	public async Task RelatedNames_AreFilled_WithoutAnUnsavedChange()
	{
		var (vm, _, _) = await ScreenAsync();
		vm.ProductBrand.Add( new BrandModel { BrandId = 7, BrandName = "Occre" } );
		vm.ProductUnit.Add( new UnitModel { UnitId = 3, UnitName = "Stuk" } );
		var open = vm.SelectedItem!;
		vm.HasUnsavedChanges = false;
		open.ProductBrandId = 7;
		vm.HasUnsavedChanges = false;

		Assert.AreEqual( "Occre", open.BrandName );

		// A real change of the name: the filter on display-only properties must keep the product unchanged
		vm.ProductBrand [ vm.ProductBrand.Count - 1 ] = new BrandModel { BrandId = 7, BrandName = "Occre Models" };
		vm.FillRelatedNames( vm.Products );

		Assert.AreEqual( "Occre Models", open.BrandName );
		Assert.IsNull( vm.Products.Single( p => p.ProductId != open.ProductId && p.ProductId == 2 ).BrandName );
		Assert.IsFalse( vm.HasUnsavedChanges, "Names for the list are no change of the product." );

		open.ProductUnitId = 3;
		Assert.AreEqual( "Stuk", open.UnitName, "Another unit on the open product shows at once in the list." );
		Assert.IsTrue( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public void YesNoTexts_FollowTheProduct()
	{
		var product = new ProductModel { ProductProjectCosts = 1, ProductHide = 0 };
		var changed = new List<string?>();
		product.PropertyChanged += ( _, e ) => changed.Add( e.PropertyName );

		Assert.AreEqual( Lang.ExcelValueYes, product.ProjectCostsText );
		product.ProductHide = 1;

		Assert.AreEqual( Lang.ExcelValueYes, product.HiddenText );
		CollectionAssert.Contains( changed, nameof( ProductModel.HiddenText ) );
	}

	[TestMethod]
	public async Task Stock_OnlyTheLatestAnswerIsApplied_AndAFailureStopsTheExport()
	{
		var stock = new Mock<IStockService>();
		var first = new TaskCompletionSource<Dictionary<int, (double Stock, double InOrder)>>();
		var second = new TaskCompletionSource<Dictionary<int, (double Stock, double InOrder)>>();
		stock.SetupSequence( s => s.GetStockPerProductAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( new Dictionary<int, (double Stock, double InOrder)>() ) // the load of the screen
			.Returns( first.Task ).Returns( second.Task ).ThrowsAsync( new InvalidOperationException( "database weg" ) );
		var (vm, _, messages) = await ScreenAsync( stock );

		var older = vm.FillStockAsync();
		var newer = vm.FillStockAsync();
		second.SetResult( new() { [ 1 ] = (8, 2) } );
		await newer;
		first.SetResult( new() { [ 1 ] = (5, 0) } );
		await older;

		Assert.AreEqual( 8, vm.Products.Single( p => p.ProductId == 1 ).CurrentInventory, "The older answer does not overwrite the newer one." );
		Assert.AreEqual( 2, vm.Products.Single( p => p.ProductId == 1 ).InOrder );
		Assert.IsTrue( await vm.WaitForStockAsync() );

		var failed = vm.FillStockAsync();
		await Assert.ThrowsAsync<InvalidOperationException>( () => failed );
		typeof( ProductPageViewModel ).GetProperty( "StockLoaded", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic )!
			.SetValue( vm, failed );
		Assert.IsFalse( await vm.WaitForStockAsync(), "No export with stock that could not be loaded." );
		StringAssert.StartsWith( messages.Last().Text, Lang.ProductStockNotLoaded );
	}
	private static BulkEditProductsViewModel Editor() =>
		new( 3,
			[ new BrandModel { BrandId = 10, BrandName = "Occre" }, new BrandModel { BrandId = 20, BrandName = "Artesania" } ],
			[ new UnitModel { UnitId = 30, UnitName = "Stuk" } ],
			() => null, () => null );

	private static async Task<(ProductPageViewModel Vm, Mock<IProductService> Products, List<(string Text, MessageBoxImage Image)> Messages)> ScreenAsync( Mock<IStockService>? stockMock = null )
	{
		var products = new Mock<IProductService>();
		products.Setup( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( () =>
		[
			new ProductModel { ProductId = 1, ProductName = "Houtlijm" },
			new ProductModel { ProductId = 2, ProductName = "Secondenlijm" },
			new ProductModel { ProductId = 3, ProductName = "Penseel" }
		] );
		products.Setup( s => s.UpdateProductsAsync( It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<ProductBulkChanges>() ) ).ReturnsAsync( 2 );
		var units = new Mock<IUnitService>();
		units.Setup( s => s.GetAllUnitsAsync() ).ReturnsAsync( [ ] );
		var brands = new Mock<IBrandService>();
		brands.Setup( s => s.GetAllBrandsAsync() ).ReturnsAsync( [ ] );
		var categories = new Mock<ICategoryService>();
		categories.Setup( s => s.GetAllCategorysAsync() ).ReturnsAsync( [ ] );
		var storage = new Mock<IStorageLocationService>();
		storage.Setup( s => s.GetAllStorageLocationsAsync() ).ReturnsAsync( [ ] );
		var suppliers = new Mock<ISupplierService>();
		suppliers.Setup( s => s.GetAllSuppliersAsync() ).ReturnsAsync( [ ] );
		suppliers.Setup( s => s.GetAllProductSuppliersAsync() ).ReturnsAsync( [ ] );
		var stock = stockMock ?? new Mock<IStockService>();
		stock.Setup( s => s.GetStockHistoryAsync( It.IsAny<int>() ) ).ReturnsAsync( [ ] );

		var messages = new List<(string, MessageBoxImage)>();
		var vm = new ProductPageViewModel( products.Object, units.Object, brands.Object, categories.Object, storage.Object,
			suppliers.Object, stock.Object, new Mock<IEntityValidator<ProductModel>>().Object )
		{
			ShowMessage = ( text, image ) => messages.Add( (text, image) )
		};

		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 3 ) );
		while ( ( vm.Products.Count < 3 || vm.IsLoading ) && !timeout.IsCancellationRequested )
			await Task.Delay( 10 );
		Assert.AreEqual( 3, vm.Products.Count, "The products did not load." );
		vm.HasUnsavedChanges = false;
		return (vm, products, messages);
	}
}
