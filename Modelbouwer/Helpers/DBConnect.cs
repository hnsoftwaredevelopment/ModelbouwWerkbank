namespace Modelbouwer.Helpers;

/// <summary>
/// Builds the MySQL connection string from settings on this machine.
/// Credentials are read from environment variables and never stored in the repository.
/// </summary>
public static class DBConnect
{
	public const string PasswordVariable = "MODELBOUWER_DB_PASSWORD";
	public const string UserVariable = "MODELBOUWER_DB_USER";
	public const string ServerVariable = "MODELBOUWER_DB_SERVER";
	public const string PortVariable = "MODELBOUWER_DB_PORT";

	public const string DefaultUser = "root";
	public const uint DefaultPort = 3306;

	private static readonly Lazy<string> _connectionString =
		new( () => Build( SettingsSnapshot(), () => IpHelper.GetIP() ) );

	/// <summary>
	/// Connection string for the modelbuilder database: the database chosen at start-up (KAN-379), otherwise built
	/// once per process from the variables.
	/// </summary>
	public static string ConnectionString => Current?.ConnectionString ?? _connectionString.Value;

	/// <summary>The database chosen at start-up; null until then (tools, tests).</summary>
	public static DatabaseConnection? Current { get; private set; }

	/// <summary>Uses <paramref name="connection"/> for the rest of this process.</summary>
	public static void Use( DatabaseConnection connection ) => Current = connection;

	/// <summary>
	/// True when a database password is available on this machine.
	/// </summary>
	public static bool IsPasswordConfigured => !string.IsNullOrWhiteSpace( ReadSetting( PasswordVariable ) );

	/// <summary>
	/// Builds a connection string. The server comes from <see cref="ServerVariable"/> when set,
	/// otherwise from the configured server (modelbouwer.config).
	/// </summary>
	public static string Build( Func<string, string?> getVariable, Func<string> getConfiguredServer )
	{
		var server = getVariable( ServerVariable );
		var portText = getVariable( PortVariable );
		var user = getVariable( UserVariable );

		var builder = new MySqlConnectionStringBuilder
		{
			Server = string.IsNullOrWhiteSpace( server ) ? getConfiguredServer() : server.Trim(),
			Port = uint.TryParse( portText, out var port ) ? port : DefaultPort,
			Database = DBNames.Database,
			UserID = string.IsNullOrWhiteSpace( user ) ? DefaultUser : user.Trim(),
			Password = getVariable( PasswordVariable ) ?? string.Empty
		};

		return builder.ConnectionString;
	}

	/// <summary>
	/// A database setting (KAN-421): the MODELBOUWER_DB_* variables when a password variable is set, as before;
	/// otherwise the settings saved for this computer by the setup window. The two sources are never mixed, so a
	/// saved server never ends up next to a password from a variable. Other names are always read as variables.
	/// </summary>
	public static string? ReadSetting( string name ) =>
		ReadSetting( name, ReadVariable, DatabaseCredentialStore.Load );

	/// <summary>
	/// <see cref="ReadSetting(string)"/> for one choice of a connection: the saved settings are read at most once, so
	/// server, port, user and password always come from the same version of the file (PR #96 review).
	/// </summary>
	public static Func<string, string?> SettingsSnapshot() =>
		SettingsSnapshot( ReadVariable, DatabaseCredentialStore.Load );

	internal static Func<string, string?> SettingsSnapshot( Func<string, string?> readVariable, Func<StoredDatabaseConnection?> loadStored )
	{
		var stored = new Lazy<StoredDatabaseConnection?>( loadStored );
		return name => ReadSetting( name, readVariable, () => stored.Value );
	}

	internal static string? ReadSetting( string name, Func<string, string?> readVariable, Func<StoredDatabaseConnection?> loadStored )
	{
		if ( name is not (PasswordVariable or UserVariable or ServerVariable or PortVariable)
			|| !string.IsNullOrWhiteSpace( readVariable( PasswordVariable ) ) )
			return readVariable( name );

		var stored = loadStored();
		return stored == null ? readVariable( name ) : DatabaseCredentialStore.Value( name, stored );
	}

	/// <summary>
	/// Reads a variable from the process first and falls back to the Windows user environment,
	/// so a value set after Visual Studio was started is still found.
	/// </summary>
	internal static string? ReadVariable( string name )
	{
		var value = Environment.GetEnvironmentVariable( name );
		return string.IsNullOrWhiteSpace( value )
			? Environment.GetEnvironmentVariable( name, EnvironmentVariableTarget.User )
			: value;
	}
}
