namespace Modelbouwer.Models;

public partial class ProjectModel : ObservableObject
{
	private bool _projectClosed;
	public bool ProjectClosed
	{
		get => _projectClosed;
		set
		{
			if ( _projectClosed == value )
				return;

			_projectClosed = value;
			OnPropertyChanged();

			// Notify dependent properties
			OnPropertyChanged( nameof( ProjectDisplayEndDate ) );
			OnPropertyChanged( nameof( ProjectEndDateDisplay ) );
		}
	}

	[ObservableProperty] private int _projectId;

	[ObservableProperty] private string? _projectCode;

	[ObservableProperty] private string? _projectAverageHoursPerDay;

	[ObservableProperty] private string? _projectAverageHoursPerDayLong;

	[ObservableProperty] private string? _projectBuildDays;

	[ObservableProperty] private string? _projectCreated;

	private DateOnly? _projectEndDate;
	public DateOnly? ProjectEndDate
	{
		get => _projectEndDate;
		set
		{
			if ( _projectEndDate == value )
				return;

			_projectEndDate = value;
			OnPropertyChanged();
			OnPropertyChanged( nameof( ProjectDisplayEndDate ) );
			OnPropertyChanged( nameof( ProjectEndDateDisplay ) );
		}
	}

	[ObservableProperty] private int? _projectExpectedTime;

	[ObservableProperty] private DateOnly? _projectExpectedEndDate;

	// The forecast fills the end date column of an open project (PR #85 review)
	partial void OnProjectExpectedEndDateChanged( DateOnly? value )
	{
		OnPropertyChanged( nameof( ProjectDisplayEndDate ) );
		OnPropertyChanged( nameof( ProjectEndDateDisplay ) );
	}

	[ObservableProperty] private string? _projectExpectedWorkdays;

	[ObservableProperty] private string? _projectExpectedWorkdaysText;

	[ObservableProperty] private string? _projectLongestWorkday;

	[ObservableProperty] private string? _projectLongestWorkdayHours;

	[ObservableProperty] private string? _projectMaterialCosts;

	[ObservableProperty] private string? _projectModified;

	[ObservableProperty] private string? _projectName;

	[ObservableProperty] private string? _projectSearchField;

	[ObservableProperty] private string? _projectShortestWorkday;

	[ObservableProperty] private string? _projectShortestWorkdayHours;

	[ObservableProperty] private DateOnly? _projectStartDate;

	[ObservableProperty] private string? _projectTimeCosts;

	[ObservableProperty] private string? _projectTodoTime;

	[ObservableProperty] private string? _projectTodoWorkdays;

	[ObservableProperty] private string? _projectTodoWorkdaysText;

	[ObservableProperty] private string? _projectTotalCosts;

	[ObservableProperty] private string? _projectTotalTimeInHours;

	[ObservableProperty] private string? _projectTotalTimeInText;

	[ObservableProperty] private double _projectImageRotationAngle;

	[ObservableProperty] private byte[]? _projectImage;

	[ObservableProperty] private string? _projectMemo;

	// Define the property that you want to use in TLists (for example in the errorList
	public string? Name => ProjectName;

	public DateOnly? ProjectDisplayEndDate
	{
		get
		{
			if ( ProjectClosed )
				return ProjectEndDate;

			return ProjectExpectedEndDate;
		}
	}

	public string? ProjectStartDateDisplay => ProjectStartDate?.ToString( "dd-MM-yyyy", CultureInfo.CurrentCulture );

	public string? ProjectEndDateDisplay => ProjectDisplayEndDate?.ToString( "dd-MM-yyyy", CultureInfo.CurrentCulture );

	public static readonly Dictionary<string, string[]> ColumnMappings = new()
	{
		[nameof(ProjectId)] = [ "ID" ],

		[nameof(ProjectCode)] =
		[
			"Zoeknaam",
			"Search name",
			"Suchname" ],

		[nameof(ProjectName)] = [
			"Projectnaam",
			"Project name",
			"Projektname" ],

		[nameof(ProjectStartDate)] = [
			"Start datum",
			"Start date",
			"Startdatum" ],

		[nameof(ProjectEndDate)] = [
			"Eind datum",
			"End date",
			"Endedatum" ],

		[nameof(ProjectClosed)] = [
			"Voltooid",
			"Completed",
			"Vollendet" ]
	};

	// Mapping dictionary for mapping Database Header to Property name
	public static readonly Dictionary<string, string> HeaderToPropertyMap = new()
		{
		{ DBNames.ProjectFieldNameId, "ProjectId" },
		{ DBNames.ProjectFieldNameCode, "ProjectCode"},
		{ DBNames.ProjectFieldNameName, "ProjectName"},
		{ DBNames.ProjectFieldNameStartDate, "ProjectStartDate"},
		{ DBNames.ProjectFieldNameEndDate, "ProjectEndDate"},
		{ DBNames.ProjectFieldNameExpectedTime, "ProjectExpectedTime"},
		{ DBNames.ProjectFieldNameImage, "ProjectImage" },
		{ DBNames.ProjectFieldNameImageRotationAngle, "ProjectImageRotationAngle" },
		{ DBNames.ProjectFieldNameMemo, "ProjectMemo" },
		{ DBNames.ProjectFieldNameClosed, "ProjectClosed"},
		};
}