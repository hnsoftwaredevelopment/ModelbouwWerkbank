namespace Modelbouwer.UnitTests.Helpers;

// PR #85 review: forecast of every project, safe stored layouts, the view picker after a change
[TestClass]
public class ColumnsReviewTests
{
	private static readonly DateTime Now = new( 2026, 12, 12 ); // midnight, like a start date

	[TestMethod]
	public void Forecast_FollowsThePaceSoFar()
	{
		// 10 days since the start, 20 of 100 hours done: 2 hours a day, 80 hours to go = 40 days
		var expected = ProjectForecast.ExpectedEndDate( DateOnly.FromDateTime( Now.AddDays( -10 ) ), 100, 20, Now );

		Assert.AreEqual( expected, Now.AddDays( 40 ) );
	}

	[TestMethod]
	public void Forecast_Edges()
	{
		var start = DateOnly.FromDateTime( Now.AddDays( -10 ) );

		Assert.IsNull( ProjectForecast.ExpectedEndDate( null, 100, 20, Now ), "No start date." );
		Assert.IsNull( ProjectForecast.ExpectedEndDate( start, null, 20, Now ), "No expected hours." );
		Assert.IsNull( ProjectForecast.ExpectedEndDate( start, 100, 0, Now ), "No hours booked yet: no pace." );
		Assert.AreEqual( Now, ProjectForecast.ExpectedEndDate( start, 100, 120, Now ), "Hours done: today." );
	}

	[TestMethod]
	public void Forecast_BeyondTheCalendar_GivesNoDate()
	{
		// Started long ago with one minute booked: millions of days to go
		Assert.IsNull( ProjectForecast.ExpectedEndDate( new DateOnly( 2020, 1, 1 ), 100, 1.0 / 60, Now ) );
	}

	[TestMethod]
	public void ProjectHours_HoldsListenersWeakly()
	{
		var listener = new Listener();
		ProjectHours.Subscribe( listener );
		ProjectHours.RaiseChanged();
		Assert.AreEqual( 1, listener.Calls );

		WeakReference reference = Subscribe();
		GC.Collect();
		GC.WaitForPendingFinalizers();
		GC.Collect();

		Assert.IsFalse( reference.IsAlive, "A screen that was left is not kept alive by the event." );
		GC.KeepAlive( listener );
	}

	private static WeakReference Subscribe()
	{
		var gone = new Listener();
		ProjectHours.Subscribe( gone );
		return new WeakReference( gone );
	}

	private sealed class Listener : IProjectHoursListener
	{
		public int Calls { get; private set; }
		public void OnProjectHoursChanged() => Calls++;
	}
	[TestMethod]
	public void SaveAsView_KeepsTheViewsAtOnce_AlsoWhenTheWindowIsCancelled()
	{
		var columns = new List<GridColumnInfo> { new( "A", "A" ), new( "B", "B" ) };
		var defaults = new GridLayout { Columns = [ new( "A", true ), new( "B", true ) ] };
		var chooser = new ColumnChooserViewModel( columns, defaults, defaults.Copy(), new GridLayoutSettings(), true );
		IReadOnlyList<GridNamedView>? stored = null;
		chooser.StoreViews = views => { stored = views; return Task.CompletedTask; };
		chooser.Confirm = _ => true;

		chooser.NewViewName = "Breed";
		chooser.SaveViewCommand.Execute( null );
		Assert.AreEqual( "Breed", stored!.Single().Name );

		chooser.DeleteViewCommand.Execute( null );
		Assert.AreEqual( 0, stored!.Count );
	}

