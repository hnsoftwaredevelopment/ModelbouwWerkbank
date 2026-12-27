using Modelbouwer.Mobile.Services;
using Modelbouwer.Mobile.ViewModels;

namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public sealed class MobileProductTests
{
	private static Mock<IMobileWorkspaceService> Workspace( DesignTimeWorkspaceService data )
	{
		var service = new Mock<IMobileWorkspaceService>();
		service.SetupGet( w => w.Brands ).Returns( data.Brands );
		service.SetupGet( w => w.Locations ).Returns( data.Locations );
		service.SetupGet( w => w.Units ).Returns( data.Units );
		service.SetupGet( w => w.Categories ).Returns( data.Categories );
		service.SetupGet( w => w.Products ).Returns( data.Products );
		return service;
	}

	[TestMethod]
	public async Task ReloadKeepsDraftAndRefreshesItsChoicesWithoutSaving()
	{
		var data = new DesignTimeWorkspaceService();
		var service = Workspace( data );
		var vm = new ProductsViewModel( service.Object );
		vm.NewProductCommand.Execute( null );
		var draft = vm.SelectedProduct!;
		draft.Code = "C60";
		draft.Name = "Concept";
		vm.SelectedBrand = data.Brands.First();
		vm.SelectedLocation = data.Locations.First();
		vm.SelectedCategory = data.Categories.First();
		vm.SelectedUnit = data.Units.Last();
		service.Setup( w => w.LoadAsync() ).Callback( () =>
		{
			data.Brands.Clear();
			vm.SelectedBrand = null;
			data.Brands.Add( new( 1, "Hernoemd merk" ) );
			data.Locations.Clear();
			vm.SelectedLocation = null;
		} ).Returns( Task.CompletedTask );

		await vm.LoadCommand.ExecuteAsync( null );

		Assert.AreSame( draft, vm.SelectedProduct );
		Assert.IsNull( vm.ListSelection );
		Assert.AreEqual( "C60", draft.Code );
		Assert.AreEqual( "Concept", draft.Name );
		Assert.AreSame( data.Brands.Single(), vm.SelectedBrand );
		Assert.IsNull( vm.SelectedLocation );
		Assert.AreEqual( 1, vm.SelectedCategory!.Id );
		Assert.AreEqual( 2, vm.SelectedUnit!.Id );
		service.Verify( w => w.AddProductAsync( draft ), Times.Never );
	}

	[TestMethod]
	public async Task ReloadRestoresLatestChoiceFromRefreshedList()
	{
		var data = new DesignTimeWorkspaceService();
		var service = Workspace( data );
		var pending = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
		service.Setup( w => w.LoadAsync() ).Returns( pending.Task );
		var vm = new ProductsViewModel( service.Object ) { ListSelection = data.Products.First() };

		var loading = vm.LoadCommand.ExecuteAsync( null );
		Assert.IsFalse( loading.IsCompleted );
		vm.ListSelection = data.Products.Last();
		var id = vm.SelectedProduct!.Id;
		data.Products.Clear();
		vm.ListSelection = null;
		data.Products.Add( new() { Id = 1 } );
		data.Products.Add( new() { Id = id, Name = "Vernieuwd", BrandId = 1 } );
		pending.SetResult();
		await loading;

		Assert.AreSame( data.Products.Last(), vm.ListSelection );
		Assert.AreSame( vm.ListSelection, vm.SelectedProduct );
		Assert.AreSame( data.Brands.Single(), vm.SelectedBrand );
	}

	[TestMethod]
	public async Task ReloadEmptyListClearsSavedSelectionAndPickers()
	{
		var data = new DesignTimeWorkspaceService();
		var service = Workspace( data );
		var product = data.Products.First();
		product.BrandId = product.StorageId = 1;
		var vm = new ProductsViewModel( service.Object ) { ListSelection = product };
		service.Setup( w => w.LoadAsync() ).Callback( data.Products.Clear ).Returns( Task.CompletedTask );

		await vm.LoadCommand.ExecuteAsync( null );

		Assert.IsNull( vm.ListSelection );
		Assert.IsNull( vm.SelectedProduct );
		Assert.IsNull( vm.SelectedBrand );
		Assert.IsNull( vm.SelectedLocation );
		Assert.IsNull( vm.SelectedCategory );
		Assert.IsNull( vm.SelectedUnit );
	}

	[TestMethod]
	public void SwitchingProductsKeepsUnsavedChoicesSeparate()
	{
		var data = new DesignTimeWorkspaceService();
		data.Brands.Add( new( 2, "Ander merk" ) );
		data.Locations.Add( new( 2, "Lade 2" ) );
		var service = Workspace( data );
		var first = data.Products.First();
		var second = data.Products.Last();
		first.BrandId = first.StorageId = second.BrandId = second.StorageId = 1;
		var vm = new ProductsViewModel( service.Object ) { ListSelection = first };
		vm.SelectedBrand = data.Brands.Last();
		vm.SelectedLocation = data.Locations.Last();

		vm.ListSelection = second;
		Assert.AreEqual( 1, vm.SelectedBrand!.Id );
		Assert.AreEqual( 1, vm.SelectedLocation!.Id );
		vm.ListSelection = first;

		Assert.AreEqual( 2, vm.SelectedBrand!.Id );
		Assert.AreEqual( 2, vm.SelectedLocation!.Id );
		service.Verify( w => w.UpdateProductAsync( first ), Times.Never );
		service.Verify( w => w.UpdateProductAsync( second ), Times.Never );
	}

	[TestMethod]
	[DataRow( false )]
	[DataRow( true )]
	public async Task DelayedSavePreservesLaterSelection( bool draft )
	{
		var data = new DesignTimeWorkspaceService();
		var service = Workspace( data );
		var product = data.Products.First();
		product.BrandId = product.StorageId = 1;
		var next = data.Products.Last();
		var vm = new ProductsViewModel( service.Object ) { ListSelection = product };
		var pending = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
		if ( draft )
		{
			vm.NewProductCommand.Execute( null );
			product = vm.SelectedProduct!;
			product.Name = "Concept";
			product.Code = "C59";
			vm.SelectedBrand = data.Brands.First();
			vm.SelectedLocation = data.Locations.First();
			vm.SelectedCategory = data.Categories.First();
			vm.SelectedUnit = data.Units.First();
			service.Setup( w => w.AddProductAsync( product ) ).Returns( pending.Task );
		}
		else
			service.Setup( w => w.UpdateProductAsync( product ) ).Returns( pending.Task );

		var saving = vm.SaveProductCommand.ExecuteAsync( null );
		Assert.IsFalse( saving.IsCompleted );
		vm.ListSelection = next;
		pending.SetResult();
		await saving;

		Assert.AreSame( next, vm.ListSelection );
		Assert.AreSame( next, vm.SelectedProduct );
		Assert.AreEqual( next.CategoryId, vm.SelectedCategory!.Id );
	}

	[TestMethod]
	public async Task DraftRequiresBothChoicesAndDoesNotMutateExistingProducts()
	{
		var data = new DesignTimeWorkspaceService();
		var vm = new ProductsViewModel( data );
		await vm.LoadCommand.ExecuteAsync( null );
		var count = data.Products.Count;
		vm.NewProductCommand.Execute( null );
		vm.SelectedProduct!.Code = "T56";
		vm.SelectedProduct.Name = "Test";
		vm.SelectedCategory = data.Categories.First();
		vm.SelectedUnit = data.Units.First();
		await vm.SaveProductCommand.ExecuteAsync( null );
		Assert.AreEqual( count, data.Products.Count );
		vm.SelectedBrand = data.Brands.First();
		await vm.SaveProductCommand.ExecuteAsync( null );
		Assert.AreEqual( count, data.Products.Count );
		vm.SelectedLocation = data.Locations.First();
		await vm.SaveProductCommand.ExecuteAsync( null );
		Assert.AreEqual( count + 1, data.Products.Count );
		Assert.AreSame( data.Products.Last(), vm.ListSelection );
		Assert.AreEqual( 1, data.Products.Last().BrandId );
		Assert.AreEqual( 1, data.Products.Last().StorageId );
		data.Locations.Add( new( 2, "Lade 2" ) );
		vm.SelectedLocation = data.Locations.Last();
		await vm.SaveProductCommand.ExecuteAsync( null );
		vm.ListSelection = data.Products.First();
		vm.ListSelection = data.Products.Last();
		Assert.AreEqual( 2, vm.SelectedLocation!.Id );
		Assert.AreEqual( count + 1, data.Products.Count );
	}
}
