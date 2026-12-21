namespace Modelbouwer.Models;

public partial class ProjectWorkStats : ObservableObject
{
	[ObservableProperty] private DateTime _startDate;

	[ObservableProperty] private double _totalHours;
}