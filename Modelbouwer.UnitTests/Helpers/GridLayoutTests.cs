using System.Windows;

namespace Modelbouwer.UnitTests.Helpers;

// KAN-307: column layouts of the lists, their storage and the column window
[TestClass]
public class GridLayoutTests
{
	private static GridLayout Layout( params (string Name, bool Visible)[] columns ) =>
		new() { Columns = columns.Select( c => new GridColumnState( c.Name, c.Visible ) ).ToList() };

	private static readonly GridLayout Defaults = Layout( ("Code", true), ("Name", true), ("Brand", false), ("Used", true) );

	// ---- Merging a stored layout ----

	[TestMethod]
	public void Merge_WithoutStoredLayout_GivesTheStandardLayout()
	{
		Assert.IsTrue( GridLayoutMerger.Merge( Defaults, null ).SameAs( Defaults ) );
		Assert.IsTrue( GridLayoutMerger.Merge( Defaults, new GridLayout() ).SameAs( Defaults ) );
	}

	[TestMethod]
	public void Merge_KeepsStoredOrderAndVisibility()
	{
		var stored = Layout( ("Brand", true), ("Name", true), ("Code", false), ("Used", true) );

		var merged = GridLayoutMerger.Merge( Defaults, stored );

		CollectionAssert.AreEqual( stored.Columns, merged.Columns );
	}

	[TestMethod]
	public void Merge_DropsUnknownColumns_AndAddsNewOnesAfterTheirNeighbour()
	{
		// "Old" no longer exists; "Brand" was added to the list after the layout was stored
		var stored = Layout( ("Name", true), ("Old", true), ("Code", true), ("Used", false) );

		var merged = GridLayoutMerger.Merge( Defaults, stored );

		CollectionAssert.AreEqual( new[] { "Name", "Brand", "Code", "Used" }, merged.Columns.Select( c => c.Name ).ToArray() );
		Assert.IsFalse( merged.Columns.Single( c => c.Name == "Brand" ).Visible, "A new column keeps its standard visibility." );
		Assert.IsFalse( merged.Columns.Single( c => c.Name == "Used" ).Visible );
	}

	[TestMethod]
	public void Merge_NothingVisible_GivesTheStandardLayout()
	{
		var stored = Layout( ("Code", false), ("Name", false), ("Brand", false), ("Used", false) );

		Assert.IsTrue( GridLayoutMerger.Merge( Defaults, stored ).SameAs( Defaults ) );
	}

	[TestMethod]
	public void Merge_KeepsOnlySortingAndGroupingOfExistingColumns()
	{
		var stored = Layout( ("Code", true), ("Name", true), ("Brand", true), ("Used", true) );
		stored.Sort.AddRange( [ new GridSortState( "Name", true ), new GridSortState( "Old", false ) ] );
		stored.Groups.AddRange( [ "Brand", "Old", "Brand" ] );

		var merged = GridLayoutMerger.Merge( Defaults, stored );

		CollectionAssert.AreEqual( new[] { new GridSortState( "Name", true ) }, merged.Sort );
		CollectionAssert.AreEqual( new[] { "Brand" }, merged.Groups );
	}

	// ---- Storage ----

	[TestMethod]
	public void Settings_RoundTripThroughJson()
	{
		var settings = new GridLayoutSettings { Current = Layout( ("Name", true), ("Code", false) ), ActiveView = "Minimaal" };
		settings.Current.Sort.Add( new GridSortState( "Name", true ) );
		settings.Views.Add( new GridNamedView { Name = "Minimaal", Layout = Layout( ("Name", true) ) } );
		settings.Views.Add( new GridNamedView { Name = "Mooi voor mijn schoonmoeder", Layout = Layout( ("Code", true), ("Name", true) ) } );

		var read = GridLayoutSettings.FromJson( settings.ToJson() );

		Assert.IsTrue( read.Current!.SameAs( settings.Current ) );
		Assert.AreEqual( "Minimaal", read.ActiveView );
		CollectionAssert.AreEqual( new[] { "Minimaal", "Mooi voor mijn schoonmoeder" }, read.Views.Select( v => v.Name ).ToArray() );
		Assert.IsTrue( read.Views [ 1 ].Layout.SameAs( settings.Views [ 1 ].Layout ) );
	}

