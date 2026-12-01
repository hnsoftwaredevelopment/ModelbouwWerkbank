using System.Collections;

using Syncfusion.UI.Xaml.Charts;

namespace Modelbouwer.ViewModels;

/// <summary>The charts of Overzichten (Urenregistratie) that the project screen can show (KAN-151).</summary>
public enum ProjectChartKind
{
	Weekday,
	Month,
	Year,
	MonthYear,
	Worktype,
	CostAllocation,
	CostDeclarations
}

/// <summary>A choice in the chart list of the Grafieken tab.</summary>
public sealed record ProjectChartOption( ProjectChartKind Kind, string Name )
{
	public override string ToString() => Name;
}

/// <summary>
/// The Grafieken tab of the project screen (KAN-151): one chart of Overzichten at a time, for the selected project.
/// Uses the same report data and chart builder as Overzichten, so the totals are the same.
/// </summary>
public partial class ProjectChartsViewModel : AsyncObservableObject
{
	private readonly ITimeRegistrationService _timeRegistrationService;
	private ProjectReportsDataModel? _reports;
	private int? _projectId;
	private double? _hourRate;
	private int _loadVersion;

	public ProjectChartsViewModel( ITimeRegistrationService timeRegistrationService )
	{
		_timeRegistrationService = timeRegistrationService;
		ChartOptions =
		[
			new( ProjectChartKind.Weekday, Lang.ProjectReportsWeekdayTabTitle ),
			new( ProjectChartKind.Month, Lang.ProjectReportsMonthTabTitle ),
			new( ProjectChartKind.Year, Lang.ProjectReportsYearTabTitle ),
			new( ProjectChartKind.MonthYear, Lang.ProjectReportsMonthYearTabTitle ),
			new( ProjectChartKind.Worktype, Lang.ProjectReportsWorktypeTabTitle ),
			new( ProjectChartKind.CostAllocation, Lang.ProjectReportsCostAllocationTabTitle ),
			new( ProjectChartKind.CostDeclarations, Lang.ProjectReportsCostDeclarationsTabTitle )
		];
		_selectedChart = ChartOptions [ 0 ];
	}

