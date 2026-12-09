using System.Windows;

using Syncfusion.UI.Xaml.TreeGrid;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-359: rearranging a tree by dragging; saved at once, never under itself.</summary>
[TestClass]
public class TreeMoveTests
{
	// Hout (1) > Lindehout (2) > Lindehout 2 mm (4); Lijm (3)
	private List<CategoryModel> _stored = null!;
	private Mock<ICategoryService> _service = null!;
	private readonly List<Dictionary<string, object?>> _updates = [ ];
	private readonly List<string> _messages = [ ];

	private async Task<CategoryPageViewModel> CreateAsync()
	{
		_stored =
		[
			new() { CategoryId = 1, ParentId = null, CategoryName = "Hout" },
			new() { CategoryId = 2, ParentId = 1, CategoryName = "Lindehout" },
			new() { CategoryId = 3, ParentId = 0, CategoryName = "Lijm" },
			new() { CategoryId = 4, ParentId = 2, CategoryName = "Lindehout 2 mm" }
		];
		_service = new Mock<ICategoryService>();
		_service.Setup( s => s.GetAllCategorysAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => _stored.Select( c => new CategoryModel { CategoryId = c.CategoryId, ParentId = c.ParentId, CategoryName = c.CategoryName } ).ToList() );
		_service.Setup( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.Callback( ( Dictionary<string, object?> p, CancellationToken _ ) =>
			{
				_updates.Add( p );
				var row = _stored.Single( c => c.CategoryId == (int)p [ $"@{DBNames.CategoryFieldNameId}" ]! );
				row.ParentId = (int?)p [ $"@{DBNames.CategoryFieldNameParentId}" ];
			} )
			.Returns( Task.CompletedTask );

		var validator = new Mock<IEntityValidator<CategoryModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<CategoryModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );
		var vm = new CategoryPageViewModel( _service.Object, validator.Object ) { ShowMessage = ( text, _ ) => _messages.Add( text ) };
		await WaitUntilAsync( () => vm.Items.Count == 4 && !vm.IsLoading );
		return vm;
	}

	private static CategoryModel Item( CategoryPageViewModel vm, int id ) => vm.Items.Single( c => c.CategoryId == id );

	[TestMethod]
	public async Task NeverUnderItselfOrItsOwnSubItems()
	{
		var vm = await CreateAsync();

		Assert.IsFalse( vm.CanMove( Item( vm, 1 ), Item( vm, 1 ) ), "under itself" );
		Assert.IsFalse( vm.CanMove( Item( vm, 1 ), Item( vm, 2 ) ), "under its child" );
		Assert.IsFalse( vm.CanMove( Item( vm, 1 ), Item( vm, 4 ) ), "under its grandchild" );
		Assert.IsFalse( vm.CanMove( Item( vm, 2 ), Item( vm, 1 ) ), "already there" );
		Assert.IsFalse( vm.CanMove( Item( vm, 3 ), null ), "already at the top level (ParentId 0)" );

		Assert.IsTrue( vm.CanMove( Item( vm, 3 ), Item( vm, 4 ) ) );
		Assert.IsTrue( vm.CanMove( Item( vm, 4 ), null ) );
		Assert.IsTrue( vm.CanMove( Item( vm, 2 ), Item( vm, 3 ) ) );
	}

	[TestMethod]
	public async Task Move_SavesAtOnce_AndKeepsTheItemSelected()
	{
		var vm = await CreateAsync();

		Assert.IsTrue( await vm.MoveAsync( Item( vm, 2 ), Item( vm, 3 ) ) );

		Assert.AreEqual( 3, _updates.Single() [ $"@{DBNames.CategoryFieldNameParentId}" ] );
		Assert.AreEqual( 3, Item( vm, 2 ).ParentId, "Reloaded from the database." );
		Assert.AreEqual( 2, vm.SelectedItem?.CategoryId );
		Assert.IsFalse( vm.HasUnsavedChanges );
		CollectionAssert.AreEquivalent( new [ ] { 2 }, vm.CategoryTree.Single( c => c.CategoryId == 3 ).Children.Select( c => c.CategoryId ).ToArray(), "Its sub items move along." );
		Assert.AreEqual( 4, vm.CategoryTree.Single( c => c.CategoryId == 3 ).Children.Single().Children.Single().CategoryId );
	}