	[TestMethod]
	public void Settings_UnreadableJson_GivesEmptySettings()
	{
		Assert.IsNull( GridLayoutSettings.FromJson( "<SfDataGrid old layout/>" ).Current );
		Assert.AreEqual( 0, GridLayoutSettings.FromJson( null ).Views.Count );
	}

	[TestMethod]
	public void Settings_FindView_IgnoresCaseAndSpaces()
	{
		var settings = new GridLayoutSettings();
		settings.Views.Add( new GridNamedView { Name = "Minimale lijst" } );

		Assert.AreEqual( "Minimale lijst", settings.FindView( "  minimale LIJST " )?.Name );
		Assert.IsNull( settings.FindView( null ) );
	}

	// ---- The controller ----

	[TestMethod]
	public async Task Controller_AppliesTheStoredLayoutOnLoad()
	{
		var (controller, grid, store) = Controller( new GridLayoutSettings { Current = Layout( ("Used", true), ("Code", true), ("Name", false), ("Brand", true) ) } );

		await controller.LoadAsync();

		CollectionAssert.AreEqual( new[] { "Used", "Code", "Name", "Brand" }, grid.Layout.Columns.Select( c => c.Name ).ToArray() );
		Assert.IsFalse( grid.Layout.Columns.Single( c => c.Name == "Name" ).Visible );
		Assert.AreEqual( 0, store.Saves.Count, "Loading saves nothing." );
	}

	[TestMethod]
	public async Task Controller_SavesWhatTheUserChangesInTheGrid()
	{
		var (controller, grid, store) = Controller( null );
		await controller.LoadAsync();

		grid.Layout = Layout( ("Name", true), ("Code", true), ("Brand", false), ("Used", true) );
		controller.OnGridChanged();
		await store.Idle();

		var saved = GridLayoutSettings.FromJson( store.Saves.Last() );
		Assert.IsTrue( saved.Current!.SameAs( grid.Layout ) );
	}

	[TestMethod]
	public async Task Controller_Reset_GoesBackToTheStandardAndKeepsTheViews()
	{
		var settings = new GridLayoutSettings { Current = Layout( ("Name", true), ("Code", true), ("Brand", true), ("Used", true) ), ActiveView = "Breed" };
		settings.Views.Add( new GridNamedView { Name = "Breed", Layout = settings.Current.Copy() } );
		var (controller, grid, store) = Controller( settings, allowViews: true );
		await controller.LoadAsync();

		await controller.ResetAsync();

		Assert.IsTrue( grid.Layout.SameAs( controller.Defaults ) );
		Assert.AreEqual( new GridSortState( "Code", false ), grid.Layout.Sort.Single(), "The standard layout is sorted on its first column (KAN-383)." );
		var saved = GridLayoutSettings.FromJson( store.Saves.Last() );
		Assert.IsNull( saved.Current, "The standard layout is stored as no layout." );
		Assert.IsNull( saved.ActiveView );
		Assert.AreEqual( "Breed", saved.Views.Single().Name );
	}

	[TestMethod]
	public async Task Controller_SelectView_ShowsItAndRemembersIt()
	{
		var settings = new GridLayoutSettings();
		settings.Views.Add( new GridNamedView { Name = "Minimaal", Layout = Layout( ("Name", true), ("Code", false), ("Brand", false), ("Used", false) ) } );
		var (controller, grid, store) = Controller( settings, allowViews: true );
		await controller.LoadAsync();

		await controller.SelectViewAsync( "minimaal" );

		Assert.IsTrue( grid.Layout.Columns.SequenceEqual( settings.Views [ 0 ].Layout.Columns ) );
		Assert.AreEqual( new GridSortState( "Name", false ), grid.Layout.Sort.Single(), "A view without sorting is sorted on its first visible column (KAN-383)." );
		Assert.AreEqual( "Minimaal", GridLayoutSettings.FromJson( store.Saves.Last() ).ActiveView );
		Assert.IsFalse( controller.IsViewModified );

		grid.Layout = Layout( ("Name", true), ("Code", true), ("Brand", false), ("Used", false) );
		controller.OnGridChanged();
		Assert.IsTrue( controller.IsViewModified, "A change after choosing the view shows as a change of the view." );
	}

