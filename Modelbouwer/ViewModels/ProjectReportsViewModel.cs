using CommunityToolkit.Mvvm.Input;

using Syncfusion.UI.Xaml.Charts;

namespace Modelbouwer.ViewModels;

[System.Diagnostics.CodeAnalysis.SuppressMessage( "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "A view model made by the DI container: IDisposable would make the container keep every instance until the app closes. The CancellationTokenSource uses no wait handle or timer, so it holds nothing that needs releasing (KAN-438)." )]
public partial class ProjectReportsViewModel : AsyncObservableObject
{
	private readonly IProjectService _projectService;
	private readonly ITimeRegistrationService _timeRegistrationService;
	private CancellationTokenSource? _loadReportsCancellationTokenSource;

	[ObservableProperty] private ProjectModel? _selectedProject;
	[ObservableProperty] private bool _isLoading;
	[ObservableProperty] private int _selectedReportTabIndex;
	[ObservableProperty] private bool _includeHoursInCosts = true;
	[ObservableProperty] private double _hourRate;
	[ObservableProperty] private bool _weekdayShowsTable;
	[ObservableProperty] private bool _monthShowsTable;
	[ObservableProperty] private bool _yearShowsTable;
	[ObservableProperty] private bool _monthYearShowsTable;
	[ObservableProperty] private bool _workTypeShowsTable;
	[ObservableProperty] private bool _costAllocationShowsTable;
	[ObservableProperty] private bool _costDeclarationsShowsTable;
	[ObservableProperty] private ChartSeriesCollection _monthYearStackedSeries = [];
	[ObservableProperty] private ChartSeriesCollection _worktypeStackedSeries = [];
	[ObservableProperty] private ChartSeriesCollection _costAllocationStackedSeries = [];
	[ObservableProperty] private ChartSeriesCollection _costDeclarationStackedSeries = [];

	public ObservableCollection<ProjectModel> Projects { get; } = [ ];
	public ObservableCollection<TimeReportItemModel> WeekdayHours { get; } = [ ];
	public ObservableCollection<TimeReportItemModel> MonthHours { get; } = [ ];
	public ObservableCollection<TimeReportItemModel> YearHours { get; } = [ ];
	public ObservableCollection<TimeReportItemModel> MonthYearHours { get; } = [ ];
	public ObservableCollection<TimeReportItemModel> WorktypeHours { get; } = [ ];
	public ObservableCollection<CostAllocationReportItemModel> CostAllocationLines { get; } = [ ];
	public ObservableCollection<CostDeclarationReportItemModel> CostDeclarationLines { get; } = [ ];
	public ObservableCollection<CostReportItemModel> CostDeclarationSummary { get; } = [ ];

	public IAsyncRelayCommand RefreshCommand { get; }

	public double TotalHours => WorktypeHours.Sum( item => item.Hours );
	public double TotalMaterialCosts => CostDeclarationLines.Sum( item => item.TotalCosts );
	public double TotalReportCosts => CostDeclarationSummary.Sum( item => item.TotalCosts );
	public string HourRateDisplay => HourRate.ToString( "C2", CultureInfo.CurrentCulture );
	public bool HasReportData =>
		WeekdayHours.Count > 0 ||
		MonthHours.Count > 0 ||
		YearHours.Count > 0 ||
		MonthYearHours.Count > 0 ||
		WorktypeHours.Count > 0 ||
		CostAllocationLines.Count > 0 ||
		CostDeclarationLines.Count > 0;

	public ProjectReportsViewModel( IProjectService projectService, ITimeRegistrationService timeRegistrationService )
	{
		_projectService = projectService;
		_timeRegistrationService = timeRegistrationService;
		RefreshCommand = new AsyncRelayCommand( StartLoadReportsAsync, () => SelectedProject != null && !IsLoading );

		ObserveBackgroundTask( LoadProjectsAsync() );
	}

	public void SelectReportTab( int tabIndex ) => SelectedReportTabIndex = tabIndex;

	partial void OnSelectedProjectChanged( ProjectModel? value )
	{
		RefreshCommand.NotifyCanExecuteChanged();
		ObserveBackgroundTask( StartLoadReportsAsync() );
	}

	partial void OnIsLoadingChanged( bool value ) => RefreshCommand.NotifyCanExecuteChanged();

	partial void OnIncludeHoursInCostsChanged( bool value ) => ObserveBackgroundTask( StartLoadReportsAsync() );

	private async Task LoadProjectsAsync()
	{
		IsLoading = true;
		try
		{
			var projectsTask = _projectService.GetAllProjectsAsync();
			var hourRateTask = _timeRegistrationService.GetHourRateAsync();

			await Task.WhenAll( projectsTask, hourRateTask );

			Projects.Clear();
			foreach ( var project in await projectsTask )
				Projects.Add( project );

			HourRate = await hourRateTask;
			OnPropertyChanged( nameof( HourRateDisplay ) );
			SelectedProject = Projects.FirstOrDefault();
		}
		finally
		{
			IsLoading = false;
		}
	}

	private Task StartLoadReportsAsync()
	{
		_loadReportsCancellationTokenSource?.Cancel();
		_loadReportsCancellationTokenSource?.Dispose();
		_loadReportsCancellationTokenSource = new CancellationTokenSource();
		var cancellationToken = _loadReportsCancellationTokenSource.Token;

		return LoadReportsAsync( cancellationToken );
	}

	private async Task LoadReportsAsync( CancellationToken cancellationToken )
	{
		var selectedProject = SelectedProject;
		if ( selectedProject == null )
			return;

		IsLoading = true;
		try
		{
			var reports = await PerformanceTrace.MeasureAsync(
				$"{nameof( ProjectReportsViewModel )}.{nameof( LoadReportsAsync )}",
				() => _timeRegistrationService.GetProjectReportsAsync( selectedProject.ProjectId, IncludeHoursInCosts, HourRate, cancellationToken ) );
			cancellationToken.ThrowIfCancellationRequested();

			ReplaceItems( WeekdayHours, reports.WeekdayHours );
			ReplaceItems( MonthHours, reports.MonthHours );
			ReplaceItems( YearHours, reports.YearHours );
			ReplaceItems( MonthYearHours, reports.MonthYearHours );
			ReplaceItems( WorktypeHours, reports.WorktypeHours );
			ReplaceItems( CostAllocationLines, reports.CostAllocationLines );
			ReplaceItems( CostDeclarationLines, reports.CostDeclarationLines );
			ReplaceItems( CostDeclarationSummary, reports.CostDeclarationSummary );
			BuildCharts();
		}
		finally
		{
			if ( !cancellationToken.IsCancellationRequested )
				IsLoading = false;

			OnPropertyChanged( nameof( TotalHours ) );
			OnPropertyChanged( nameof( TotalMaterialCosts ) );
			OnPropertyChanged( nameof( TotalReportCosts ) );
			OnPropertyChanged( nameof( HasReportData ) );
		}
	}

	private static void ReplaceItems<T>( ObservableCollection<T> target, IEnumerable<T> items )
	{
		target.Clear();
		foreach ( var item in items )
			target.Add( item );
	}

	private void BuildCharts()
	{
		MonthYearStackedSeries = ProjectReportCharts.ToChartSeries( ProjectReportCharts.MonthYear( MonthYearHours ) );
		WorktypeStackedSeries = ProjectReportCharts.ToChartSeries( ProjectReportCharts.Worktype( WorktypeHours ) );
		CostAllocationStackedSeries = ProjectReportCharts.ToChartSeries( ProjectReportCharts.CostAllocation( CostAllocationLines, IncludeHoursInCosts ) );
		CostDeclarationStackedSeries = ProjectReportCharts.ToChartSeries( ProjectReportCharts.CostDeclarations( CostDeclarationLines, CostAllocationLines.Sum( item => item.TimeCosts ) ) );
	}
}