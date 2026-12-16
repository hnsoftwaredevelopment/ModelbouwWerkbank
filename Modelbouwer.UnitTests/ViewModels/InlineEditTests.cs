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
				_updated.Add( (string?)p [ NameKey ] );
				return Task.CompletedTask;
			} );

		var validator = new Mock<IEntityValidator<BrandModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<BrandModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );

		var vm = new BrandPageViewModel( service.Object, validator.Object ) { ShowMessage = ( text, _ ) => _messages.Add( text ) };
		( (IInlineEditSource)vm ).InlineEditRequested += ( _, item ) => _editRequests.Add( item );
		await WaitUntilAsync( () => vm.Items.Count == 2 && !vm.IsLoading );
		return vm;
	}

	private static IInlineEditSource Inline( BrandPageViewModel vm ) => vm;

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
	public void OtherScreens_DoNotEditInTheList()
	{
		var service = new Mock<ICategoryService>();
		service.Setup( s => s.GetAllCategorysAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		var vm = new CategoryPageViewModel( service.Object, new Mock<IEntityValidator<CategoryModel>>().Object );
		var requests = 0;
		( (IInlineEditSource)vm ).InlineEditRequested += ( _, _ ) => requests++;

		vm.AddCommand.Execute( null );

		Assert.AreEqual( 0, requests );
		Assert.IsFalse( vm.RenameCommand.CanExecute( null ) );
	}

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		for ( var i = 0; i < 100 && !condition(); i++ )
			await Task.Delay( 20 );
	}
}
