using Modelbouwer.Mobile.Services;
using Modelbouwer.Mobile.ViewModels;

namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public sealed class MobileProductTests
{
	[TestMethod]
	[DataRow( false )]
	[DataRow( true )]
	public async Task DelayedSavePreservesLaterSelection( bool draft )
	{
		var data = new DesignTimeWorkspaceService();
		var service = new Mock<IMobileWorkspaceService>();
		service.SetupGet( w => w.Brands ).Returns( data.Brands );
		service.SetupGet( w => w.Locations ).Returns( data.Locations );
		service.SetupGet( w => w.Units ).Returns( data.Units );
		service.SetupGet( w => w.Categories ).Returns( data.Categories );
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