	public IReadOnlyList<ProjectChartOption> ChartOptions { get; }

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( IsDoughnutChart ), nameof( IsColumnChart ), nameof( IsCostChart ), nameof( AxisHeader ) )]
	private ProjectChartOption _selectedChart;

	[ObservableProperty] private bool _includeHoursInCosts = true;
	[ObservableProperty] private bool _isLoading;

	/// <summary>Items of the doughnut charts (hours per weekday, month or year).</summary>
	[ObservableProperty] private IEnumerable? _doughnutItems;

	/// <summary>Series of the column charts.</summary>
	[ObservableProperty] private ChartSeriesCollection _series = [];

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( ShowsNoData ) )]
	private bool _hasData;

	public bool IsDoughnutChart => SelectedChart.Kind is ProjectChartKind.Weekday or ProjectChartKind.Month or ProjectChartKind.Year;
	public bool IsColumnChart => !IsDoughnutChart;

	/// <summary>The switch "count hours" only matters for the cost charts.</summary>
	public bool IsCostChart => SelectedChart.Kind is ProjectChartKind.CostAllocation or ProjectChartKind.CostDeclarations;

	public string AxisHeader => IsCostChart ? Lang.ProjectReportsTotalCostsHeader : Lang.ProjectReportsHoursHeader;

	/// <summary>A project is selected, its data is loaded, and there is nothing to show.</summary>
	public bool ShowsNoData => _projectId != null && !IsLoading && !HasData;

	partial void OnSelectedChartChanged( ProjectChartOption value ) => ShowChart();

	partial void OnIncludeHoursInCostsChanged( bool value ) => ObserveBackgroundTask( ReloadAsync() );

	partial void OnIsLoadingChanged( bool value ) => OnPropertyChanged( nameof( ShowsNoData ) );

	/// <summary>
	/// Loads the charts of a project. The old project's charts are cleared at once, and a slower load of a project
	/// that is no longer selected is dropped (including its error).
	/// </summary>
	public async Task LoadAsync( int? projectId )
	{
		var version = ++_loadVersion;
		_projectId = projectId is > 0 ? projectId : null;
		_reports = null;
		ShowChart();

		if ( _projectId is not { } id )
		{
			IsLoading = false;
			OnPropertyChanged( nameof( ShowsNoData ) );
			return;
		}

		IsLoading = true;
		try
		{
			_hourRate ??= await _timeRegistrationService.GetHourRateAsync();
			var reports = await _timeRegistrationService.GetProjectReportsAsync( id, IncludeHoursInCosts, _hourRate.Value, CancellationToken.None );
			if ( version != _loadVersion )
				return;

			_reports = reports;
			ShowChart();
		}
		catch when ( version != _loadVersion )
		{
			// A project that is no longer selected.
		}
		finally
		{
			if ( version == _loadVersion )
				IsLoading = false;
		}
	}

	private Task ReloadAsync() => LoadAsync( _projectId );

	/// <summary>
	/// Forgets the shown project without loading another one (project switched while the tab is closed). A load that
	/// is still running is dropped, including its error, so it can never end up with the next project.
	/// </summary>
	public void Clear()
	{
		++_loadVersion;
		_projectId = null;
		_reports = null;
		IsLoading = false;
		ShowChart();
		OnPropertyChanged( nameof( ShowsNoData ) );
	}

	/// <summary>Shows the selected chart from the loaded data; empty while nothing is loaded.</summary>
	private void ShowChart()
	{
		var reports = _reports;
		HasData = reports != null && HasAnyData( reports );

		if ( reports == null )
		{
			DoughnutItems = null;
			ChartSeriesData = [];
			Series = [];
			return;
		}

		DoughnutItems = SelectedChart.Kind switch
		{
			ProjectChartKind.Weekday => reports.WeekdayHours,
			ProjectChartKind.Month => reports.MonthHours,
			ProjectChartKind.Year => reports.YearHours,
			_ => null
		};

		ChartSeriesData = ChartData( reports, SelectedChart.Kind, IncludeHoursInCosts );
		Series = SeriesFactory( ChartSeriesData );
	}

	/// <summary>The data behind <see cref="Series"/>; empty for the doughnut charts.</summary>
	internal IReadOnlyList<ReportChartSeries> ChartSeriesData { get; private set; } = [];

	/// <summary>Builds the WPF series; replaced in tests, which run without a UI thread.</summary>
	internal Func<IEnumerable<ReportChartSeries>, ChartSeriesCollection> SeriesFactory { get; set; } = ProjectReportCharts.ToChartSeries;

	/// <summary>The column chart data of a chart kind; empty for the doughnut charts.</summary>
	internal static IReadOnlyList<ReportChartSeries> ChartData( ProjectReportsDataModel reports, ProjectChartKind kind, bool includeHoursInCosts ) => kind switch
	{
		ProjectChartKind.MonthYear => ProjectReportCharts.MonthYear( reports.MonthYearHours ),
		ProjectChartKind.Worktype => ProjectReportCharts.Worktype( reports.WorktypeHours ),
		ProjectChartKind.CostAllocation => ProjectReportCharts.CostAllocation( reports.CostAllocationLines, includeHoursInCosts ),
		ProjectChartKind.CostDeclarations => ProjectReportCharts.CostDeclarations( reports.CostDeclarationLines, reports.CostAllocationLines.Sum( item => item.TimeCosts ) ),
		_ => []
	};

	private static bool HasAnyData( ProjectReportsDataModel reports ) =>
		reports.WorktypeHours.Any( item => item.Hours > 0 ) || reports.CostDeclarationLines.Count > 0;
}
