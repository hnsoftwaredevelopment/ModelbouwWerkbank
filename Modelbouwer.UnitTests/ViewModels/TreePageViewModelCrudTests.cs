using System.Windows;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>
/// KAN-90: delete, validation, selection and command states of the tree screens (categories, storage locations and
/// work types). The message boxes are replaced, so these flows run without a window.
/// </summary>
[TestClass]
public class TreePageViewModelCrudTests
{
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

	private static Mock<IEntityValidator<T>> Validator<T>( params string [ ] errors )
	{
		var result = new ValidationResult();
		result.Errors.AddRange( errors );
		var validator = new Mock<IEntityValidator<T>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<T>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( result );
		return validator;
	}

	/// <summary>The messages a view model showed, instead of message boxes.</summary>
	private sealed class Messages
	{
		public List<string> Confirmations { get; } = [ ];
		public List<(string Text, MessageBoxImage Image)> Shown { get; } = [ ];
		public bool Answer { get; set; } = true;

		public void Attach<T>( EntityPageViewModel<T> vm )
		{
			vm.ConfirmDelete = text => { Confirmations.Add( text ); return Answer; };
			vm.ShowMessage = ( text, image ) => Shown.Add( (text, image) );
		}
	}

	#region Categories
	private List<CategoryModel> _categories = null!;

	private async Task<(CategoryPageViewModel Vm, Mock<ICategoryService> Service, Messages Messages)> CategoriesAsync( params string [ ] validationErrors )
	{
		_categories =
		[
			new() { CategoryId = 1, ParentId = null, CategoryName = "Hout" },
			new() { CategoryId = 2, ParentId = 1, CategoryName = "Lindehout" },
			new() { CategoryId = 3, ParentId = 0, CategoryName = "Lijm" }
		];
		var service = new Mock<ICategoryService>();
		service.Setup( s => s.GetAllCategorysAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => _categories.Select( c => new CategoryModel { CategoryId = c.CategoryId, ParentId = c.ParentId, CategoryName = c.CategoryName } ).ToList() );
		var vm = new CategoryPageViewModel( service.Object, Validator<CategoryModel>( validationErrors ).Object );
		var messages = new Messages();
		messages.Attach( vm );
		await WaitUntilAsync( () => vm.CategoryTree.Count > 0 && !vm.IsLoading );
		return (vm, service, messages);
	}

	[TestMethod]
	public async Task Categories_Load_SelectsAnItem_AndNothingIsUnsaved()
	{
		var (vm, _, _) = await CategoriesAsync();

		Assert.AreEqual( 3, vm.Items.Count );
		Assert.IsNotNull( vm.SelectedItem );
		Assert.IsFalse( vm.HasUnsavedChanges );
		Assert.IsFalse( vm.SaveCategoryCommand.CanExecute( null ), "Nothing to save right after loading." );
		Assert.IsTrue( vm.DeleteCategoryCommand.CanExecute( null ) );
	}

	[TestMethod]
	public async Task Categories_EditingMarksUnsaved_SelectingAnotherItemStartsClean()
	{
		var (vm, _, _) = await CategoriesAsync();
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 3 );

