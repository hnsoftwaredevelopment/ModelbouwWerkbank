using System.Windows;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-384: adding and renaming a brand in the list itself, without the detail panel.</summary>
[TestClass]
public class InlineEditTests
{
	private readonly List<BrandModel> _database = [ ];
	private readonly List<string?> _inserted = [ ];
	private readonly List<string?> _updated = [ ];
	private readonly List<string> _messages = [ ];
	private readonly List<object> _editRequests = [ ];
	private bool _updateFails;
	private bool _validationFails;

	private static string NameKey => $"@{DBNames.BrandFieldNameName}";

	private async Task<BrandPageViewModel> CreateAsync()
	{
		_database.AddRange( [ new() { BrandId = 1, BrandName = "Revell" }, new() { BrandId = 2, BrandName = "Tamiya" } ] );

		var service = new Mock<IBrandService>();
		service.Setup( s => s.GetAllBrandsAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => _database.Select( b => new BrandModel { BrandId = b.BrandId, BrandName = b.BrandName } ).ToList() );
		service.Setup( s => s.InsertNewBrandAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( ( Dictionary<string, object?> p, CancellationToken _ ) =>
			{
				var name = (string?)p [ NameKey ];
				_inserted.Add( name );
				var id = _database.Max( b => b.BrandId ) + 1;
				_database.Add( new BrandModel { BrandId = id, BrandName = name ?? "" } );
				return id;
			} );
		service.Setup( s => s.UpdateBrandAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.Returns( ( Dictionary<string, object?> p, CancellationToken _ ) =>
			{
				if ( _updateFails )
					throw new InvalidOperationException( "The database refused the update." );

				_updated.Add( (string?)p [ NameKey ] );
				var row = _database.Single( b => b.BrandId == (int)p [ $"@{DBNames.BrandFieldNameId}" ]! );
				row.BrandName = (string?)p [ NameKey ] ?? "";
				return Task.CompletedTask;
			} );

		var validator = new Mock<IEntityValidator<BrandModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<BrandModel>(), It.IsAny<CancellationToken>() ) )
			.Returns( () => _validationFails
				? Task.FromException<ValidationResult>( new InvalidOperationException( "No connection." ) )
				: Task.FromResult( new ValidationResult() ) );

		var vm = new BrandPageViewModel( service.Object, validator.Object ) { ShowMessage = ( text, _ ) => _messages.Add( text ) };
		( (IInlineEditSource)vm ).InlineEditRequested += ( _, item ) => _editRequests.Add( item );
		await WaitUntilAsync( () => vm.Items.Count == 2 && !vm.IsLoading );
		return vm;
	}

	private static IInlineEditSource Inline( IInlineEditSource vm ) => vm;

	[TestMethod]
	public async Task Add_PutsAnEmptyLineInTheListAndOpensItsName()
	{
		var vm = await CreateAsync();

		vm.AddCommand.Execute( null );

		var added = vm.Items.Single( b => b.BrandId == 0 );
		Assert.AreSame( added, vm.SelectedItem );
		Assert.AreSame( added, _editRequests.Single(), "The list opens the name cell of the new line." );
		Assert.IsFalse( vm.RenameCommand.CanExecute( null ), "A line that is not saved yet cannot be renamed." );
	}

