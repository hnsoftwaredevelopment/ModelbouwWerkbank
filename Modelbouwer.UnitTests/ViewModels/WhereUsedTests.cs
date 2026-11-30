using System.Globalization;

using Modelbouwer.Converters;
using Modelbouwer.Helpers;
using Modelbouwer.Services;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-149: where used count, list and "go to item".</summary>
[TestClass]
[DoNotParallelize]
public class WhereUsedTests
{
	private static readonly MasterDataKind [] MasterTables =
	[
		MasterDataKind.Brand, MasterDataKind.Category, MasterDataKind.ContactType, MasterDataKind.Country,
		MasterDataKind.Currency, MasterDataKind.StorageLocation, MasterDataKind.Supplier, MasterDataKind.Unit,
		MasterDataKind.WorkType, MasterDataKind.Product
	];

	[TestInitialize]
	public void Init() => ItemNavigator.Clear();

	[TestCleanup]
	public void Cleanup() => ItemNavigator.Clear();

	[TestMethod]
	public void Sources_CoverEveryMasterTable()
	{
		CollectionAssert.AreEquivalent( MasterTables, WhereUsedService.Sources.Keys.ToArray() );
	}

	[TestMethod]
	public void Queries_GroupByMasterAndFilterOnParameter()
	{
		foreach ( var table in MasterTables )
		{
			StringAssert.Contains( WhereUsedService.CountQuery( table ), "GROUP BY u.MasterId" );
			StringAssert.Contains( WhereUsedService.ListQuery( table ), "WHERE u.MasterId = @MasterId" );
		}
	}

	[TestMethod]
	public void Sources_ForTrees_IncludeChildItems()
	{
		foreach ( var kind in new [] { MasterDataKind.Category, MasterDataKind.StorageLocation, MasterDataKind.WorkType } )
			StringAssert.Contains( WhereUsedService.Sources [ kind ], $"CONVERT('{kind}' USING utf8mb4) COLLATE utf8mb4_general_ci AS Kind, 1 AS IsChild" );
	}

	[TestMethod]
	public void Sources_NeverMixCollationsInUnion()
	{
		// Text built in SQL gets the connection collation and clashes with the table columns (bug found in test).
		foreach ( var (table, sql) in WhereUsedService.Sources )
		{
			Assert.IsFalse( sql.Contains( "CAST(", StringComparison.OrdinalIgnoreCase ), $"{table}: CAST to text" );
			Assert.IsFalse( sql.Contains( "DATE_FORMAT", StringComparison.OrdinalIgnoreCase ), $"{table}: DATE_FORMAT" );
			Assert.IsFalse( sql.Contains( "'Product' AS", StringComparison.Ordinal ), $"{table}: kind without collation" );

			var selects = sql.Split( " UNION ALL " );
			foreach ( var select in selects )
				StringAssert.Contains( select, "COLLATE utf8mb4_general_ci AS Kind", $"{table}: kind without collation" );
		}
	}

	[TestMethod]
	public void DetailColumns_OnlyThoseWithValuesAreShown()
	{
		List<WhereUsedItemModel> usages =
		[
			new() { Kind = MasterDataKind.Product, SupplierProductNumber = "ABC-1" },
			new() { Kind = MasterDataKind.Order, OrderDate = new DateTime( 2025, 4, 13 ) }
		];

		var visible = Modelbouwer.Views.WhereUsedWindow.VisibleDetailColumns( usages ).Where( c => c.Visible ).Select( c => c.MappingName ).ToList();

		CollectionAssert.AreEquivalent( new [] { nameof( WhereUsedItemModel.SupplierProductNumber ), nameof( WhereUsedItemModel.OrderDate ) }, visible );
	}

	[TestMethod]
	public void DetailColumns_EmptyTextDoesNotShowColumn()
	{
		// Bug found in test: NULL from the database arrived as "" and showed Contactpersoon for every master table.
		List<WhereUsedItemModel> usages = [ new() { Kind = MasterDataKind.Product, ContactName = "", SupplierProductNumber = " " } ];

		var visible = Modelbouwer.Views.WhereUsedWindow.VisibleDetailColumns( usages ).Where( c => c.Visible ).ToList();

		Assert.AreEqual( 0, visible.Count );
	}

