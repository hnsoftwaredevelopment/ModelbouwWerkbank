namespace Modelbouwer.Helpers;

// KAN-379: which database the app uses. An installed version (Release) always uses the production database on the
// NAS. A development version (Debug, the test versions) tries the NAS first and falls back to the local MySQL server,
// which is always a test environment; the developer can also choose one of the two.

/// <summary>The kind of database the app works with.</summary>
public enum DatabaseTarget
{
	/// <summary>The production database on the NAS.</summary>
	Production,

	/// <summary>The local MySQL server: a test environment.</summary>
	Test
}

/// <summary>What the developer chose in a development version.</summary>
public enum DatabaseChoice
{
	/// <summary>The NAS when it can be reached, otherwise the local test server.</summary>
	Automatic,
	Production,
	Test
}

/// <summary>A database the app can connect to.</summary>
public sealed record DatabaseConnection( DatabaseTarget Target, string Server, string ConnectionString );

/// <summary>
/// The outcome of choosing a database: the connection, or a message why there is none. When a development version
/// chose one database that cannot be reached while the other one can, <see cref="Unreachable"/> and
/// <see cref="Alternative"/> say which, so the app can offer to start with the other one (KAN-402).
/// </summary>
public sealed record DatabaseSelection( DatabaseConnection? Connection, string? Problem,
	DatabaseConnection? Unreachable = null, DatabaseConnection? Alternative = null );

/// <summary>KAN-402: what the user chose when the chosen database could not be reached at start-up.</summary>
public enum DatabaseFallbackAnswer
{
	/// <summary>Back to Automatic; start with the database that can be reached.</summary>
	Automatic,

	/// <summary>Keep the other database as the fixed choice and start with it.</summary>
	UseAlternative,

	/// <summary>Do not start.</summary>
	Close
}

public static class DatabaseSelector
{
	// Production in a development version: the variables the database scripts in Tools use as well
	public const string ProdPasswordVariable = "MODELBOUWER_PROD_DB_PASSWORD";
	public const string ProdUserVariable = "MODELBOUWER_PROD_DB_USER";
	public const string ProdServerVariable = "MODELBOUWER_PROD_DB_SERVER";
	public const string ProdPortVariable = "MODELBOUWER_PROD_DB_PORT";

	public const string LocalServer = "localhost";

	/// <summary>How long a development version tries the NAS before it uses the local test server.</summary>
	public const int ProbeSeconds = 3;

	/// <summary>True in a test version (Debug build); an installed version is a Release build.</summary>
#if DEBUG
	public const bool IsDevelopmentBuild = true;
#else
	public const bool IsDevelopmentBuild = false;
#endif

	/// <summary>
	/// The production database. Installed: <see cref="DBConnect"/> as it always was (MODELBOUWER_DB_* and
	/// modelbouwer.config). Development: the MODELBOUWER_PROD_DB_* variables, with the server of the NAS from
	/// modelbouwer.config.external when no server variable is set. Null without a password.
	/// </summary>
	internal static DatabaseConnection? Production( bool development, Func<string, string?> getVariable,
		Func<string?> externalServer, Func<string> configuredServer )
	{
		if ( !development )
		{
			if ( string.IsNullOrWhiteSpace( getVariable( DBConnect.PasswordVariable ) ) )
				return null;

			var connection = DBConnect.Build( getVariable, configuredServer );
			return new DatabaseConnection( DatabaseTarget.Production, new MySqlConnectionStringBuilder( connection ).Server, connection );
		}

		var secret = getVariable( ProdPasswordVariable );
		var server = Trimmed( getVariable( ProdServerVariable ) ) ?? Trimmed( externalServer() );
		if ( string.IsNullOrWhiteSpace( secret ) || server == null )
			return null;

		return new DatabaseConnection( DatabaseTarget.Production, server,
			Build( server, getVariable( ProdPortVariable ), getVariable( ProdUserVariable ), secret ) );
	}

	/// <summary>
	/// The local test database: the MODELBOUWER_DB_* variables, server localhost unless MODELBOUWER_DB_SERVER says
	/// otherwise. Null without a password.
	/// </summary>
	internal static DatabaseConnection? Test( Func<string, string?> getVariable )
	{
		var secret = getVariable( DBConnect.PasswordVariable );
		if ( string.IsNullOrWhiteSpace( secret ) )
			return null;

		var server = Trimmed( getVariable( DBConnect.ServerVariable ) ) ?? LocalServer;
		return new DatabaseConnection( DatabaseTarget.Test, server,
			Build( server, getVariable( DBConnect.PortVariable ), getVariable( DBConnect.UserVariable ), secret ) );
	}

	/// <summary>
	/// KAN-400: a development version on the local test database offers the switch to the NAS only when the NAS can be
	/// reached now: with the same production settings and the same short check as at start-up.
	/// </summary>
	public static async Task<bool> CanReachProductionAsync( Func<string, string?> getVariable, Func<string?> externalServer,
		Func<string> configuredServer, Func<DatabaseConnection, Task<bool>> canConnect )
	{
		var production = Production( development: true, getVariable, externalServer, configuredServer );
		return production != null && await canConnect( production );
	}