	[TestMethod]
	public async Task Enter_OnANewName_SavesItAndSelectsIt()
	{
		var vm = await CreateAsync();
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		Inline( vm ).BeginInlineEdit( added );
		added.BrandName = "  Airfix ";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( "Airfix", _inserted.Single(), "The name is saved without spaces around it." );
		Assert.AreEqual( "Airfix", vm.SelectedItem?.BrandName );
		Assert.AreEqual( 3, vm.SelectedItem?.BrandId, "After the reload the saved brand is selected." );
		Assert.IsFalse( vm.Items.Any( b => b.BrandId == 0 ) );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Enter_OnAnEmptyNewLine_RemovesItAndSelectsWhatWasSelected()
	{
		var vm = await CreateAsync();
		var before = vm.Items.Single( b => b.BrandId == 2 );
		vm.SelectedItem = before;
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.IsFalse( vm.Items.Contains( added ) );
		Assert.AreSame( before, vm.SelectedItem );
		Assert.AreEqual( 0, _inserted.Count );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Enter_OnANewNameThatExists_CancelsTheLineAndSelectsTheExistingOne()
	{
		var vm = await CreateAsync();
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		added.BrandName = "tamiya ";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.IsFalse( vm.Items.Contains( added ) );
		Assert.AreEqual( 2, vm.SelectedItem?.BrandId, "The brand that already exists is selected (KAN-384)." );
		Assert.AreEqual( 0, _inserted.Count );
		Assert.AreEqual( 0, _messages.Count, "No message: the existing line is shown instead." );
	}

	[TestMethod]
	public async Task Escape_OnANewLine_RemovesIt()
	{
		var vm = await CreateAsync();
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		added.BrandName = "Air";

		Inline( vm ).CancelInlineEdit( added );

		Assert.IsFalse( vm.Items.Contains( added ) );
		Assert.AreEqual( 2, vm.Items.Count );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Rename_OpensTheSelectedLine_AndEnterSavesTheNewName()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		vm.SelectedItem = revell;

		Assert.IsTrue( vm.RenameCommand.CanExecute( null ) );
		vm.RenameCommand.Execute( null );
		Assert.AreSame( revell, _editRequests.Single() );

		Inline( vm ).BeginInlineEdit( revell );
		revell.BrandName = "Revell Germany";
		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( revell ) );

		Assert.AreEqual( "Revell Germany", _updated.Single() );
		Assert.AreEqual( 1, vm.SelectedItem?.BrandId );
	}

	[TestMethod]
	public async Task Rename_ToANameThatExists_KeepsTheCellOpen_AndEscapeRestoresTheName()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );
		revell.BrandName = "TAMIYA";

		Assert.IsFalse( await Inline( vm ).CommitInlineEditAsync( revell ), "The cell stays open to correct the name (KAN-384)." );
		StringAssert.Contains( _messages.Single(), "TAMIYA" );
		Assert.AreEqual( 0, _updated.Count );