		vm.SelectedItem.CategoryName = "Lijm en kit";
		Assert.IsTrue( vm.HasUnsavedChanges );
		Assert.IsTrue( vm.SaveCategoryCommand.CanExecute( null ) );

		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 1 );
		Assert.IsFalse( vm.HasUnsavedChanges );

		vm.Items.Single( c => c.CategoryId == 3 ).CategoryName = "Lijm";
		Assert.IsFalse( vm.HasUnsavedChanges, "An item that is no longer selected does not mark the screen." );
	}

	[TestMethod]
	public async Task Categories_DeleteNeedsASelection()
	{
		var (vm, _, _) = await CategoriesAsync();

		vm.SelectedItem = null;

		Assert.IsFalse( vm.DeleteCategoryCommand.CanExecute( null ) );
		Assert.IsFalse( vm.AddSubCategoryCommand.CanExecute( null ) );
	}

	[TestMethod]
	public async Task Categories_AddTwice_GivesOneNewItem()
	{
		var (vm, _, _) = await CategoriesAsync();

		vm.AddCategoryCommand.Execute( null );
		var first = vm.SelectedItem;
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 1 );
		vm.AddCategoryCommand.Execute( null );

		Assert.AreSame( first, vm.SelectedItem, "The unsaved new item is selected again instead of a second one." );
		Assert.AreEqual( 1, vm.Items.Count( c => c.CategoryId == 0 ) );
	}

	[TestMethod]
	public async Task Categories_DeleteConfirmed_DeletesAndReloads()
	{
		var (vm, service, messages) = await CategoriesAsync();
		service.Setup( s => s.DeleteCategoryAsync( 3, It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask ).Callback( () => _categories.RemoveAll( c => c.CategoryId == 3 ) );
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 3 );

		await vm.DeleteCommand.ExecuteAsync( null );

		StringAssert.Contains( messages.Confirmations.Single(), "Lijm", "The question names the category." );
		service.Verify( s => s.DeleteCategoryAsync( 3, It.IsAny<CancellationToken>() ), Times.Once );
		Assert.IsFalse( vm.Items.Any( c => c.CategoryId == 3 ) );
	}

	[TestMethod]
	public async Task Categories_DeleteDeclined_DeletesNothing()
	{
		var (vm, service, messages) = await CategoriesAsync();
		messages.Answer = false;
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 3 );

		await vm.DeleteCommand.ExecuteAsync( null );

		service.Verify( s => s.DeleteCategoryAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never );
		Assert.IsTrue( vm.Items.Any( c => c.CategoryId == 3 ) );
	}

	[TestMethod]
	public async Task Categories_DeleteInUse_ShowsWhyAndKeepsTheItem()
	{
		var (vm, service, messages) = await CategoriesAsync();
		service.Setup( s => s.DeleteCategoryAsync( 1, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new EntityInUseException( "Hout wordt gebruikt door 4 producten." ) );
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 1 );

		await vm.DeleteCommand.ExecuteAsync( null );

		Assert.AreEqual( ("Hout wordt gebruikt door 4 producten.", MessageBoxImage.Information), messages.Shown.Single() );
		Assert.IsTrue( vm.Items.Any( c => c.CategoryId == 1 ) );
		Assert.IsFalse( vm.IsDeleting );
	}

	[TestMethod]
	public async Task Categories_DeleteFails_ShowsTheErrorInsteadOfCrashing()
	{
		var (vm, service, messages) = await CategoriesAsync();
		service.Setup( s => s.DeleteCategoryAsync( 3, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new InvalidOperationException( "verbinding weg" ) );
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 3 );

		await vm.DeleteCommand.ExecuteAsync( null );

		StringAssert.Contains( messages.Shown.Single().Text, "verbinding weg" );
		Assert.AreEqual( MessageBoxImage.Error, messages.Shown.Single().Image );
	}

	[TestMethod]
	public async Task Categories_SaveInvalid_ShowsTheErrorsAndSavesNothing()
	{
		var (vm, service, messages) = await CategoriesAsync( "Naam is verplicht.", "Naam bestaat al." );
		vm.AddCategoryCommand.Execute( null );

		await vm.SaveCategoryCommand.ExecuteAsync( null );

		Assert.AreEqual( "Naam is verplicht.\nNaam bestaat al.", messages.Shown.Single().Text );
		service.Verify( s => s.InsertNewCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Never );
		Assert.IsTrue( vm.HasUnsavedChanges, "The new category is still there to correct." );
	}

	[TestMethod]
	public async Task Categories_SaveExisting_KeepsItSelected()
	{
		var (vm, service, _) = await CategoriesAsync();
		service.Setup( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask );
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 2 );

		vm.SelectedItem.CategoryName = "Lindehout 2 mm";
		await vm.SaveCategoryCommand.ExecuteAsync( null );

		Assert.AreEqual( 2, vm.SelectedItem?.CategoryId, "The saved category stays selected after the reload." );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}
	#endregion

	#region Storage locations
	private List<StorageLocationModel> _locations = null!;

	private async Task<(StorageLocationPageViewModel Vm, Mock<IStorageLocationService> Service, Messages Messages)> LocationsAsync()
	{
		_locations =
		[
			new() { StorageId = 1, ParentId = 0, StorageName = "Werkplaats" },
			new() { StorageId = 2, ParentId = 1, StorageName = "Kast A" }
		];
		var service = new Mock<IStorageLocationService>();
		service.Setup( s => s.GetAllStorageLocationsAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => _locations.Select( l => new StorageLocationModel { StorageId = l.StorageId, ParentId = l.ParentId, StorageName = l.StorageName } ).ToList() );
		var vm = new StorageLocationPageViewModel( service.Object, Validator<StorageLocationModel>().Object );
		var messages = new Messages();
		messages.Attach( vm );
		await WaitUntilAsync( () => vm.StorageLocationTree.Count > 0 && !vm.IsLoading );
		return (vm, service, messages);
	}

	[TestMethod]
	public async Task Locations_DeleteConfirmedDeclinedAndInUse()
	{
		var (vm, service, messages) = await LocationsAsync();
		service.Setup( s => s.DeleteStorageLocationAsync( 1, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new EntityInUseException( "In gebruik." ) );
		service.Setup( s => s.DeleteStorageLocationAsync( 2, It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask ).Callback( () => _locations.RemoveAll( l => l.StorageId == 2 ) );

		messages.Answer = false;
		vm.SelectedItem = vm.Items.Single( l => l.StorageId == 2 );
		await vm.DeleteCommand.ExecuteAsync( null );
		service.Verify( s => s.DeleteStorageLocationAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never, "Declined." );

		messages.Answer = true;
		vm.SelectedItem = vm.Items.Single( l => l.StorageId == 1 );
		await vm.DeleteCommand.ExecuteAsync( null );
		Assert.AreEqual( "In gebruik.", messages.Shown.Single().Text );

		vm.SelectedItem = vm.Items.Single( l => l.StorageId == 2 );
		await vm.DeleteCommand.ExecuteAsync( null );
		Assert.IsFalse( vm.Items.Any( l => l.StorageId == 2 ) );
		StringAssert.Contains( messages.Confirmations.Last(), "Kast A" );
	}

	[TestMethod]
	public async Task Locations_SaveExisting_KeepsItSelected()
	{
		var (vm, service, _) = await LocationsAsync();
		service.Setup( s => s.UpdateStorageLocationAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask );
		vm.SelectedItem = vm.Items.Single( l => l.StorageId == 2 );

		vm.SelectedItem.StorageName = "Kast B";
		await vm.SaveStorageLocationCommand.ExecuteAsync( null );

		Assert.AreEqual( 2, vm.SelectedItem?.StorageId );
	}
	#endregion

	#region Work types
	private List<WorkTypeModel> _workTypes = null!;

	private async Task<(WorkTypePageViewModel Vm, Mock<IWorkTypeService> Service, Messages Messages)> WorkTypesAsync()
	{
		_workTypes =
		[
			new() { WorktypeId = 1, ParentId = null, WorktypeName = "Romp" },
			new() { WorktypeId = 2, ParentId = 1, WorktypeName = "Gangen leggen" }
		];
		var service = new Mock<IWorkTypeService>();
		service.Setup( s => s.GetAllWorkTypesAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => _workTypes.Select( w => new WorkTypeModel { WorktypeId = w.WorktypeId, ParentId = w.ParentId, WorktypeName = w.WorktypeName } ).ToList() );
		var vm = new WorkTypePageViewModel( service.Object, Validator<WorkTypeModel>().Object );
		var messages = new Messages();
		messages.Attach( vm );
		await WaitUntilAsync( () => vm.WorkTypeTree.Count > 0 && !vm.IsLoading );
		return (vm, service, messages);
	}

	[TestMethod]
	public async Task WorkTypes_DeleteConfirmedDeclinedAndInUse()
	{
		var (vm, service, messages) = await WorkTypesAsync();
		service.Setup( s => s.DeleteWorkTypeAsync( 1, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new EntityInUseException( "In gebruik." ) );
		service.Setup( s => s.DeleteWorkTypeAsync( 2, It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask ).Callback( () => _workTypes.RemoveAll( w => w.WorktypeId == 2 ) );

		messages.Answer = false;
		vm.SelectedItem = vm.Items.Single( w => w.WorktypeId == 2 );
		await vm.DeleteCommand.ExecuteAsync( null );
		service.Verify( s => s.DeleteWorkTypeAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never, "Declined." );

		messages.Answer = true;
		vm.SelectedItem = vm.Items.Single( w => w.WorktypeId == 1 );
		await vm.DeleteCommand.ExecuteAsync( null );
		Assert.AreEqual( "In gebruik.", messages.Shown.Single().Text );

		vm.SelectedItem = vm.Items.Single( w => w.WorktypeId == 2 );
		await vm.DeleteCommand.ExecuteAsync( null );
		Assert.IsFalse( vm.Items.Any( w => w.WorktypeId == 2 ) );
	}

	[TestMethod]
	public async Task WorkTypes_SaveExisting_KeepsItSelected()
	{
		var (vm, service, _) = await WorkTypesAsync();
		service.Setup( s => s.UpdateWorkTypeAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask );
		vm.SelectedItem = vm.Items.Single( w => w.WorktypeId == 2 );

		vm.SelectedItem.WorktypeName = "Gangen leggen en schuren";
		await vm.SaveWorkTypeCommand.ExecuteAsync( null );

		Assert.AreEqual( 2, vm.SelectedItem?.WorktypeId );
	}
	#endregion
}
