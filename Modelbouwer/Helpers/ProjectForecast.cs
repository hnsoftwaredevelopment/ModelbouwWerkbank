namespace Modelbouwer.Helpers;

/// <summary>
/// The expected end date of a project (KAN-376, PR #85 review): the hours still to do at the pace worked so far since
/// the start date. Used for every project in the list and for the open project.
/// </summary>
public static class ProjectForecast
{
	/// <summary>Null when there is no start date, no expected time, or no pace yet; today when the hours are done.</summary>
	public static DateTime? ExpectedEndDate( DateOnly? startDate, int? expectedHours, double workedHours, DateTime now )
	{
		if ( !startDate.HasValue || !expectedHours.HasValue || expectedHours.Value <= 0 )
			return null;

		var hoursToDo = expectedHours.Value - workedHours;
		if ( hoursToDo <= 0 )
			return now;

		var elapsedDays = ( now - startDate.Value.ToDateTime( TimeOnly.MinValue ) ).TotalDays;
		if ( elapsedDays <= 0 )
			return null;

		var hoursPerDay = workedHours / elapsedDays;
		if ( hoursPerDay <= 0 )
			return null;

		return now.AddDays( hoursToDo / hoursPerDay );
	}
}

/// <summary>Hours were booked, changed or deleted; the projects use it to renew their forecast.</summary>
public static class ProjectHours
{
	public static event EventHandler? Changed;

	public static void RaiseChanged() => Changed?.Invoke( null, EventArgs.Empty );
}