		// The list opens the cell again, which reports a new begin (Herbert's test: Escape then showed the refused name)
		Inline( vm ).BeginInlineEdit( revell );
		Inline( vm ).CancelInlineEdit( revell );
		Assert.AreEqual( "Revell", revell.BrandName );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Rename_WithoutChange_SavesNothing()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( revell ) );
		Assert.AreEqual( 0, _updated.Count );
	}

	// ---- CodeRabbit, PR #93 ----

	[TestMethod]
	public async Task Rename_ThatIsSavedAfterTheNextRowStartedItsEdit_IsStillSaved()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		var tamiya = vm.Items.Single( b => b.BrandId == 2 );
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );
		revell.BrandName = "Revell Germany";

		// A click on the next row: the selection moves and that row starts its edit before Revell is committed
		vm.SelectedItem = tamiya;
		Inline( vm ).BeginInlineEdit( tamiya );

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( revell ) );
		Assert.AreEqual( "Revell Germany", _updated.Single() );
		Assert.AreEqual( 1, vm.SelectedItem?.BrandId, "Revell itself was renamed, not the row selected after it." );
		Assert.AreEqual( "Revell Germany", vm.SelectedItem?.BrandName );
		Assert.AreEqual( "Tamiya", vm.Items.Single( b => b.BrandId == 2 ).BrandName );
	}

	[TestMethod]
	public async Task RefusedRename_KeepsItsWarning_WhenTheListSelectsTheLineAgain()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		var tamiya = vm.Items.Single( b => b.BrandId == 2 );
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );
		revell.BrandName = "Revell Germany";
		vm.SelectedItem = tamiya;
		_updateFails = true;

		Assert.IsFalse( await Inline( vm ).CommitInlineEditAsync( revell ) );

		// The list opens the cell of Revell again, which selects that line
		vm.SelectedItem = tamiya;
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );

		Assert.IsTrue( vm.HasUnsavedChanges, "Leaving the screen still warns that the name is not saved." );
	}

	[TestMethod]
	public async Task Rename_WithOnlySpacesAdded_ShowsTheNameAsSavedAgain()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );
		revell.BrandName = " Revell ";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( revell ) );

		Assert.AreEqual( "Revell", revell.BrandName );
		Assert.AreEqual( 0, _updated.Count );
		Assert.IsFalse( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task NewNameThatExists_ButIsHiddenBySearch_ClearsTheSearch()
	{
		var vm = await CreateAsync();
		vm.SearchText = "Rev";
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		added.BrandName = "Tamiya";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( string.Empty, vm.SearchText, "Tamiya is selected, so the search no longer hides it." );
		Assert.AreEqual( 2, vm.SelectedItem?.BrandId );
	}

	[TestMethod]
	public async Task NewName_ThatTheSearchDoesNotMatch_ClearsTheSearchAfterSaving()
	{
		var vm = await CreateAsync();
		vm.SearchText = "Rev";
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		Inline( vm ).BeginInlineEdit( added );
		added.BrandName = "Airfix";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( string.Empty, vm.SearchText, "The saved Airfix stays in sight instead of vanishing behind the search." );
		Assert.AreEqual( "Airfix", vm.SelectedItem?.BrandName );
	}

	[TestMethod]
	public async Task NewName_ThatTheSearchMatches_KeepsTheSearch()
	{
		var vm = await CreateAsync();
		vm.SearchText = "Rev";
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		Inline( vm ).BeginInlineEdit( added );
		added.BrandName = "Revell Germany";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( "Rev", vm.SearchText );
	}

	[TestMethod]
	public async Task Tree_NewSubItem_ThatTheSearchDoesNotMatch_ClearsTheSearchAfterSaving()
	{
		var vm = await CreateTreeAsync();
		vm.SearchText = "Bal";
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 1 );
		vm.AddSubCategoryCommand.Execute( null );
		var added = vm.Items.Single( c => c.CategoryId == 0 );
		added.CategoryName = "Multiplex";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( string.Empty, vm.SearchText );
		Assert.AreEqual( "Multiplex", vm.SelectedItem?.CategoryName );
	}

	[TestMethod]
	public async Task NewNameThatExists_AndIsShown_KeepsTheSearch()
	{
		var vm = await CreateAsync();
		vm.SearchText = "Tam";
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		added.BrandName = "Tamiya";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( "Tam", vm.SearchText );
	}

	[TestMethod]
	public async Task Rename_ThatTheDatabaseRefuses_KeepsTheCellOpenAndTheChangeMarked()
	{
		var vm = await CreateAsync();
		var revell = vm.Items.Single( b => b.BrandId == 1 );
		var tamiya = vm.Items.Single( b => b.BrandId == 2 );
		vm.SelectedItem = revell;
		Inline( vm ).BeginInlineEdit( revell );
		revell.BrandName = "Revell Germany";
		vm.SelectedItem = tamiya;
		_updateFails = true;

		Assert.IsFalse( await Inline( vm ).CommitInlineEditAsync( revell ) );

		Assert.IsTrue( vm.HasUnsavedChanges, "Leaving the screen warns that the name is not saved." );
		Assert.AreEqual( 1, _messages.Count );
	}

	[TestMethod]
	public async Task NewName_WhenTheValidationCannotReachTheDatabase_KeepsTheCellOpenWithAMessage()
	{
		var vm = await CreateAsync();
		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( b => b.BrandId == 0 );
		added.BrandName = "Airfix";
		_validationFails = true;

		Assert.IsFalse( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.IsTrue( vm.Items.Contains( added ), "The new line stays, so it can be saved again." );
		Assert.AreEqual( 0, _inserted.Count );
		Assert.AreEqual( 1, _messages.Count );
		Assert.IsTrue( vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task NewLine_StaysVisibleWhileSearching()
	{
		var vm = await CreateAsync();
		vm.SearchText = "Rev";
		vm.AddCommand.Execute( null );

		Assert.IsTrue( vm.FilterBrand( vm.Items.Single( b => b.BrandId == 0 ) ) );
		Assert.IsFalse( vm.FilterBrand( vm.Items.Single( b => b.BrandId == 2 ) ) );
	}

	[TestMethod]
	public void ScreensWithMoreThanAName_DoNotEditInTheList()
	{
		var service = new Mock<ICurrencyService>();
		service.Setup( s => s.GetAllCurrenciesAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		var vm = new CurrencyPageViewModel( service.Object, new Mock<IEntityValidator<CurrencyModel>>().Object );
		var requests = 0;
		( (IInlineEditSource)vm ).InlineEditRequested += ( _, _ ) => requests++;

		vm.AddCommand.Execute( null );

		Assert.AreEqual( 0, requests );
		Assert.IsFalse( vm.RenameCommand.CanExecute( null ) );
	}

	// ---- The tree screens (KAN-391) ----

	private async Task<CategoryPageViewModel> CreateTreeAsync()
	{
		var categories = new List<CategoryModel>
		{
			new() { CategoryId = 1, CategoryName = "Hout", ParentId = null },
			new() { CategoryId = 2, CategoryName = "Balsa", ParentId = 1 },
			new() { CategoryId = 3, CategoryName = "Lijm", ParentId = null }
		};
		var service = new Mock<ICategoryService>();
		service.Setup( s => s.GetAllCategorysAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => categories.Select( c => new CategoryModel { CategoryId = c.CategoryId, CategoryName = c.CategoryName, ParentId = c.ParentId } ).ToList() );
		service.Setup( s => s.InsertNewCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( ( Dictionary<string, object?> p, CancellationToken _ ) =>
			{
				var name = (string?)p [ $"@{DBNames.CategoryFieldNameName}" ];
				_inserted.Add( name );
				var id = categories.Max( c => c.CategoryId ) + 1;
				categories.Add( new CategoryModel { CategoryId = id, CategoryName = name ?? "", ParentId = (int?)p [ $"@{DBNames.CategoryFieldNameParentId}" ] } );
				return id;
			} );
		var validator = new Mock<IEntityValidator<CategoryModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<CategoryModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );

		var vm = new CategoryPageViewModel( service.Object, validator.Object ) { ShowMessage = ( text, _ ) => _messages.Add( text ) };
		( (IInlineEditSource)vm ).InlineEditRequested += ( _, item ) => _editRequests.Add( item );
		await WaitUntilAsync( () => vm.Items.Count == 3 && !vm.IsLoading );
		return vm;
	}

	[TestMethod]
	public async Task Tree_NewSubItem_AppearsUnderItsParent_AndEscapeTakesItAway()
	{
		var vm = await CreateTreeAsync();
		var hout = vm.Items.Single( c => c.CategoryId == 1 );
		vm.SelectedItem = hout;

		vm.AddSubCategoryCommand.Execute( null );

		var added = vm.Items.Single( c => c.CategoryId == 0 );
		Assert.AreEqual( 1, added.ParentId );
		CollectionAssert.Contains( hout.Children, added, "The new line is in the tree, under its parent." );
		Assert.AreSame( added, _editRequests.Single() );

		Inline( vm ).CancelInlineEdit( added );

		CollectionAssert.DoesNotContain( hout.Children, added );
		Assert.IsFalse( vm.Items.Contains( added ) );
		Assert.AreSame( hout, vm.SelectedItem );
	}

	[TestMethod]
	public async Task Tree_NewMainItem_AppearsAtTheTop_AndEnterSavesIt()
	{
		var vm = await CreateTreeAsync();

		vm.AddCommand.Execute( null );
		var added = vm.Items.Single( c => c.CategoryId == 0 );
		CollectionAssert.Contains( vm.CategoryTree, added );
		added.CategoryName = "Verf";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );
		Assert.AreEqual( "Verf", _inserted.Single() );
		Assert.AreEqual( "Verf", vm.SelectedItem?.CategoryName );
		Assert.IsTrue( vm.CategoryTree.Any( c => c.CategoryName == "Verf" ), "After the reload the tree holds the saved category." );
	}

	[TestMethod]
	public async Task Tree_TheSameNameUnderAnotherParent_IsAllowed()
	{
		var vm = await CreateTreeAsync();
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 3 );
		vm.AddSubCategoryCommand.Execute( null );
		var added = vm.Items.Single( c => c.CategoryId == 0 );
		added.CategoryName = "Balsa";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( "Balsa", _inserted.Single(), "Balsa under Lijm is another category than Balsa under Hout." );
	}

	[TestMethod]
	public async Task Tree_TheSameNameUnderTheSameParent_SelectsTheExistingOne()
	{
		var vm = await CreateTreeAsync();
		vm.SelectedItem = vm.Items.Single( c => c.CategoryId == 1 );
		vm.AddSubCategoryCommand.Execute( null );
		var added = vm.Items.Single( c => c.CategoryId == 0 );
		added.CategoryName = "balsa";

		Assert.IsTrue( await Inline( vm ).CommitInlineEditAsync( added ) );

		Assert.AreEqual( 0, _inserted.Count );
		Assert.AreEqual( 2, vm.SelectedItem?.CategoryId );
		CollectionAssert.DoesNotContain( vm.Items.Single( c => c.CategoryId == 1 ).Children, added );
	}

	[TestMethod]
	public async Task Tree_NoSubItemUnderANewLine()
	{
		var vm = await CreateTreeAsync();
		vm.AddCommand.Execute( null );

		Assert.IsFalse( vm.AddSubCategoryCommand.CanExecute( null ), "A line that is not saved yet gets no sub items." );
	}

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		for ( var i = 0; i < 100 && !condition(); i++ )
			await Task.Delay( 20 );
	}
}
