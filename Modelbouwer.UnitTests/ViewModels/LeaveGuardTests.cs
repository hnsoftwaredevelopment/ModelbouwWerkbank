using System.Windows;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-315: every screen asks before the menu opens another screen while there are unsaved changes.</summary>
[TestClass]
public class LeaveGuardTests
{
	private Mock<ICategoryService> _service = null!;
	private readonly List<string> _questions = [ ];
	private readonly List<string> _messages = [ ];
	private UnsavedChoice _answer;
	private int _left;

	private async Task<CategoryPageViewModel> CreateAsync( params string [ ] validationErrors )
	{
		_service = new Mock<ICategoryService>();
		_service.Setup( s => s.GetAllCategorysAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( () =>
		[
			new() { CategoryId = 1, CategoryName = "Hout" },
			new() { CategoryId = 3, CategoryName = "Lijm" }
		] );
		_service.Setup( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask );

		var result = new ValidationResult();
		result.Errors.AddRange( validationErrors );
		var validator = new Mock<IEntityValidator<CategoryModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<CategoryModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( result );

		var vm = new CategoryPageViewModel( _service.Object, validator.Object )
		{
			AskUnsaved = text => { _questions.Add( text ); return _answer; },
			ShowMessage = ( text, _ ) => _messages.Add( text )
		};
		await WaitUntilAsync( () => vm.Items.Count == 2 && !vm.IsLoading );
		return vm;
	}

	private async Task<CategoryPageViewModel> EditedAsync( params string [ ] validationErrors )
	{
		var vm = await CreateAsync( validationErrors );
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 3 );
		vm.SelectedItem.CategoryName = "Lijm en kit";
		Assert.IsTrue( vm.HasUnsavedChanges );
		return vm;
	}

	[TestMethod]
	public async Task NoChanges_LeavesWithoutAsking()
	{
		var vm = await CreateAsync();

		Assert.IsTrue( vm.ConfirmLeave( () => _left++ ) );
		Assert.AreEqual( 0, _questions.Count );
	}

	[TestMethod]
	public async Task Changes_Cancel_StaysAndKeepsTheChanges()
	{
		var vm = await EditedAsync();
		_answer = UnsavedChoice.Cancel;

		Assert.IsFalse( vm.ConfirmLeave( () => _left++ ) );
		Assert.AreEqual( 1, _questions.Count );
		Assert.IsTrue( vm.HasUnsavedChanges );
		Assert.AreEqual( 0, _left );
	}

	[TestMethod]
	public async Task Changes_Discard_LeavesWithoutSaving()
	{
		var vm = await EditedAsync();
		_answer = UnsavedChoice.Discard;

		Assert.IsTrue( vm.ConfirmLeave( () => _left++ ) );
		_service.Verify( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task Changes_Save_SavesThenLeaves()
	{
		var vm = await EditedAsync();
		_answer = UnsavedChoice.Save;

		Assert.IsFalse( vm.ConfirmLeave( () => _left++ ), "The screen opens the next screen itself after the save." );
		await WaitUntilAsync( () => _left == 1 );

		_service.Verify( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Once );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Changes_SaveRefused_StaysToCorrect()
	{
		var vm = await EditedAsync( "Naam is verplicht." );
		_answer = UnsavedChoice.Save;

		Assert.IsFalse( vm.ConfirmLeave( () => _left++ ) );
		await WaitUntilAsync( () => _messages.Count == 1 );
		await Task.Delay( 30 );

		Assert.AreEqual( 0, _left );
		Assert.IsTrue( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task SaveRefused_WhileAnotherRowIsSelected_StillStays()
	{
		var validation = new TaskCompletionSource<ValidationResult>();
		var vm = await EditedAsync();
		var validator = new Mock<IEntityValidator<CategoryModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<CategoryModel>(), It.IsAny<CancellationToken>() ) ).Returns( validation.Task );
		typeof( EntityPageViewModel<CategoryModel> ).GetField( "Validator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance )!.SetValue( vm, validator.Object );
		_answer = UnsavedChoice.Save;

		Assert.IsFalse( vm.ConfirmLeave( () => _left++ ) );
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 1 ); // resets the unsaved flag while validating
		var refused = new ValidationResult();
		refused.Errors.Add( "Naam bestaat al." );
		validation.SetResult( refused );
		await WaitUntilAsync( () => _messages.Count == 1 );
		await Task.Delay( 30 );

		Assert.AreEqual( 0, _left, "A refused save never leaves the screen." );
	}

	[TestMethod]
	public async Task SecondSave_WhileValidating_IsIgnored()
	{
		var validation = new TaskCompletionSource<ValidationResult>();
		var vm = await EditedAsync();
		var validator = new Mock<IEntityValidator<CategoryModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<CategoryModel>(), It.IsAny<CancellationToken>() ) ).Returns( validation.Task );
		typeof( EntityPageViewModel<CategoryModel> ).GetField( "Validator", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance )!.SetValue( vm, validator.Object );
		_answer = UnsavedChoice.Save;

		vm.ConfirmLeave( () => _left++ );
		Assert.IsTrue( vm.IsSaving, "Busy from the validation on." );
		Assert.IsFalse( vm.ConfirmLeave( () => _left++ ), "A second leave while saving stays without asking." );
		Assert.AreEqual( 1, _questions.Count );

		validation.SetResult( new ValidationResult() );
		await WaitUntilAsync( () => _left == 1 );
		_service.Verify( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Once );
	}

	[TestMethod]
	public async Task Navigation_AsksTheScreenBeforeOpeningAnother()
	{
		var vm = await EditedAsync();
		_answer = UnsavedChoice.Cancel;
		var stayed = false;
		Exception? failure = null;

		// A FrameworkElement needs an STA thread
		var thread = new Thread( () =>
		{
			try
			{
				var navigation = new NavigationViewModel( new Mock<IServiceProvider>().Object );
				var screen = new FrameworkElement { DataContext = vm };
				navigation.CurrentView = screen;

				navigation.CurrentView = new object();
				stayed = ReferenceEquals( screen, navigation.CurrentView );
			}
			catch ( Exception ex ) { failure = ex; }
		} );
		thread.SetApartmentState( ApartmentState.STA );
		thread.Start();
		thread.Join();

		Assert.IsNull( failure, failure?.ToString() );
		Assert.IsTrue( stayed, "Cancel keeps the screen with the changes." );
		Assert.AreEqual( 1, _questions.Count );
	}

	[TestMethod]
	public void EveryEntityScreenIsALeaveGuard()
	{
		Assert.IsTrue( typeof( ILeaveGuard ).IsAssignableFrom( typeof( CategoryPageViewModel ) ) );
		Assert.IsTrue( typeof( ILeaveGuard ).IsAssignableFrom( typeof( ProductPageViewModel ) ) );
		Assert.IsTrue( typeof( ILeaveGuard ).IsAssignableFrom( typeof( SupplierPageViewModel ) ) );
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