	[TestMethod]
	public async Task Controller_WithoutViews_IgnoresStoredViews()
	{
		var settings = new GridLayoutSettings { ActiveView = "X" };
		settings.Views.Add( new GridNamedView { Name = "X", Layout = Layout( ("Name", true) ) } );
		var (controller, _, _) = Controller( settings, allowViews: false );

		await controller.LoadAsync();

		Assert.AreEqual( 0, controller.Settings.Views.Count );
		Assert.IsNull( controller.Settings.ActiveView );
	}

	[TestMethod]
	public async Task Controller_SaveError_IsReported()
	{
		var (controller, grid, store) = Controller( null );
		await controller.LoadAsync();
		store.Fail = true;
		Exception? reported = null;
		var previous = GridLayoutController.ReportSaveError;
		GridLayoutController.ReportSaveError = ex => reported = ex;
		try
		{
			await controller.ResetAsync();
		}
		finally
		{
			GridLayoutController.ReportSaveError = previous;
		}

		Assert.IsNotNull( reported );
	}

	// ---- Reordering the grid columns ----

	[TestMethod]
	public void Reorder_LeavesTechnicalColumnsInPlace()
	{
		// "#" columns are technical (no header): they keep their index
		var columns = new List<string> { "#id", "A", "B", "#x", "C" };

		GridColumnsOrder.Reorder( columns, c => !c.StartsWith( '#' ), c => c, [ "C", "A", "B" ],
			( from, to ) => { var c = columns [ from ]; columns.RemoveAt( from ); columns.Insert( to, c ); } );

		CollectionAssert.AreEqual( new[] { "#id", "C", "A", "#x", "B" }, columns );
	}

	// ---- The column window ----

	[TestMethod]
	public void Chooser_MovesAndHidesColumns()
	{
		var chooser = Chooser( new GridLayoutSettings() );
		chooser.SelectedItem = chooser.Items.Single( i => i.Name == "Used" );

		chooser.MoveUpCommand.Execute( null );
		chooser.Items.Single( i => i.Name == "Code" ).Visible = false;
		var layout = chooser.BuildLayout();

		CollectionAssert.AreEqual( new[] { "Code", "Name", "Used", "Brand" }, layout.Columns.Select( c => c.Name ).ToArray() );
		Assert.IsFalse( layout.Columns [ 0 ].Visible );
		Assert.IsTrue( chooser.MoveDownCommand.CanExecute( null ), "Used is third of four, so it can still go down." );
	}

	[TestMethod]
	public void Chooser_NeedsAtLeastOneVisibleColumn()
	{
		var chooser = Chooser( new GridLayoutSettings() );

		foreach ( var item in chooser.Items )
			item.Visible = false;

		Assert.IsFalse( chooser.CanApply );
	}

	[TestMethod]
	public void Chooser_RestoreDefault_PutsTheStandardBack()
	{
		var current = Layout( ("Used", true), ("Code", false), ("Name", true), ("Brand", true) );
		var chooser = new ColumnChooserViewModel( Columns, Defaults, current, new GridLayoutSettings(), false );

		chooser.RestoreDefaultCommand.Execute( null );

		Assert.IsTrue( chooser.BuildLayout().SameAs( Defaults ) );
	}