	[TestMethod]
	public void OptionalText_NullAndEmptyBecomeNull()
	{
		Assert.IsNull( WhereUsedService.OptionalText( DBNull.Value ) );
		Assert.IsNull( WhereUsedService.OptionalText( null ) );
		Assert.IsNull( WhereUsedService.OptionalText( "" ) );
		Assert.AreEqual( "Ron", WhereUsedService.OptionalText( "Ron" ) );
	}

	[TestMethod]
	public void KindText_ChildLinesUseChildText()
	{
		Assert.AreEqual( Lang.WhereUsedKindChild, WhereUsedService.KindText( MasterDataKind.Category, true ) );
		Assert.AreEqual( Lang.WhereUsedKindProduct, WhereUsedService.KindText( MasterDataKind.Product, false ) );
	}

	[TestMethod]
	public void UsageCountConverter_ShowsCountZeroOrNothing()
	{
		var converter = new UsageCountConverter();
		IReadOnlyDictionary<int, int> counts = new Dictionary<int, int> { [ 3 ] = 7 };

		Assert.AreEqual( "7", converter.Convert( [ 3, counts ], typeof( string ), null!, CultureInfo.InvariantCulture ) );
		Assert.AreEqual( "0", converter.Convert( [ 4, counts ], typeof( string ), null!, CultureInfo.InvariantCulture ) );
		Assert.AreEqual( string.Empty, converter.Convert( [ 0, counts ], typeof( string ), null!, CultureInfo.InvariantCulture ) );
	}

	[TestMethod]
	public void UsedColumn_IsLeftOutOfExports()
	{
		Assert.IsTrue( ExportHeaders.IsNotExported( ExportHeaders.WhereUsedColumn ) );
		Assert.IsFalse( ExportHeaders.IsNotExported( "BrandName" ) );
	}

