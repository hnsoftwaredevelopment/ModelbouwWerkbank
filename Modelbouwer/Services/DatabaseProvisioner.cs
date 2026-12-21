namespace Modelbouwer.Services;

/// <summary>Outcome of <see cref="DatabaseProvisioner"/>; the number is the exit code the installer reads.</summary>
public enum ProvisionResult
{
	/// <summary>The database is there and complete, and the settings are saved for this computer.</summary>
	Ready = 0,

	/// <summary>The request file is missing or incomplete.</summary>
	InvalidRequest = 1,

	AccessDenied = 2,
	Unreachable = 3,
	ConnectionFailed = 4,

	/// <summary>A database with that name was already there but misses parts; nothing was changed or saved.</summary>
	Incomplete = 5,

	/// <summary>The database could not be made; the logon is saved, so the setup window makes it at the first start.</summary>
	CreateFailed = 6,

	SaveFailed = 7,

	/// <summary>A database made here was incomplete and could not be removed; the saved logon was removed again.</summary>
	CleanupFailed = 8,

	/// <summary>Made elsewhere during this run and incomplete: left alone, and the logon saved by this run removed again.</summary>
	IncompleteElsewhere = 9
}

/// <summary>What the installer asks for: where the server is, how to log on and the language of the start data.</summary>
public sealed record ProvisionRequest( string Server, uint Port, string User, string Password, string Language );

/// <summary>
/// KAN-406: sets up the database for the installer, without a window. The installer writes a request file
/// (key=value lines) and starts the app with <c>--provision &lt;file&gt;</c>; the file is deleted as soon as it is read,
/// because it holds the password. The database is created when it is not there yet, an existing complete database is
/// used as it is, and the settings are saved for this computer. The settings are saved as soon as the logon works, before
/// the database is made: the installer may have chosen the password itself, and the first start must still know it to
/// make the database in the setup window (PR #101 review). A database made here that turns out incomplete is removed again.
/// When the logon fails, or an existing database is incomplete, nothing is saved.
/// </summary>
public static class DatabaseProvisioner
{
	public const string Argument = "--provision";

	internal static Func<string, string, CancellationToken, Task<ServerCheckResult>> CheckServer { get; set; } = DatabaseCreator.CheckServerAsync;
	internal static Func<string, string, string, CancellationToken, Task<DatabaseCreateResult>> CreateDatabase { get; set; } = DatabaseCreator.CreateAsync;
	internal static Action<StoredDatabaseConnection> SaveSettings { get; set; } = DatabaseCredentialStore.Save;
	internal static Func<string, string, CancellationToken, Task> DropDatabase { get; set; } = DatabaseCreator.DropAsync;
	internal static Action DeleteSettings { get; set; } = DatabaseCredentialStore.Delete;

	/// <summary>Reads the request from <paramref name="path"/>, deletes the file and sets up the database.</summary>
	public static async Task<ProvisionResult> RunFromFileAsync( string? path )
	{
		var request = ReadAndDelete( path );
		return request == null ? ProvisionResult.InvalidRequest : await RunAsync( request );
	}

	/// <summary>The request in the file, or null when it is missing or incomplete. The file is always deleted.</summary>
	internal static ProvisionRequest? ReadAndDelete( string? path )
	{
		if ( string.IsNullOrWhiteSpace( path ) || !File.Exists( path ) )
			return null;

		try
		{
			var values = new Dictionary<string, string>( StringComparer.OrdinalIgnoreCase );
			foreach ( var line in File.ReadAllLines( path, Encoding.UTF8 ) )
			{
				var split = line.IndexOf( '=' );
				if ( split > 0 )
					values [ line [ ..split ].Trim() ] = line [ ( split + 1 ).. ];
			}

			if ( !values.TryGetValue( "server", out var server ) || string.IsNullOrWhiteSpace( server )
				|| !values.TryGetValue( "password", out var secret ) || string.IsNullOrEmpty( secret ) )
				return null;

			var port = values.TryGetValue( "port", out var portText )
				&& uint.TryParse( portText.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var number ) && number is >= 1 and <= 65535
				? number
				: DBConnect.DefaultPort;
			var user = values.TryGetValue( "user", out var userText ) && !string.IsNullOrWhiteSpace( userText ) ? userText.Trim() : DBConnect.DefaultUser;
			var language = values.TryGetValue( "language", out var languageText ) ? languageText.Trim() : string.Empty;

			return new ProvisionRequest( server.Trim(), port, user, secret, DatabaseSeed.For( language ).Language );
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			return null;
		}
		finally
		{
			try
			{
				File.Delete( path );
			}
			catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
			{
				Trace.TraceWarning( $"Provision request could not be deleted: {ex.GetType().Name}" );
			}
		}
	}