	[TestMethod]
	public void Chooser_SavesAViewWithAFreeName_AndChoosesIt()
	{
		var chooser = Chooser( new GridLayoutSettings(), allowViews: true );
		chooser.Items.Single( i => i.Name == "Brand" ).Visible = true;

		chooser.NewViewName = "  Mooi voor mijn schoonmoeder ";
		chooser.SaveViewCommand.Execute( null );
		chooser.BuildLayout();

		Assert.AreEqual( "Mooi voor mijn schoonmoeder", chooser.SelectedView );
		var view = chooser.WorkingSettings.Views.Single();
		Assert.AreEqual( "Mooi voor mijn schoonmoeder", view.Name );
		Assert.IsTrue( view.Layout.Columns.Single( c => c.Name == "Brand" ).Visible );
		Assert.AreEqual( "Mooi voor mijn schoonmoeder", chooser.WorkingSettings.ActiveView );
	}

	[TestMethod]
	public void Chooser_ExistingName_IsOverwrittenAfterConfirmation()
	{
		var settings = new GridLayoutSettings();
		settings.Views.Add( new GridNamedView { Name = "Breed", Layout = Defaults.Copy() } );
		var chooser = Chooser( settings, allowViews: true );
		var asked = 0;
		chooser.Confirm = _ => { asked++; return true; };
		chooser.Items.Single( i => i.Name == "Code" ).Visible = false;

		chooser.NewViewName = "breed";
		chooser.SaveViewCommand.Execute( null );

		Assert.AreEqual( 1, asked );
		Assert.AreEqual( 1, chooser.WorkingSettings.Views.Count );
		Assert.IsFalse( chooser.WorkingSettings.Views [ 0 ].Layout.Columns.Single( c => c.Name == "Code" ).Visible );
	}

	[TestMethod]
	public void Chooser_ChoosingAView_LoadsItsColumns_AndDeleteRemovesIt()
	{
		var settings = new GridLayoutSettings();
		settings.Views.Add( new GridNamedView { Name = "Minimaal", Layout = Layout( ("Name", true), ("Code", false), ("Brand", false), ("Used", false) ) } );
		var chooser = Chooser( settings, allowViews: true );
		chooser.Confirm = _ => true;

		chooser.SelectedView = "Minimaal";
		Assert.AreEqual( "Name", chooser.Items [ 0 ].Name );
		Assert.AreEqual( 1, chooser.Items.Count( i => i.Visible ) );

		chooser.DeleteViewCommand.Execute( null );
		Assert.AreEqual( 0, chooser.WorkingSettings.Views.Count );
		Assert.AreEqual( 0, chooser.ViewNames.Count );
		Assert.IsNull( chooser.SelectedView );
	}

	[TestMethod]
	public void Chooser_WithoutViews_CannotSaveViews()
	{
		var chooser = Chooser( new GridLayoutSettings(), allowViews: false );
		chooser.NewViewName = "Test";

		Assert.IsFalse( chooser.SaveViewCommand.CanExecute( null ) );
	}

	// ---- The view picker in the toolbar (KAN-377) ----

	[TestMethod]
	public void ViewPicker_ShowsStandardFirst_AlsoWithoutViews()
	{
		Assert.IsTrue( Modelbouwer.Controls.GridViewPicker.Names( new GridLayoutSettings() ).SequenceEqual( [ Lang.GridViewStandard ] ) );

		var settings = new GridLayoutSettings();
		settings.Views.Add( new GridNamedView { Name = "Minimale lijst" } );
		settings.Views.Add( new GridNamedView { Name = "Mooi voor mijn schoonmoeder" } );

		CollectionAssert.AreEqual( new[] { Lang.GridViewStandard, "Minimale lijst", "Mooi voor mijn schoonmoeder" },
			Modelbouwer.Controls.GridViewPicker.Names( settings ) );
	}

	// ---- Column widths ----

	[TestMethod]
	public void Widths_RoundTripAndCountAsAChange()
	{
		var wide = Layout( ("Code", true), ("Name", true), ("Brand", false), ("Used", true) );
		wide.Columns [ 1 ] = new GridColumnState( "Name", true, 320 );

		var read = GridLayoutSettings.FromJson( new GridLayoutSettings { Current = wide }.ToJson() );

		Assert.AreEqual( 320, read.Current!.Columns [ 1 ].Width );
		Assert.IsNull( read.Current.Columns [ 0 ].Width );
		Assert.IsFalse( wide.SameAs( Defaults ), "Another width is another layout." );
		Assert.AreEqual( 320, GridLayoutMerger.Merge( Defaults, wide ).Columns [ 1 ].Width );
	}

