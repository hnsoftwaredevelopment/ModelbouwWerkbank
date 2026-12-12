namespace Modelbouwer.Helpers;

/// <summary>
/// The expected end date of a project (KAN-376, PR #85 review): the hours still to do at the pace worked so far since
/// the start date. Used for every project in the list and for the open project.
/// </summary>
public static class ProjectForecast
{
	/// <summary>A forecast further away than this (100 years) is no forecast.</summary>
	public const double MaxDaysAhead = 36500;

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

		// A pace of almost nothing gives a date beyond the calendar: no forecast then (PR #85 review)
		var daysToGo = hoursToDo / hoursPerDay;
		if ( double.IsNaN( daysToGo ) || double.IsInfinity( daysToGo ) || daysToGo > MaxDaysAhead )
			return null;

		return now.AddDays( daysToGo );
	}
}

/// <summary>A screen that renews its forecast when hours change.</summary>
public interface IProjectHoursListener
{
	void OnProjectHoursChanged();
}

/// <summary>
/// Hours were booked, changed or deleted; the projects use it to renew their forecast. Listeners are held weakly, so a
/// project screen that was left is not kept alive and stops listening (PR #85 review).
/// </summary>
public static class ProjectHours
{
	private static readonly List<WeakReference<IProjectHoursListener>> _listeners = [ ];
	private static readonly object _lock = new();

	public static void Subscribe( IProjectHoursListener listener )
	{
		lock ( _lock )
			_listeners.Add( new WeakReference<IProjectHoursListener>( listener ) );
	}

	public static void RaiseChanged()
	{
		List<IProjectHoursListener> alive = [ ];
		lock ( _lock )
		{
			_listeners.RemoveAll( r => !r.TryGetTarget( out _ ) );
			foreach ( var reference in _listeners )
				if ( reference.TryGetTarget( out var listener ) )
					alive.Add( listener );
		}

		foreach ( var listener in alive )
			listener.OnProjectHoursChanged();
	}

	/// <summary>Number of listeners still alive; for tests.</summary>
	internal static int ListenerCount
	{
		get
		{
			lock ( _lock )
				return _listeners.Count( r => r.TryGetTarget( out _ ) );
		}
	}
}
