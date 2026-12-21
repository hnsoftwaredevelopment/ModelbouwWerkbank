using Modelbouwer.Helpers;

using Syncfusion.UI.Xaml.Charts;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-151: the Grafieken tab of the project screen and the cost charts split in hours and material.</summary>
[TestClass]
public class ProjectChartsTests
{
	private Mock<ITimeRegistrationService> _time = null!;

	[TestInitialize]
	public void Setup()
	{
		_time = new Mock<ITimeRegistrationService>();
		_time.Setup( s => s.GetHourRateAsync() ).ReturnsAsync( 20d );
		_time.Setup( s => s.GetTimeEntriesByProjectAsync( It.IsAny<int>() ) ).ReturnsAsync( [ ] );
		_time.Setup( s => s.GetMaterialUsageByProjectAsync( It.IsAny<int>() ) ).ReturnsAsync( [ ] );
		_time.Setup( s => s.GetProjectReportsAsync( It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( new ProjectReportsDataModel() );
	}

	private static CostAllocationReportItemModel Allocation( string group, double material, double time ) =>
		new() { WorktypeGroupName = group, WorktypeName = group, MaterialCosts = material, TimeCosts = time, TotalCosts = material + time };

	private static CostDeclarationReportItemModel Declaration( string category, string product, double costs ) =>
		new() { CategoryName = category, ProductName = product, TotalCosts = costs };

	private static ProjectReportsDataModel Reports( double hoursPerGroup = 1 ) => new()
	{
		WeekdayHours = [ new TimeReportItemModel { Name = "maandag", Hours = 3 } ],
		WorktypeHours = [ new TimeReportItemModel { Name = "Romp", WorktypeGroupName = "Bouw", Hours = 3 } ],
		CostAllocationLines = [ Allocation( "Bouw", 10, 20 * hoursPerGroup ), Allocation( "Tuigage", 5, 40 * hoursPerGroup ) ],
		CostDeclarationLines = [ Declaration( "Hout", "Lindehout", 9 ), Declaration( "Lijm", "Houtlijm", 6 ) ]
	};

	private ProjectChartsViewModel CreateCharts() =>
		new( _time.Object ) { SeriesFactory = _ => new ChartSeriesCollection() };

	private static double Total( IEnumerable<ReportChartSeries> series ) => series.SelectMany( s => s.Points ).Sum( p => p.Value );

	// ---- Cost charts: hours and material apart ----

	[TestMethod]
	public void CostAllocation_StacksMaterialAndHoursPerGroup()
	{
		var series = ProjectReportCharts.CostAllocation( Reports().CostAllocationLines, includeHoursInCosts: true );

		Assert.AreEqual( 2, series.Count );
		Assert.IsTrue( series.All( s => s.Stacked ), "One bar per group, material and hours on top of each other." );
		Assert.AreEqual( Lang.ProjectReportsMaterialCostsHeader, series [ 0 ].Label, "Material at the bottom." );
		Assert.AreEqual( Lang.ProjectReportsTimeCostsHeader, series [ 1 ].Label );
		CollectionAssert.AreEqual( new [ ] { 10d, 5d }, series [ 0 ].Points.Select( p => p.Value ).ToArray() );
		CollectionAssert.AreEqual( new [ ] { 20d, 40d }, series [ 1 ].Points.Select( p => p.Value ).ToArray() );
		Assert.AreEqual( 75d, Total( series ), "The stacks add up to the total costs." );
	}

	[TestMethod]
	public void CostAllocation_WithoutHours_ShowsOnlyMaterial()
	{
		var series = ProjectReportCharts.CostAllocation( Reports( hoursPerGroup: 0 ).CostAllocationLines, includeHoursInCosts: false );

		Assert.AreEqual( Lang.ProjectReportsMaterialCostsHeader, series.Single().Label );
	}

	[TestMethod]
	public void CostDeclarations_WithHours_AddsHoursBarSoTheTotalMatchesTheDeclarations()
	{
		var reports = Reports();
		var hoursCosts = reports.CostAllocationLines.Sum( l => l.TimeCosts );

		var series = ProjectReportCharts.CostDeclarations( reports.CostDeclarationLines, hoursCosts );

		var hours = series.Single( s => s.Label == Lang.ProjectReportsTimeCostsHeader );
		Assert.AreEqual( 60d, hours.Points.Single( p => p.Category == Lang.ProjectReportsHoursCategory ).Value );
		Assert.AreEqual( 15d + 60d, Total( series ), "Material 9 + 6 and hours 60, as the declaration total." );
	}

	[TestMethod]
	public void CostDeclarations_WithoutHours_HasNoHoursBar()
	{
		var series = ProjectReportCharts.CostDeclarations( Reports().CostDeclarationLines, 0 );

		Assert.IsFalse( series.Any( s => s.Label == Lang.ProjectReportsTimeCostsHeader ) );
		Assert.IsFalse( series.SelectMany( s => s.Points ).Any( p => p.Category == Lang.ProjectReportsHoursCategory ) );
		Assert.AreEqual( 15d, Total( series ) );
	}

	[TestMethod]
	public void CostDeclarations_GroupsSmallProductsAsOther()
	{
		var lines = Enumerable.Range( 1, ProjectReportCharts.DeclarationTopProducts + 2 )
			.Select( i => Declaration( "Hout", $"Product {i}", i ) )
			.ToList();

		var series = ProjectReportCharts.CostDeclarations( lines, 0 );

		var other = series.Single( s => s.Label == Lang.ProjectReportsOtherProducts );
		Assert.AreEqual( 1d + 2d, other.Points.Single().Value, "The two smallest products." );
		Assert.AreEqual( lines.Sum( l => l.TotalCosts ), Total( series ) );
	}

	[TestMethod]
	public void ToChartSeries_StackedDataBecomesStackingColumns()
	{
		RunOnSta( () =>
		{
			var series = ProjectReportCharts.ToChartSeries( ProjectReportCharts.CostAllocation( Reports().CostAllocationLines, true ) );
			Assert.IsTrue( series.All( s => s is StackingColumnSeries ) );

			var declarations = ProjectReportCharts.ToChartSeries( ProjectReportCharts.CostDeclarations( Reports().CostDeclarationLines, 0 ) );
			Assert.IsTrue( declarations.All( s => s is ColumnSeries ) );
		} );
	}

	[TestMethod]
	public void Overzichten_UsesTheSharedChartBuilder()
	{
		var source = File.ReadAllText( Path.Combine( RepoRoot(), "Modelbouwer", "ViewModels", "ProjectReportsViewModel.cs" ) );

		StringAssert.Contains( source, "ProjectReportCharts.CostAllocation( CostAllocationLines, IncludeHoursInCosts )" );
		StringAssert.Contains( source, "ProjectReportCharts.CostDeclarations( CostDeclarationLines, CostAllocationLines.Sum( item => item.TimeCosts ) )" );
	}

	// ---- Grafieken tab ----

	[TestMethod]
	public void ChartList_HasEveryChartOfOverzichten()
	{
		var charts = CreateCharts();

		CollectionAssert.AreEquivalent( Enum.GetValues<ProjectChartKind>(), charts.ChartOptions.Select( o => o.Kind ).ToArray() );
		Assert.IsTrue( charts.ChartOptions.All( o => !string.IsNullOrWhiteSpace( o.Name ) ) );
	}

	[TestMethod]
	public async Task Load_ShowsTheSelectedChartOfTheProject()
	{
		_time.Setup( s => s.GetProjectReportsAsync( 7, true, 20d, It.IsAny<CancellationToken>() ) ).ReturnsAsync( Reports() );
		var charts = CreateCharts();

		await charts.LoadAsync( 7 );

		Assert.IsTrue( charts.HasData );
		Assert.IsTrue( charts.IsDoughnutChart );
		Assert.AreEqual( "maandag", ( (List<TimeReportItemModel>) charts.DoughnutItems! ).Single().Name );

		charts.SelectedChart = charts.ChartOptions.Single( o => o.Kind == ProjectChartKind.CostAllocation );

		Assert.IsTrue( charts.IsColumnChart );
		Assert.IsTrue( charts.IsCostChart, "The switch 'count hours' is shown." );
		Assert.AreEqual( Lang.ProjectReportsTotalCostsHeader, charts.AxisHeader );
		Assert.AreEqual( 75d, Total( charts.ChartSeriesData ) );
		_time.Verify( s => s.GetProjectReportsAsync( It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ), Times.Once,
			"Choosing another chart uses the loaded data." );
	}

	[TestMethod]
	public async Task SwitchOffHours_ReloadsWithoutHours()
	{
		_time.Setup( s => s.GetProjectReportsAsync( 7, true, 20d, It.IsAny<CancellationToken>() ) ).ReturnsAsync( Reports() );
		_time.Setup( s => s.GetProjectReportsAsync( 7, false, 20d, It.IsAny<CancellationToken>() ) ).ReturnsAsync( Reports( hoursPerGroup: 0 ) );
		var charts = CreateCharts();
		await charts.LoadAsync( 7 );
		charts.SelectedChart = charts.ChartOptions.Single( o => o.Kind == ProjectChartKind.CostAllocation );

		charts.IncludeHoursInCosts = false;
		await WaitUntilAsync( () => charts.ChartSeriesData.Count == 1 );

		Assert.AreEqual( 15d, Total( charts.ChartSeriesData ), "Material only." );
	}

	[TestMethod]
	public async Task SwitchingProject_NeverShowsTheOldProjectsCharts()
	{
		var slow = new TaskCompletionSource<ProjectReportsDataModel>();
		_time.Setup( s => s.GetProjectReportsAsync( 1, It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ) ).Returns( slow.Task );
		_time.Setup( s => s.GetProjectReportsAsync( 2, It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ProjectReportsDataModel() );
		var charts = CreateCharts();

		var first = charts.LoadAsync( 1 );
		await charts.LoadAsync( 2 );
		slow.SetResult( Reports() );
		await first;

		Assert.IsFalse( charts.HasData, "The slower load of project 1 is dropped." );
		Assert.IsTrue( charts.ShowsNoData );
	}

	[TestMethod]
	public async Task FailedLoadOfThePreviousProject_IsIgnored()
	{
		var slow = new TaskCompletionSource<ProjectReportsDataModel>();
		_time.Setup( s => s.GetProjectReportsAsync( 1, It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ) ).Returns( slow.Task );
		var charts = CreateCharts();

		var first = charts.LoadAsync( 1 );
		await charts.LoadAsync( 2 );
		slow.SetException( new InvalidOperationException( "database gone" ) );

		await first;
	}

	[TestMethod]
	public void HoursSeries_HasAColourNoProductSeriesUses()
	{
		// Found by CodeRabbit in PR #64: the second product and the hours had the same green.
		CollectionAssert.DoesNotContain( ProjectReportCharts.Palette, ProjectReportCharts.HoursColor );

		var lines = Enumerable.Range( 1, 12 ).Select( i => Declaration( "Hout", $"Product {i}", i ) ).ToList();
		var series = ProjectReportCharts.CostDeclarations( lines, 25 );

		var hours = series.Single( s => s.Label == Lang.ProjectReportsTimeCostsHeader );
		Assert.AreEqual( 1, series.Count( s => s.Color == hours.Color ) );
	}

	// ---- KAN-343: chart colours per theme ----

	[TestMethod]
	public void Series_CarryTheThemeColourKey()
	{
		var allocation = ProjectReportCharts.CostAllocation( Reports().CostAllocationLines, includeHoursInCosts: true );
		Assert.AreEqual( ProjectReportCharts.MaterialKey, allocation [ 0 ].ColorKey );
		Assert.AreEqual( ProjectReportCharts.HoursKey, allocation [ 1 ].ColorKey );

		var lines = Enumerable.Range( 1, ProjectReportCharts.DeclarationTopProducts + 2 ).Select( i => Declaration( "Hout", $"Product {i}", i ) ).ToList();
		var declarations = ProjectReportCharts.CostDeclarations( lines, 25 );
		Assert.AreEqual( ProjectReportCharts.OtherKey, declarations.Single( s => s.Label == Lang.ProjectReportsOtherProducts ).ColorKey );
		Assert.AreEqual( ProjectReportCharts.HoursKey, declarations.Single( s => s.Label == Lang.ProjectReportsTimeCostsHeader ).ColorKey );

		var products = declarations.Take( ProjectReportCharts.DeclarationTopProducts ).Select( s => s.ColorKey ).ToList();
		CollectionAssert.AllItemsAreUnique( products, "Each product has its own theme colour." );
		Assert.IsTrue( products.All( key => key!.StartsWith( "App.Chart.", StringComparison.Ordinal ) && key != ProjectReportCharts.HoursKey ) );
	}

	[TestMethod]
	public void ThemeChartPalette_Key_CyclesThroughTheColours()
	{
		Assert.AreEqual( "App.Chart.1", ThemeChartPalette.Key( 0 ) );
		Assert.AreEqual( "App.Chart.10", ThemeChartPalette.Key( ThemeChartPalette.Count - 1 ) );
		Assert.AreEqual( "App.Chart.1", ThemeChartPalette.Key( ThemeChartPalette.Count ) );
	}

	[TestMethod]
	public void EveryTheme_DefinesAllChartColours()
	{
		var keys = Enumerable.Range( 0, ThemeChartPalette.Count ).Select( ThemeChartPalette.Key )
			.Concat( [ ProjectReportCharts.MaterialKey, ProjectReportCharts.HoursKey, ProjectReportCharts.OtherKey ] )
			.ToList();
		var themes = Directory.GetFiles( Path.Combine( RepoRoot(), "Modelbouwer", "Resources", "Theme", "Themes" ), "*.xaml" );
		Assert.IsTrue( themes.Length >= 6 );

		foreach ( var theme in themes )
		{
			var source = File.ReadAllText( theme );
			foreach ( var key in keys )
				StringAssert.Contains( source, $"x:Key=\"{key}\"", $"{Path.GetFileName( theme )} misses {key}." );
		}
	}

	[TestMethod]
	public void EveryTheme_HoursAndOtherDifferFromTheProductColours()
	{
		// Found by CodeRabbit in PR #80: in DarkRed the hours had the colour of the fifth product.
		var themes = Directory.GetFiles( Path.Combine( RepoRoot(), "Modelbouwer", "Resources", "Theme", "Themes" ), "*.xaml" );
		foreach ( var theme in themes )
		{
			var colours = System.Text.RegularExpressions.Regex.Matches( File.ReadAllText( theme ), "x:Key=\"App\\.Chart\\.(\\w+)\\.Color\">([^<]+)<" )
				.ToDictionary( m => m.Groups [ 1 ].Value, m => m.Groups [ 2 ].Value.Trim().ToUpperInvariant() );
			var products = Enumerable.Range( 1, ProjectReportCharts.DeclarationTopProducts ).Select( i => colours [ i.ToString( System.Globalization.CultureInfo.InvariantCulture ) ] ).ToList();

			foreach ( var key in new [ ] { "Hours", "Other" } )
				CollectionAssert.DoesNotContain( products, colours [ key ], $"{Path.GetFileName( theme )}: App.Chart.{key} is also a product colour." );
			Assert.AreNotEqual( colours [ "Hours" ], colours [ "Other" ], Path.GetFileName( theme ) );
		}
	}

	[TestMethod]
	public void ToChartSeries_WithoutApplication_UsesTheFallbackColour()
	{
		RunOnSta( () =>
		{
			var data = ProjectReportCharts.CostAllocation( Reports().CostAllocationLines, true );
			var series = ProjectReportCharts.ToChartSeries( data );

			Assert.AreEqual( data [ 0 ].Color, ( ( System.Windows.Media.SolidColorBrush ) series [ 0 ].Interior ).Color );
		} );
	}

	[TestMethod]
	public async Task Clear_DropsARunningLoadAndItsError()
	{
		// Found by CodeRabbit in PR #64: project switched while the tab is closed and the old load still running.
		var slow = new TaskCompletionSource<ProjectReportsDataModel>();
		_time.Setup( s => s.GetProjectReportsAsync( 1, It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ) ).Returns( slow.Task );
		var charts = CreateCharts();

		var first = charts.LoadAsync( 1 );
		charts.Clear();
		slow.SetException( new InvalidOperationException( "database gone" ) );

		await first;
		Assert.IsFalse( charts.HasData );
		Assert.IsFalse( charts.IsLoading );
	}

	[TestMethod]
	public async Task ProjectScreen_ClosedTab_ClearsChartsOnProjectSwitchWithoutLoading()
	{
		var a = new ProjectModel { ProjectId = 4 };
		var b = new ProjectModel { ProjectId = 5 };
		var projects = new Mock<IProjectService>();
		projects.Setup( s => s.GetAllProjectsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ a, b ] );
		_time.Setup( s => s.GetProjectReportsAsync( 4, It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( Reports() );
		var vm = new ProjectPageViewModel( projects.Object, new Mock<IEntityValidator<ProjectModel>>().Object, _time.Object );
		vm.Charts.SeriesFactory = _ => new ChartSeriesCollection();
		await WaitUntilAsync( () => vm.SelectedProject != null );
		vm.SelectedProject = a;
		vm.IsChartsTabSelected = true;
		await WaitUntilAsync( () => vm.Charts.HasData || vm.LastAsyncError != null );
		Assert.IsNull( vm.LastAsyncError, vm.LastAsyncError?.ToString() );
		Assert.IsTrue( vm.Charts.HasData );

		vm.IsChartsTabSelected = false;
		vm.SelectedProject = b;

		Assert.IsFalse( vm.Charts.HasData, "Project 4's charts are gone." );
		_time.Verify( s => s.GetProjectReportsAsync( 5, It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task NewProject_ShowsNothingAndDoesNotLoad()
	{
		var charts = CreateCharts();

		await charts.LoadAsync( 0 );

		Assert.IsFalse( charts.HasData );
		Assert.IsFalse( charts.ShowsNoData, "No 'nothing booked' text for a project that is not saved yet." );
		_time.Verify( s => s.GetProjectReportsAsync( It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task ProjectScreen_LoadsChartsOnlyWhenTheTabIsOpen()
	{
		var project = new ProjectModel { ProjectId = 4, ProjectName = "Victory" };
		var projects = new Mock<IProjectService>();
		projects.Setup( s => s.GetAllProjectsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ project ] );
		var vm = new ProjectPageViewModel( projects.Object, new Mock<IEntityValidator<ProjectModel>>().Object, _time.Object );
		vm.Charts.SeriesFactory = _ => new ChartSeriesCollection();
		await WaitUntilAsync( () => vm.SelectedProject?.ProjectId == 4 );
		await Task.Delay( 50 );

		_time.Verify( s => s.GetProjectReportsAsync( It.IsAny<int>(), It.IsAny<bool>(), It.IsAny<double>(), It.IsAny<CancellationToken>() ), Times.Never,
			"No chart queries while the tab is closed." );

		vm.IsChartsTabSelected = true;
		await WaitUntilAsync( () => !vm.Charts.IsLoading && vm.Charts.ShowsNoData );

		_time.Verify( s => s.GetProjectReportsAsync( 4, true, 20d, It.IsAny<CancellationToken>() ), Times.Once );
	}

	private static string RepoRoot()
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
			directory = Directory.GetParent( directory )?.FullName;
		return directory ?? throw new DirectoryNotFoundException();
	}

	private static void RunOnSta( Action action )
	{
		Exception? error = null;
		var thread = new Thread( () =>
		{
			try { action(); }
			catch ( Exception ex ) { error = ex; }
		} );
		thread.SetApartmentState( ApartmentState.STA );
		thread.Start();
		thread.Join();
		if ( error != null )
			System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture( error ).Throw();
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
