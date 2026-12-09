namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-321: a save the database refuses shows why and keeps the changes, instead of stopping the app.</summary>
[TestClass]
public class SaveFailureTests
{
	[TestMethod]
	public async Task DatabaseRefusesTheSave_ShowsWhyAndKeepsTheChanges()
	{
		var service = new Mock<ICategoryService>();
		service.Setup( s => s.GetAllCategorysAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( () => [ new() { CategoryId = 1, CategoryName = "Hout" } ] );
		service.Setup( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.ThrowsAsync( new InvalidOperationException( "a foreign key constraint fails" ) );
		var validator = new Mock<IEntityValidator<CategoryModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<CategoryModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );
		var messages = new List<string>();
		var vm = new CategoryPageViewModel( service.Object, validator.Object ) { ShowMessage = ( text, _ ) => messages.Add( text ) };
		await WaitUntilAsync( () => vm.Items.Count == 1 && !vm.IsLoading );
		vm.SelectedItem = vm.Items [ 0 ];
		vm.SelectedItem.CategoryName = "Hout en plaat";

		await vm.SaveCommand.ExecuteAsync( null );

		StringAssert.Contains( messages.Single(), "a foreign key constraint fails" );
		Assert.IsTrue( vm.HasUnsavedChanges, "The changes stay, so the user can correct them and save again." );
		Assert.IsFalse( vm.IsSaving );
	}

	[TestMethod]
	public void ProductIds_NotChosen_AreStoredAsEmpty()
	{
		Assert.IsNull( ProductPageViewModel.IdOrNull( 0 ) );
		Assert.IsNull( ProductPageViewModel.IdOrNull( null ) );
		Assert.AreEqual( 7, ProductPageViewModel.IdOrNull( 7 ) );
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
}
