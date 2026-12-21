namespace Modelbouwer.Helpers;

/// <summary>What the start does with the chosen database (KAN-433).</summary>
public enum StartupDatabaseOutcome
{
	/// <summary>Complete, not checked (development version) or not checkable: start as before.</summary>
	Start,

	/// <summary>Incomplete on a pc with the database variables (the developer's laptops): warn, then start.</summary>
	WarnAndStart,

	/// <summary>Incomplete on an installed version with its own settings: the setup window instead of the app.</summary>
	AskSetup
}

/// <summary>
/// KAN-433: an installed version checks before it starts that the chosen database has every table, view, routine and
/// start row; opening a connection alone does not show that. A development version skips the check.
/// </summary>
public static class DatabaseStartupCheck
{
	/// <summary>The missing parts, or null when the database is not there or cannot be checked; tests replace it.</summary>
	internal static Func<string, string, CancellationToken, Task<IReadOnlyList<string>?>> FindMissing { get; set; } =
		DatabaseCreator.FindMissingPartsAsync;

	public static async Task<(StartupDatabaseOutcome Outcome, IReadOnlyList<string> Missing)> CheckAsync(
		DatabaseConnection connection, bool development, bool useVariables, CancellationToken cancellationToken = default )
	{
		if ( development )
			return (StartupDatabaseOutcome.Start, [ ]);

		var missing = await FindMissing( connection.ConnectionString, DatabaseName( connection ), cancellationToken );
		if ( missing is not { Count: > 0 } )
			return (StartupDatabaseOutcome.Start, [ ]);

		return (useVariables ? StartupDatabaseOutcome.WarnAndStart : StartupDatabaseOutcome.AskSetup, missing);
	}

	/// <summary>The database in the connection, or the standard name when it names none.</summary>
	public static string DatabaseName( DatabaseConnection connection )
	{
		var name = new MySqlConnectionStringBuilder( connection.ConnectionString ).Database;
		return string.IsNullOrWhiteSpace( name ) ? DBNames.Database : name;
	}
}