	/// <summary>Sets up the database for <paramref name="request"/>.</summary>
	public static async Task<ProvisionResult> RunAsync( ProvisionRequest request )
	{
		var connectionString = new MySqlConnectionStringBuilder
		{
			Server = request.Server,
			Port = request.Port,
			Database = DBNames.Database,
			UserID = request.User,
			Password = request.Password
		}.ConnectionString;

		var check = await CheckServer( connectionString, DBNames.Database, CancellationToken.None );
		if ( Problem( check ) is { } problem )
			return problem;

		var settings = new StoredDatabaseConnection( request.Server, request.Port, request.User, request.Password );
		if ( check.DatabaseExists )
		{
			// A database that was already there is left as it is. When it is incomplete the logon is not saved either:
			// the app must not start on it, and the user typed this password in the installer (PR #101 review).
			if ( !check.DatabaseComplete )
				return ProvisionResult.Incomplete;
			return Save( settings ) ? ProvisionResult.Ready : ProvisionResult.SaveFailed;
		}

		// Saved before the database is made: the installer may have chosen the password itself (PR #101 review)
		if ( !Save( settings ) )
			return ProvisionResult.SaveFailed;

		// From here on the logon is saved: every failure returns CreateFailed, or removes the logon again (PR #101 review)
		var createdHere = false;
		try
		{
			// A creation that fails removes its own database again (DatabaseCreator.CreateAsync)
			createdHere = await CreateDatabase( connectionString, DBNames.Database, request.Language, CancellationToken.None ) == DatabaseCreateResult.Created;
		}
		catch ( Exception ex ) when ( ex is MySqlException or InvalidOperationException or IOException )
		{
			Trace.TraceWarning( $"Provisioning could not create the database: {ex.Message}" );
			return ProvisionResult.CreateFailed;
		}

		check = await CheckServer( connectionString, DBNames.Database, CancellationToken.None );
		if ( Problem( check ) != null || !check.DatabaseExists )
			return ProvisionResult.CreateFailed;
		if ( check.DatabaseComplete )
			return ProvisionResult.Ready;

		// Someone else made it in the meantime and it is incomplete: theirs, so left alone, and the app must not start on it
		if ( !createdHere )
			return Forget( ProvisionResult.IncompleteElsewhere );

		// Made in this run but incomplete: removed again, so the setup window can make it anew at the first start
		// with the saved logon. It was not there before, so no data of the user is lost.
		try
		{
			await DropDatabase( connectionString, DBNames.Database, CancellationToken.None );
			return ProvisionResult.CreateFailed;
		}
		catch ( Exception ex ) when ( ex is MySqlException or InvalidOperationException )
		{
			Trace.TraceWarning( $"Provisioning could not remove the incomplete database: {ex.Message}" );
			return Forget( ProvisionResult.CleanupFailed );
		}
	}

	/// <summary>Removes the saved logon again, so the app does not start on an incomplete database.</summary>
	private static ProvisionResult Forget( ProvisionResult result )
	{
		try
		{
			DeleteSettings();
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			Trace.TraceWarning( $"Provisioning could not remove the saved settings: {ex.GetType().Name}" );
		}
		return result;
	}
	private static bool Save( StoredDatabaseConnection settings )
	{
		try
		{
			SaveSettings( settings );
			return true;
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException )
		{
			Trace.TraceWarning( $"Provisioning could not save the settings: {ex.GetType().Name}" );
			return false;
		}
	}
	private static ProvisionResult? Problem( ServerCheckResult check ) =>
		check.Problem switch
		{
			ServerCheckProblem.None => null,
			ServerCheckProblem.AccessDenied => ProvisionResult.AccessDenied,
			ServerCheckProblem.Unreachable => ProvisionResult.Unreachable,
			_ => ProvisionResult.ConnectionFailed
		};
}
