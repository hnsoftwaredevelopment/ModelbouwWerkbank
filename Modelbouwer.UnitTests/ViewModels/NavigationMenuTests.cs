namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-315: groups that open and close, the active screen, the narrow menu and remembering the layout.</summary>
[TestClass]
public class NavigationMenuTests
{
	private Mock<ISettingsService> _settings = null!;
	private AppSettings _values = null!;
	private readonly List<(string Key, string Value)> _saved = [ ];

	[TestInitialize]
	public void Setup()
	{
		_values = new AppSettings();
		_settings = new Mock<ISettingsService>();
		_settings.Setup( s => s.Settings ).Returns( _values );
		_settings.Setup( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ) )
			.Callback( ( string k, string v ) => _saved.Add( (k, v) ) ).Returns( Task.CompletedTask );
	}

	private NavigationViewModel Create()
	{
		var vm = new NavigationViewModel( new Mock<IServiceProvider>().Object, _settings.Object );
		vm.BuildNavigationItems();
		return vm;
	}

	private static NavigationModel Group( NavigationViewModel vm, string key ) => vm.NavigationItems.Single( i => i.Key == key );

	[TestMethod]
	public void Menu_HasTheGroupsAndScreens()
	{
		var vm = Create();

		CollectionAssert.AreEqual( new [ ] { "Time", "Projects", "Inventory", "MasterData" }, vm.NavigationItems.Select( i => i.Key ).ToArray() );
		CollectionAssert.AreEqual( new [ ] { "Settings", "About" }, vm.FooterItems.Select( i => i.Key ).ToArray() );
		Assert.AreEqual( 10, Group( vm, "MasterData" ).SubItems!.Count );
		Assert.IsFalse( Group( vm, "Projects" ).IsGroup );

		var all = vm.NavigationItems.Concat( vm.FooterItems ).SelectMany( i => i.IsGroup ? i.SubItems!.Prepend( i ) : [ i ] ).ToList();
		Assert.IsTrue( all.All( i => !string.IsNullOrWhiteSpace( i.NavigationItem ) && i.IconKey.StartsWith( "NavIcon.", StringComparison.Ordinal ) ) );
		Assert.IsTrue( all.Where( i => !i.IsGroup ).All( i => i.Command != null && i.ViewType != null ) );
	}

	[TestMethod]
	public void EveryIconExists()
	{
		var path = Path.Combine( AppContext.BaseDirectory, "TestData", "NavigationLineIcons.xaml" );
		var icons = File.ReadAllText( path );
		var vm = Create();

		foreach ( var item in vm.NavigationItems.Concat( vm.FooterItems ).SelectMany( i => i.IsGroup ? i.SubItems!.Prepend( i ) : [ i ] ) )
			StringAssert.Contains( icons, $"x:Key=\"{item.IconKey}\"", item.Key );
	}

	[TestMethod]
	public void FirstStart_AllGroupsOpen()
	{
		var vm = Create();

		Assert.IsTrue( vm.NavigationItems.Where( i => i.IsGroup ).All( i => i.IsExpanded ) );
	}

	[TestMethod]
	public void StoredGroups_AreOpenedAgain()
	{
		_values.NavigationExpandedGroups = "MasterData";

		var vm = Create();

		Assert.IsTrue( Group( vm, "MasterData" ).IsExpanded );
		Assert.IsFalse( Group( vm, "Time" ).IsExpanded );
		Assert.IsFalse( Group( vm, "Inventory" ).IsExpanded );
	}

	[TestMethod]
	public void AllGroupsClosed_StaysClosed()
	{
		_values.NavigationExpandedGroups = "";

		var vm = Create();

		Assert.IsTrue( vm.NavigationItems.Where( i => i.IsGroup ).All( i => !i.IsExpanded ) );
	}

	[TestMethod]
	public void ClosingAGroup_IsRemembered()
	{
		var vm = Create();

		vm.ToggleGroupCommand.Execute( Group( vm, "Inventory" ) );

		Assert.IsFalse( Group( vm, "Inventory" ).IsExpanded );
		Assert.AreEqual( ("NavigationExpandedGroups", "Time,MasterData"), _saved.Last() );
		Assert.AreEqual( "Time,MasterData", _values.NavigationExpandedGroups );
	}

	[TestMethod]
	public void CompactMode_IsRememberedAndAGroupClickWidensTheMenu()
	{
		_values.NavigationExpandedGroups = "";
		var vm = Create();

		vm.ToggleCompactCommand.Execute( null );
		Assert.IsTrue( vm.IsCompact );
		Assert.AreEqual( ("NavigationCompact", "1"), _saved.Last() );

		vm.ToggleGroupCommand.Execute( Group( vm, "Time" ) );

		Assert.IsFalse( vm.IsCompact, "There is no room for the screens of a group in the narrow menu." );
		Assert.IsTrue( Group( vm, "Time" ).IsExpanded );
		CollectionAssert.Contains( _saved, ("NavigationCompact", "0") );
	}

	[TestMethod]
	public void StoredCompactMode_IsUsedAtStart()
	{
		_values.NavigationCompact = true;

		Assert.IsTrue( Create().IsCompact );
	}

	[TestMethod]
	public void ActiveScreen_IsMarkedWithItsGroup()
	{
		var vm = Create();

		vm.UpdateSelection( typeof( CategoryView ) );

		var masterData = Group( vm, "MasterData" );
		Assert.IsTrue( masterData.SubItems!.Single( i => i.Key == "Category" ).IsSelected );
		Assert.AreEqual( 1, vm.NavigationItems.Concat( vm.FooterItems ).SelectMany( i => i.IsGroup ? i.SubItems!.Prepend( i ) : [ i ] ).Count( i => i.IsSelected ) );
		Assert.IsTrue( masterData.ContainsSelection );
		Assert.IsFalse( Group( vm, "Time" ).ContainsSelection );

		vm.UpdateSelection( typeof( ProjectView ) );
		Assert.IsTrue( Group( vm, "Projects" ).IsSelected );
		Assert.IsFalse( masterData.ContainsSelection );
	}

	[TestMethod]
	public void SavingFails_DoesNotBreakTheMenu()
	{
		_settings.Setup( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ) ).ThrowsAsync( new InvalidOperationException( "db" ) );
		var vm = Create();

		vm.ToggleGroupCommand.Execute( Group( vm, "Time" ) );

		Assert.IsFalse( Group( vm, "Time" ).IsExpanded );
	}

	[TestMethod]
	[DataRow( null, null )]
	[DataRow( "", "" )]
	[DataRow( " Time , masterdata ", "Time|masterdata" )]
	public void ParseExpandedGroups( string? value, string? expected )
	{
		var result = NavigationViewModel.ParseExpandedGroups( value );
		Assert.AreEqual( expected, result == null ? null : string.Join( "|", result ) );
	}

	[TestMethod]
	public void MenuFails_ShowsTheMainScreens()
	{
		var vm = new NavigationViewModel( new Mock<IServiceProvider>().Object, _settings.Object )
		{
			CreateMenuOverride = () => throw new InvalidOperationException( "broken resource" )
		};

		vm.BuildNavigationItems();

		CollectionAssert.AreEqual( new [ ] { "TimeRegistration", "Projects", "StockManagement", "Product", "Supplier" }, vm.NavigationItems.Select( i => i.Key ).ToArray() );
		CollectionAssert.AreEqual( new [ ] { "Settings" }, vm.FooterItems.Select( i => i.Key ).ToArray() );
		Assert.IsTrue( vm.NavigationItems.All( i => i.Command != null ) );
	}

	[TestMethod]
	public async Task QuickClicks_AlwaysEndWithTheLastChoiceSaved()
	{
		var firstWrite = new TaskCompletionSource();
		var writes = new List<string>();
		_settings.Setup( s => s.SaveSettingAsync( "NavigationCompact", It.IsAny<string>() ) )
			.Returns( async ( string _, string value ) =>
			{
				if ( writes.Count == 0 )
					await firstWrite.Task; // the first write is slow
				writes.Add( value );
			} );
		var vm = Create();

		vm.ToggleCompactCommand.Execute( null ); // narrow
		vm.ToggleCompactCommand.Execute( null ); // wide
		vm.ToggleCompactCommand.Execute( null ); // narrow
		firstWrite.SetResult();
		await WaitUntilAsync( () => writes.Count >= 2 );
		await Task.Delay( 50 );

		Assert.AreEqual( "1", writes.Last(), string.Join( ",", writes ) );
		Assert.IsTrue( vm.IsCompact );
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