	[TestMethod]
	public async Task Reload_LoadsUsageCounts_WithoutMarkingChanges()
	{
		var whereUsed = new Mock<IWhereUsedService>();
		whereUsed.Setup( s => s.GetUsageCountsAsync( MasterDataKind.Brand, It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( new Dictionary<int, int> { [ 1 ] = 5 } );

		var viewModel = CreateBrandViewModel( whereUsed.Object, Brands() );

		await WaitUntilAsync( () => viewModel.UsageCounts?.Count == 1 );
		Assert.AreEqual( 5, viewModel.UsageCounts! [ 1 ] );
		Assert.IsFalse( viewModel.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Reload_WhenCountFails_KeepsScreenWorking()
	{
		var whereUsed = new Mock<IWhereUsedService>();
		whereUsed.Setup( s => s.GetUsageCountsAsync( It.IsAny<MasterDataKind>(), It.IsAny<CancellationToken>() ) )
			.ThrowsAsync( new InvalidOperationException( "db down" ) );

		var viewModel = CreateBrandViewModel( whereUsed.Object, Brands() );

		await WaitUntilAsync( () => viewModel.Items.Count == 2 && !viewModel.IsLoading );
		await Task.Delay( 50 );
		Assert.IsNull( viewModel.LastAsyncError );
		Assert.IsNull( viewModel.UsageCounts );
	}

	[TestMethod]
	public async Task PendingRequest_SelectsItemAfterLoading()
	{
		ItemNavigator.Request( MasterDataKind.Brand, 2 );

		var viewModel = CreateBrandViewModel( new Mock<IWhereUsedService>().Object, Brands() );

		await WaitUntilAsync( () => viewModel.SelectedItem?.BrandId == 2 );
		Assert.IsFalse( ItemNavigator.TryTake( MasterDataKind.Brand, out _ ) );
	}

	[TestMethod]
	public void UsageCountConverter_UnknownCountShowsNothing()
	{
		var converter = new UsageCountConverter();

		Assert.AreEqual( string.Empty, converter.Convert( [ 3, null! ], typeof( string ), null!, CultureInfo.InvariantCulture ) );
	}

	[TestMethod]
	public async Task Reload_OlderCountFinishingLast_DoesNotOverwriteNewerCount()
	{
		var older = new TaskCompletionSource<Dictionary<int, int>>();
		var whereUsed = new Mock<IWhereUsedService>();
		whereUsed.SetupSequence( s => s.GetUsageCountsAsync( MasterDataKind.Brand, It.IsAny<CancellationToken>() ) )
			.Returns( older.Task )
			.ReturnsAsync( new Dictionary<int, int> { [ 1 ] = 9 } );

		var viewModel = CreateBrandViewModel( whereUsed.Object, Brands() );
		await WaitUntilAsync( () => viewModel.Items.Count == 2 && !viewModel.IsLoading );

		await viewModel.ReloadCommand.ExecuteAsync( null );
		older.SetResult( new Dictionary<int, int> { [ 1 ] = 1 } );
		await Task.Delay( 50 );

		Assert.AreEqual( 9, viewModel.UsageCounts! [ 1 ] );
	}

	[TestMethod]
	public async Task PendingRequest_IsConsumedByFailedLoad()
	{
		ItemNavigator.Request( MasterDataKind.Brand, 2 );
		var brandService = new Mock<IBrandService>();
		brandService.SetupSequence( s => s.GetAllBrandsAsync( It.IsAny<CancellationToken>() ) )
			.ThrowsAsync( new InvalidOperationException( "db down" ) )
			.ReturnsAsync( Brands() );
		var viewModel = new BrandPageViewModel( brandService.Object, new Mock<IEntityValidator<BrandModel>>().Object, new Mock<IWhereUsedService>().Object );
		await WaitUntilAsync( () => viewModel.LastAsyncError != null );

		await viewModel.ReloadCommand.ExecuteAsync( null );

		Assert.AreEqual( 1, viewModel.SelectedItem?.BrandId, "A later reload must not apply the old request." );
	}

	[TestMethod]
	public async Task ShowWhereUsed_OpenLine_RequestsNavigation()
	{
		var target = new WhereUsedItemModel { Kind = MasterDataKind.Product, TargetId = 42 };
		var whereUsed = new Mock<IWhereUsedService>();
		whereUsed.Setup( s => s.GetUsagesAsync( MasterDataKind.Brand, 1, It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( [ target ] );

		var viewModel = CreateBrandViewModel( whereUsed.Object, Brands() );
		await WaitUntilAsync( () => viewModel.Items.Count == 2 );

		string? shownName = null;
		viewModel.ShowWhereUsedDialog = ( name, usages ) => { shownName = name; return usages.Single(); };
		MasterDataKind? requested = null;
		void OnRequested( MasterDataKind kind ) => requested = kind;
		ItemNavigator.Requested += OnRequested;
		try
		{
			await viewModel.ShowWhereUsedCommand.ExecuteAsync( viewModel.Items.First( b => b.BrandId == 1 ) );
		}
		finally
		{
			ItemNavigator.Requested -= OnRequested;
		}

		Assert.AreEqual( "Revell", shownName );
		Assert.AreEqual( MasterDataKind.Product, requested );
		Assert.IsTrue( ItemNavigator.TryTake( MasterDataKind.Product, out var id ) );
		Assert.AreEqual( 42, id );
	}

	[TestMethod]
	public async Task ShowWhereUsed_NewItem_DoesNothing()
	{
		var whereUsed = new Mock<IWhereUsedService>();
		var viewModel = CreateBrandViewModel( whereUsed.Object, Brands() );
		await WaitUntilAsync( () => viewModel.Items.Count == 2 );
		viewModel.ShowWhereUsedDialog = ( _, _ ) => throw new AssertFailedException( "Dialog must not open." );

		await viewModel.ShowWhereUsedCommand.ExecuteAsync( new BrandModel { BrandId = 0, BrandName = "New" } );

		whereUsed.Verify( s => s.GetUsagesAsync( It.IsAny<MasterDataKind>(), It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	private static List<BrandModel> Brands() =>
	[
		new BrandModel { BrandId = 1, BrandName = "Revell" },
		new BrandModel { BrandId = 2, BrandName = "Tamiya" }
	];

	private static BrandPageViewModel CreateBrandViewModel( IWhereUsedService whereUsed, List<BrandModel> brands )
	{
		var brandService = new Mock<IBrandService>();
		brandService.Setup( s => s.GetAllBrandsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( brands );
		var validator = new Mock<IEntityValidator<BrandModel>>();
		return new BrandPageViewModel( brandService.Object, validator.Object, whereUsed );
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
