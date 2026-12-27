using Modelbouwer.Mobile.Services;
using Modelbouwer.Mobile.ViewModels;

namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public sealed class MobileProductTests
{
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