	[TestMethod]
	public void Widths_OnlyColumnsTheUserSizedAreKept_AndResetRestoresTheXamlWidth()
	{
		var code = new FakeColumn( "Code" ) { Width = 130 };
		var name = new FakeColumn( "Name" );
		var widths = new ColumnWidths<FakeColumn>( [ code, name ], FakeColumn.WidthProperty, c => c.Name, c => c.Actual );
		code.Actual = 130;
		name.Actual = 200;

		widths.Begin( [ code, name ] );
		name.Actual = 260.4;
		Assert.IsTrue( widths.End( [ code, name ] ) );

		Assert.IsNull( widths.Get( code ), "A column the user did not size keeps no width." );
		Assert.AreEqual( 260, widths.Get( name ) );

		widths.Apply( code, 90 );
		Assert.AreEqual( 90.0, code.Width );

		widths.Apply( code, null );
		widths.Apply( name, null );
		Assert.AreEqual( 130.0, code.Width, "Back to the width of the XAML." );
		Assert.AreEqual( DependencyProperty.UnsetValue, name.ReadLocalValue( FakeColumn.WidthProperty ), "Back to sized by the list." );
		Assert.IsNull( widths.Get( name ) );
	}

	[TestMethod]
	public void Widths_TheColumnWindowKeepsThem()
	{
		var current = Layout( ("Code", true), ("Name", true), ("Brand", false), ("Used", true) );
		current.Columns [ 1 ] = new GridColumnState( "Name", true, 320 );
		var chooser = new ColumnChooserViewModel( Columns, Defaults, current, new GridLayoutSettings(), false );

		chooser.Items.Single( i => i.Name == "Brand" ).Visible = true;

		Assert.AreEqual( 320, chooser.BuildLayout().Columns.Single( c => c.Name == "Name" ).Width );

		chooser.RestoreDefaultCommand.Execute( null );
		Assert.IsTrue( chooser.BuildLayout().Columns.All( c => c.Width == null ), "The standard layout has no own widths." );
	}

	// ---- KAN-383: default sorting on the first visible column ----

	[TestMethod]
	public void DefaultSort_WithoutSorting_SortsAscendingOnTheFirstVisibleSortableColumn()
	{
		var layout = Layout( ("Code", false), ("Name", true), ("Brand", true) );

		Assert.AreEqual( new GridSortState( "Name", false ), GridLayoutMerger.WithDefaultSort( layout, _ => true ).Sort.Single(),
			"A hidden column is skipped." );
		Assert.AreEqual( new GridSortState( "Brand", false ), GridLayoutMerger.WithDefaultSort( layout, n => n != "Name" ).Sort.Single(),
			"A column that cannot be sorted is skipped." );
		Assert.AreEqual( 0, layout.Sort.Count, "The layout passed in is not changed." );
	}

	[TestMethod]
	public void DefaultSort_KeepsAnOwnSorting_AndCanFindNoColumn()
	{
		var own = Layout( ("Code", true), ("Name", true) );
		own.Sort.Add( new GridSortState( "Name", true ) );
		Assert.AreEqual( new GridSortState( "Name", true ), GridLayoutMerger.WithDefaultSort( own, _ => true ).Sort.Single(),
			"Sorting from the XAML or from the user stays." );

		Assert.AreEqual( 0, GridLayoutMerger.WithDefaultSort( Layout( ("Code", true) ), _ => false ).Sort.Count,
			"Without a sortable column the list stays unsorted." );
	}