	[TestMethod]
	public async Task Move_ToTheTopLevel_StoresNoParent()
	{
		var vm = await CreateAsync();

		Assert.IsTrue( await vm.MoveAsync( Item( vm, 4 ), null ) );

		Assert.IsNull( _updates.Single() [ $"@{DBNames.CategoryFieldNameParentId}" ] );
		Assert.IsTrue( vm.CategoryTree.Any( c => c.CategoryId == 4 ) );
	}

	[TestMethod]
	public async Task Move_WithUnsavedChanges_AsksToSaveFirst()
	{
		var vm = await CreateAsync();
		vm.SelectedItem = Item( vm, 3 );
		vm.SelectedItem.CategoryName = "Lijm en kit";

		Assert.IsFalse( await vm.MoveAsync( Item( vm, 2 ), Item( vm, 3 ) ) );

		Assert.AreEqual( Lang.TreeMoveSaveFirst, _messages.Single() );
		Assert.AreEqual( 0, _updates.Count );
	}

	[TestMethod]
	public async Task Move_RefusedByTheDatabase_PutsItBack()
	{
		var vm = await CreateAsync();
		_service.Setup( s => s.UpdateCategoryAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).ThrowsAsync( new InvalidOperationException( "db" ) );

		Assert.IsFalse( await vm.MoveAsync( Item( vm, 2 ), Item( vm, 3 ) ) );

		Assert.AreEqual( 1, Item( vm, 2 ).ParentId );
		StringAssert.Contains( _messages.Single(), "db" );
		Assert.IsFalse( vm.IsSaving );
	}

	[TestMethod]
	public void DropPlace_GivesTheNewParent()
	{
		var target = new object();
		var targetParent = new object();

		Assert.IsTrue( TreeGridDragMove.TryGetNewParent( target, targetParent, DropPosition.DropAsChild, out var p ) );
		Assert.AreSame( target, p, "on a row: under that row" );

		Assert.IsTrue( TreeGridDragMove.TryGetNewParent( target, targetParent, DropPosition.DropBelow, out p ) );
		Assert.AreSame( targetParent, p, "next to a row: same parent" );

		Assert.IsTrue( TreeGridDragMove.TryGetNewParent( target, null, DropPosition.DropAbove, out p ) );
		Assert.IsNull( p, "next to a top-level row: top level" );

		Assert.IsFalse( TreeGridDragMove.TryGetNewParent( target, targetParent, DropPosition.None, out _ ) );
	}

	[TestMethod]
	public void OnlyTheTreeScreensSupportMoving()
	{
		Assert.IsTrue( typeof( ITreeMoveTarget ).IsAssignableFrom( typeof( WorkTypePageViewModel ) ) );
		var source = File.ReadAllText( Path.Combine( RepositoryRoot(), "Modelbouwer", "ViewModels", "StorageLocationPageViewModel.cs" ) );
		StringAssert.Contains( source, "protected override bool SupportsMove => true;" );
		foreach ( var view in new [ ] { "CategoryView", "StorageLocationView", "WorkTypeView" } )
			StringAssert.Contains( File.ReadAllText( Path.Combine( RepositoryRoot(), "Modelbouwer", "Views", $"{view}.xaml" ) ), "hlp:TreeGridDragMove.IsEnabled=\"True\"", view );
	}

	private static string RepositoryRoot()
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
			directory = Directory.GetParent( directory )?.FullName;
		return directory ?? throw new DirectoryNotFoundException( "Could not locate repository root." );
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
