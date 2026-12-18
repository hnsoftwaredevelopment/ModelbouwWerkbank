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

	/// <summary>A database with that name exists but misses parts; nothing was changed or saved.</summary>
	Incomplete = 5,

	CreateFailed = 6,
	SaveFailed = 7
}

/// <summary>What the installer asks for: where the server is, how to log on and the language of the start data.</summary>
public sealed record ProvisionRequest( string Server, uint Port, string User, string Password, string Language );

/// <summary>
/// KAN-406: sets up the database for the installer, without a window. The installer writes a request file
/// (key=value lines) and starts the app with <c>--provision &lt;file&gt;</c>; the file is deleted as soon as it is read,
/// because it holds the password. The database is created when it is not there yet, an existing complete database is
/// used as it is, and the settings are saved for this computer. When anything fails nothing is saved, so the setup
/// window asks again at the first start.
/// </summary>
public static class DatabaseProvisioner
{
	public const string Argument = "--provision";

	internal static Func<string, string, CancellationToken, Task<ServerCheckResult>> CheckServer { get; set; } = DatabaseCreator.CheckServerAsync;
	internal static Func<string, string, string, CancellationToken, Task<DatabaseCreateResult>> CreateDatabase { get; set; } = DatabaseCreator.CreateAsync;
	internal static Action<StoredDatabaseConnection> SaveSettings { get; set; } = DatabaseCredentialStore.Save;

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

		if ( !check.DatabaseExists )
		{
			try
			{
				await CreateDatabase( connectionString, DBNames.Database, request.Language, CancellationToken.None );
			}
			catch ( Exception ex ) when ( ex is MySqlException or InvalidOperationException or IOException )
			{
				Trace.TraceWarning( $"Provisioning could not create the database: {ex.Message}" );
				return ProvisionResult.CreateFailed;
			}

			check = await CheckServer( connectionString, DBNames.Database, CancellationToken.None );
			if ( Problem( check ) is { } after )
				return after;
			if ( !check.DatabaseExists )
				return ProvisionResult.CreateFailed;
		}

		if ( !check.DatabaseComplete )
			return ProvisionResult.Incomplete;

		try
		{
			SaveSettings( new StoredDatabaseConnection( request.Server, request.Port, request.User, request.Password ) );
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException )
		{
			Trace.TraceWarning( $"Provisioning could not save the settings: {ex.GetType().Name}" );
			return ProvisionResult.SaveFailed;
		}

		return ProvisionResult.Ready;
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