	[TestMethod]
	public async Task Controller_StoreViews_SavesTheViewsAndKeepsTheLayout()
	{
		var store = new CountingStore();
		var grid = new Grid();
		var controller = new GridLayoutController( "Products", grid, store, true );
		await controller.LoadAsync();
		var before = grid.Layout.Copy();

		await controller.StoreViewsAsync( [ new GridNamedView { Name = "Breed", Layout = before.Copy() } ] );

		Assert.AreEqual( 1, store.Saves );
		Assert.AreEqual( "Breed", controller.Settings.Views.Single().Name );
		Assert.IsTrue( grid.Layout.SameAs( before ), "The list on screen does not change." );
	}
	[TestMethod]
	public void StoredLayout_WithNullLists_IsReadSafely()
	{
		Assert.AreEqual( 0, GridLayoutSettings.FromJson( """{"Views":null}""" ).Views.Count );

		var settings = GridLayoutSettings.FromJson( """{"Current":{"Columns":null,"Sort":null},"Views":[{"Name":"X","Layout":{"Columns":null}},null]}""" );

		Assert.AreEqual( 0, settings.Current!.Columns.Count );
		Assert.AreEqual( "X", settings.Views.Single().Name );
		Assert.IsNotNull( settings.Copy(), "The column window can copy it." );
	}

	[TestMethod]
	public async Task Controller_SavesNothingBeforeTheStoredSettingsWereRead()
	{
		var store = new CountingStore { Fail = true };
		var controller = new GridLayoutController( "Products", new Grid(), store, true );

		try
		{
			await controller.LoadAsync();
		}
		catch ( InvalidOperationException )
		{
			// The load failed, as when the database cannot be reached
		}

		controller.OnGridChanged();
		await controller.ResetAsync();

		Assert.AreEqual( 0, store.Saves, "The views in the database are not overwritten with an empty list." );
	}

	[TestMethod]
	public void ViewPicker_AfterAChange_ShowsModified_AndStandardCanBeChosenAgain()
	{
		var settings = new GridLayoutSettings();
		settings.Views.Add( new GridNamedView { Name = "Breed" } );
		var names = Modelbouwer.Controls.GridViewPicker.Names( settings, modified: true );

		CollectionAssert.AreEqual( new[] { Lang.GridViewModified, Lang.GridViewStandard, "Breed" }, names );
		Assert.AreEqual( 0, Modelbouwer.Controls.GridViewPicker.SelectedIndexFor( true, 0 ) );
		Assert.AreEqual( (false, (string?)null), Modelbouwer.Controls.GridViewPicker.ChoiceAt( true, 0, names ), "Modified itself does nothing." );
		Assert.AreEqual( (true, (string?)null), Modelbouwer.Controls.GridViewPicker.ChoiceAt( true, 1, names ), "Standaard." );
		Assert.AreEqual( (true, "Breed"), Modelbouwer.Controls.GridViewPicker.ChoiceAt( true, 2, names ) );

		var plain = Modelbouwer.Controls.GridViewPicker.Names( settings );
		Assert.AreEqual( 2, Modelbouwer.Controls.GridViewPicker.SelectedIndexFor( false, 1 ) );
		Assert.AreEqual( (true, "Breed"), Modelbouwer.Controls.GridViewPicker.ChoiceAt( false, 1, plain ) );
	}

	[TestMethod]
	public void Controller_IsModified_ComparesWithTheChosenViewOrTheStandard()
	{
		var grid = new Grid();
		var controller = new GridLayoutController( "Stock", grid, null, true );
		Assert.IsFalse( controller.IsModified );

		grid.Layout = new GridLayout { Columns = [ new( "B", true ), new( "A", true ) ] };
		controller.OnGridChanged();

		Assert.IsTrue( controller.IsModified );
	}

	private sealed class Grid : IGridColumnsAdapter
	{
		public GridLayout Layout { get; set; } = new() { Columns = [ new( "A", true ), new( "B", true ) ] };
		public IReadOnlyList<GridColumnInfo> Columns => [ new( "A", "A" ), new( "B", "B" ) ];
		public bool SupportsGrouping => false;
		public GridLayout Read() => Layout.Copy();
		public void Apply( GridLayout layout ) => Layout = layout.Copy();
	}

	private sealed class CountingStore : IGridLayoutStore
	{
		public bool Fail { get; set; }
		public int Saves { get; private set; }

		public Task<string?> LoadAsync( string key ) =>
			Fail ? Task.FromException<string?>( new InvalidOperationException( "database weg" ) ) : Task.FromResult<string?>( null );

		public Task SaveAsync( string key, string json )
		{
			Saves++;
			return Task.CompletedTask;
		}
	}
}