	/// <summary>Chooses the database and checks that it can be reached.</summary>
	public static async Task<DatabaseSelection> SelectAsync( DatabaseChoice choice, bool development,
		Func<string, string?> getVariable, Func<string?> externalServer, Func<string> configuredServer,
		Func<DatabaseConnection, Task<bool>> canConnect )
	{
		var production = Production( development, getVariable, externalServer, configuredServer );

		if ( !development )
		{
			if ( production == null )
				return new( null, string.Format( CultureInfo.CurrentCulture, Lang.StartupDatabasePasswordMissingMessage, DBConnect.PasswordVariable ) );

			return await canConnect( production )
				? new( production, null )
				: new( null, string.Format( CultureInfo.CurrentCulture, Lang.DatabaseNasUnreachable, production.Server ) );
		}

		var test = Test( getVariable );
		switch ( choice )
		{
			case DatabaseChoice.Production:
				if ( production == null )
					return new( null, string.Format( CultureInfo.CurrentCulture, Lang.DatabaseProductionNotConfigured, ProdPasswordVariable ) );
				return await canConnect( production )
					? new( production, null )
					: new( null, string.Format( CultureInfo.CurrentCulture, Lang.DatabaseNasUnreachable, production.Server ), production,
						await ReachableOrNullAsync( test, canConnect ) );

			case DatabaseChoice.Test:
				if ( test == null )
					return new( null, string.Format( CultureInfo.CurrentCulture, Lang.StartupDatabasePasswordMissingMessage, DBConnect.PasswordVariable ) );
				return await canConnect( test )
					? new( test, null )
					: new( null, string.Format( CultureInfo.CurrentCulture, Lang.DatabaseTestUnreachable, test.Server ), test,
						await ReachableOrNullAsync( production, canConnect ) );

			default:
				if ( production != null && await canConnect( production ) )
					return new( production, null );
				if ( test != null && await canConnect( test ) )
					return new( test, null );
				if ( production == null && test == null )
					return new( null, string.Format( CultureInfo.CurrentCulture, Lang.StartupDatabasePasswordMissingMessage, DBConnect.PasswordVariable ) );
				return new( null, string.Format( CultureInfo.CurrentCulture, Lang.DatabaseNoneReachable, production?.Server ?? "-", test?.Server ?? "-" ) );
		}
	}

	private static async Task<DatabaseConnection?> ReachableOrNullAsync( DatabaseConnection? connection,
		Func<DatabaseConnection, Task<bool>> canConnect ) =>
		connection != null && await canConnect( connection ) ? connection : null;

	/// <summary>
	/// KAN-402: the database to start with after the user answered the question about the unreachable choice, and
	/// the choice to keep. Null when the app does not start.
	/// </summary>
	public static DatabaseConnection? ApplyFallback( DatabaseSelection selection, DatabaseFallbackAnswer answer,
		Action<DatabaseChoice> saveChoice )
	{
		if ( selection.Alternative is not { } alternative )
			return null;

		switch ( answer )
		{
			case DatabaseFallbackAnswer.Automatic:
				saveChoice( DatabaseChoice.Automatic );
				return alternative;

			case DatabaseFallbackAnswer.UseAlternative:
				saveChoice( alternative.Target == DatabaseTarget.Production ? DatabaseChoice.Production : DatabaseChoice.Test );
				return alternative;

			default:
				return null;
		}
	}

	/// <summary>KAN-402: the question shown when the chosen database cannot be reached but the other one can.</summary>
	public static string FallbackQuestion( DatabaseSelection selection ) =>
		selection is { Unreachable: { } unreachable, Alternative: { } alternative }
			? string.Format( CultureInfo.CurrentCulture, Lang.DatabaseFallbackMessage, DisplayName( unreachable ), DisplayName( alternative ) )
			: selection.Problem ?? string.Empty;

	/// <summary>
	/// How the app names the database in the title and the settings: "TEST (localhost)" or "PRODUCTIE (NAS)". The
	/// address of the NAS stays out of sight, also on a shared screen.
	/// </summary>
	public static string DisplayName( DatabaseConnection database ) =>
		database.Target == DatabaseTarget.Test
			? $"{Lang.DatabaseTitleTest} ({database.Server})"
			: $"{Lang.DatabaseTitleProduction} (NAS)";

	/// <summary>Opens a connection with a short time-out, to see whether a database can be reached.</summary>
	public static async Task<bool> CanConnectAsync( DatabaseConnection connection )
	{
		var builder = new MySqlConnectionStringBuilder( connection.ConnectionString ) { ConnectionTimeout = ProbeSeconds };
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( ProbeSeconds + 2 ) );
		try
		{
			await using var probe = new MySqlConnection( builder.ConnectionString );
			await probe.OpenAsync( timeout.Token );
			return true;
		}
		catch ( Exception ex ) when ( ex is MySqlException or OperationCanceledException or TimeoutException or System.Net.Sockets.SocketException or InvalidOperationException )
		{
			Trace.TraceWarning( $"Database {connection.Target} ({connection.Server}) not reachable: {ex.Message}" );
			return false;
		}
	}

	private static string Build( string server, string? portText, string? user, string password ) =>
		new MySqlConnectionStringBuilder
		{
			Server = server,
			Port = uint.TryParse( portText, out var port ) ? port : DBConnect.DefaultPort,
			Database = DBNames.Database,
			UserID = Trimmed( user ) ?? DBConnect.DefaultUser,
			Password = password
		}.ConnectionString;

	private static string? Trimmed( string? value ) => string.IsNullOrWhiteSpace( value ) ? null : value.Trim();
}

/// <summary>The database choice of a development version, kept on this computer (not in a database).</summary>
public static class DatabaseChoiceStore
{
	internal static string FilePath { get; set; } =
		Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData ), "Modelbouwer", "database-choice.txt" );

	public static DatabaseChoice Load()
	{
		try
		{
			return File.Exists( FilePath ) && Enum.TryParse<DatabaseChoice>( File.ReadAllText( FilePath ).Trim(), true, out var choice )
				? choice
				: DatabaseChoice.Automatic;
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			return DatabaseChoice.Automatic;
		}
	}

	public static void Save( DatabaseChoice choice )
	{
		Directory.CreateDirectory( Path.GetDirectoryName( FilePath )! );
		File.WriteAllText( FilePath, choice.ToString() );
	}
}