	[TestMethod]
	public async Task Controller_DefaultSort_FirstUse_AndOldStoredLayoutWithoutSorting()
	{
		var (first, firstGrid, _) = Controller( null );
		await first.LoadAsync();
		Assert.AreEqual( new GridSortState( "Code", false ), firstGrid.Layout.Sort.Single(), "First use: sorted on the first column." );
		Assert.IsFalse( first.IsModified, "The default sorting is part of the standard layout." );

		// A layout stored before KAN-383 (the user moved a column, nothing sorted): sorted on its own first column
		var old = new GridLayoutSettings { Current = Layout( ("Name", true), ("Code", true), ("Brand", false), ("Used", true) ) };
		var (controller, grid, _) = Controller( old );
		await controller.LoadAsync();
		Assert.AreEqual( new GridSortState( "Name", false ), grid.Layout.Sort.Single() );
	}

	[TestMethod]
	public async Task Controller_UserSorting_IsStoredAndComesBack()
	{
		var (controller, grid, store) = Controller( null );
		await controller.LoadAsync();

		grid.Layout = grid.Layout.Copy();
		grid.Layout.Sort.Clear();
		grid.Layout.Sort.Add( new GridSortState( "Used", true ) );
		controller.OnGridChanged();
		await store.Idle();

		var (again, againGrid, _) = Controller( GridLayoutSettings.FromJson( store.Saves.Last() ) );
		await again.LoadAsync();
		Assert.AreEqual( new GridSortState( "Used", true ), againGrid.Layout.Sort.Single(), "The next time the list opens, it is sorted as last used." );
	}

	[TestMethod]
	public async Task Controller_WithoutStore_StillShowsTheDefaultSorting()
	{
		var grid = new FakeGrid { Layout = Defaults.Copy() };
		var controller = new GridLayoutController( "Products", grid, null, false );

		await controller.LoadAsync();

		Assert.AreEqual( new GridSortState( "Code", false ), grid.Layout.Sort.Single() );
	}

	private sealed class FakeColumn( string name ) : DependencyObject
	{
		public static readonly DependencyProperty WidthProperty =
			DependencyProperty.Register( "Width", typeof( double ), typeof( FakeColumn ), new PropertyMetadata( double.NaN ) );

		public string Name { get; } = name;
		public double Actual { get; set; }
		public double Width { get => (double)GetValue( WidthProperty ); set => SetValue( WidthProperty, value ); }
	}

	private static readonly IReadOnlyList<GridColumnInfo> Columns =
		[ new( "Code", "Code" ), new( "Name", "Naam" ), new( "Brand", "Merk" ), new( "Used", "Gebruikt" ) ];

	private static ColumnChooserViewModel Chooser( GridLayoutSettings settings, bool allowViews = false ) =>
		new( Columns, Defaults, Defaults.Copy(), settings, allowViews );

	private static (GridLayoutController Controller, FakeGrid Grid, FakeStore Store) Controller( GridLayoutSettings? stored, bool allowViews = false )
	{
		var grid = new FakeGrid { Layout = Defaults.Copy() };
		var store = new FakeStore { Json = stored?.ToJson() };
		return (new GridLayoutController( "Products", grid, store, allowViews ), grid, store);
	}

	private sealed class FakeGrid : IGridColumnsAdapter
	{
		public GridLayout Layout { get; set; } = new();
		public IReadOnlyList<GridColumnInfo> Columns => GridLayoutTests.Columns;
		public bool SupportsGrouping => true;
		public GridLayout Read() => Layout.Copy();
		public void Apply( GridLayout layout ) => Layout = layout.Copy();
	}

	private sealed class FakeStore : IGridLayoutStore
	{
		private Task _last = Task.CompletedTask;
		public string? Json { get; set; }
		public bool Fail { get; set; }
		public List<string> Saves { get; } = [];

		public Task<string?> LoadAsync( string key ) => Task.FromResult( Json );

		public Task SaveAsync( string key, string json )
		{
			if ( Fail )
				throw new InvalidOperationException( "database weg" );

			Saves.Add( json );
			return _last = Task.CompletedTask;
		}

		public Task Idle() => _last;
	}
}
