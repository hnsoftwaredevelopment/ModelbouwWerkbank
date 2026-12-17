using System.Reflection;
using System.Text.RegularExpressions;

namespace Modelbouwer.Services;

/// <summary>Outcome of <see cref="DatabaseCreator.CreateAsync"/>.</summary>
public enum DatabaseCreateResult
{
	/// <summary>The database was created and filled with the start data.</summary>
	Created,

	/// <summary>A database with that name already exists on the server; nothing was changed.</summary>
	AlreadyExists
}

/// <summary>What stopped a connection to a database server (KAN-422).</summary>
public enum ServerCheckProblem
{
	None,

	/// <summary>The server refused the user or the password.</summary>
	AccessDenied,

	/// <summary>No server answered at that name and port.</summary>
	Unreachable,

	/// <summary>Another error; the detail holds the message of the server.</summary>
	Other
}

/// <summary>
/// Outcome of <see cref="DatabaseCreator.CheckServerAsync"/>. <see cref="DatabaseComplete"/> is false when the
/// database exists but misses tables of the schema, for example after a creation that broke off (PR #96 review).
/// </summary>
public sealed record ServerCheckResult( ServerCheckProblem Problem, bool DatabaseExists, string? Detail = null, bool DatabaseComplete = true );

/// <summary>
/// Creates a new, empty ModelbouwWerkbank database with its tables, views, functions, procedures and start data
/// (KAN-420). An existing database is never touched. When a step fails, the half-made database is removed again,
/// so the next attempt starts clean.
/// </summary>
public static partial class DatabaseCreator
{
	public const string SchemaResourceName = "Modelbouwer.Resources.Database.CreateDatabase.sql";

	[GeneratedRegex( "^[A-Za-z0-9_]{1,64}$" )]
	private static partial Regex DatabaseNamePattern();

	/// <summary>The schema script that is part of the app.</summary>
	public static string LoadSchemaScript()
	{
		using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream( SchemaResourceName )
			?? throw new InvalidOperationException( $"Resource {SchemaResourceName} is missing from the app." );
		using var reader = new StreamReader( stream, Encoding.UTF8 );
		return reader.ReadToEnd();
	}

	/// <summary>True when <paramref name="databaseName"/> exists on the server of <paramref name="serverConnectionString"/>.</summary>
	public static async Task<bool> ExistsAsync( string serverConnectionString, string databaseName, CancellationToken cancellationToken = default )
	{
		using var connection = new MySqlConnection( WithoutDatabase( serverConnectionString ) );
		await connection.OpenAsync( cancellationToken );
		return await ExistsAsync( connection, databaseName, cancellationToken );
	}

	/// <summary>
	/// Creates <paramref name="databaseName"/> on the server of <paramref name="serverConnectionString"/> (the database in
	/// that connection string is ignored) and fills it with the start data for <paramref name="language"/>.
	/// </summary>
	public static async Task<DatabaseCreateResult> CreateAsync(
		string serverConnectionString,
		string databaseName,
		string? language,
		CancellationToken cancellationToken = default )
	{
		ArgumentNullException.ThrowIfNull( serverConnectionString );
		ArgumentNullException.ThrowIfNull( databaseName );
		if ( !DatabaseNamePattern().IsMatch( databaseName ) )
			throw new ArgumentException( "A database name may only hold letters, digits and underscores.", nameof( databaseName ) );

		var statements = SqlScriptSplitter.Split( LoadSchemaScript() );
		var seed = DatabaseSeed.For( language );

		using var connection = new MySqlConnection( WithoutDatabase( serverConnectionString ) );
		await connection.OpenAsync( cancellationToken );

		if ( await ExistsAsync( connection, databaseName, cancellationToken ) )
			return DatabaseCreateResult.AlreadyExists;

		await ExecuteAsync( connection, $"CREATE DATABASE `{databaseName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci", cancellationToken );

		try
		{
			await connection.ChangeDatabaseAsync( databaseName, cancellationToken );

			foreach ( var statement in statements )
				await ExecuteAsync( connection, statement, cancellationToken );

			await SeedAsync( connection, seed, cancellationToken );
		}
		catch
		{
			// Only the database made above is removed; it was not there before this call.
			await ExecuteAsync( connection, $"DROP DATABASE IF EXISTS `{databaseName}`", CancellationToken.None );
			throw;
		}

		return DatabaseCreateResult.Created;
	}

	internal static async Task SeedAsync( MySqlConnection connection, DatabaseSeed seed, CancellationToken cancellationToken )
	{
		using var transaction = await connection.BeginTransactionAsync( cancellationToken );

		var currencyIds = new Dictionary<string, int>( StringComparer.OrdinalIgnoreCase );
		var id = 1;
		foreach ( var currency in seed.Currencies )
		{
			await ExecuteAsync( connection, transaction,
				"INSERT INTO currency (Id, Code, Symbol, Name, ConversionRate) VALUES (@id, @code, @symbol, @name, @rate)",
				cancellationToken,
				("@id", id), ("@code", currency.Code), ("@symbol", currency.Symbol), ("@name", currency.Name), ("@rate", currency.ConversionRate) );
			currencyIds [ currency.Code ] = id++;
		}

		id = 1;
		foreach ( var country in seed.Countries )
		{
			var currency = seed.Currencies.First( c => c.Code == country.CurrencyCode );
			await ExecuteAsync( connection, transaction,
				"INSERT INTO country (Id, Code, Name, Defaultcurrency_Id, Defaultcurrency_Symbol) VALUES (@id, @code, @name, @currencyId, @symbol)",
				cancellationToken,
				("@id", id++), ("@code", country.Code), ("@name", country.Name), ("@currencyId", currencyIds [ country.CurrencyCode ]), ("@symbol", currency.Symbol) );
		}

		id = 1;
		foreach ( var contactType in seed.ContactTypes )
			await ExecuteAsync( connection, transaction, "INSERT INTO contacttype (Id, Name) VALUES (@id, @name)", cancellationToken,
				("@id", id++), ("@name", contactType) );

		foreach ( var unit in seed.Units )
			await ExecuteAsync( connection, transaction, "INSERT INTO unit (Name) VALUES (@name)", cancellationToken, ("@name", unit) );

		await ExecuteAsync( connection, transaction, "INSERT INTO storage (Id, ParentId, Name, FullPath) VALUES (1, NULL, @name, @name)", cancellationToken,
			("@name", seed.StorageRoot) );

		await ExecuteAsync( connection, transaction, "INSERT INTO settings (`Key`, `Value`) VALUES (@key, @value)", cancellationToken,
			("@key", DBNames.SettingsFieldNameLanguage), ("@value", seed.Language) );
		await ExecuteAsync( connection, transaction, "INSERT INTO settings (`Key`, `Value`) VALUES (@key, @value)", cancellationToken,
			("@key", DBNames.SettingsFieldNameCulture), ("@value", seed.Culture) );

		await transaction.CommitAsync( cancellationToken );
	}

	/// <summary>
	/// KAN-422: can the server be reached with these settings, and does <paramref name="databaseName"/> exist on it?
	/// Never throws for a connection problem; the result says what went wrong.
	/// </summary>
	public static async Task<ServerCheckResult> CheckServerAsync( string serverConnectionString, string databaseName, CancellationToken cancellationToken = default )
	{
		var builder = new MySqlConnectionStringBuilder( WithoutDatabase( serverConnectionString ) ) { ConnectionTimeout = 5 };
		try
		{
			using var connection = new MySqlConnection( builder.ConnectionString );
			await connection.OpenAsync( cancellationToken );
			if ( !await ExistsAsync( connection, databaseName, cancellationToken ) )
				return new ServerCheckResult( ServerCheckProblem.None, DatabaseExists: false );

			var missing = await MissingTablesAsync( connection, databaseName, cancellationToken );
			return new ServerCheckResult( ServerCheckProblem.None, DatabaseExists: true, DatabaseComplete: missing.Count == 0 );
		}
		catch ( MySqlException ex ) when ( ex.Number == 1045 )
		{
			return new ServerCheckResult( ServerCheckProblem.AccessDenied, false );
		}
		catch ( MySqlException ex ) when ( ex.Number is 0 or 1042 )
		{
			return new ServerCheckResult( ServerCheckProblem.Unreachable, false );
		}
		catch ( Exception ex ) when ( ex is System.Net.Sockets.SocketException or TimeoutException or OperationCanceledException )
		{
			return new ServerCheckResult( ServerCheckProblem.Unreachable, false );
		}
		catch ( MySqlException ex )
		{
			return new ServerCheckResult( ServerCheckProblem.Other, false, ex.Message );
		}
	}

	/// <summary>The tables the schema script creates, in its order.</summary>
	public static IReadOnlyList<string> SchemaTables => _schemaTables.Value;

	private static readonly Lazy<IReadOnlyList<string>> _schemaTables = new( () =>
		CreateTablePattern().Matches( LoadSchemaScript() ).Select( m => m.Groups [ 1 ].Value ).ToList() );

	[GeneratedRegex( @"^CREATE TABLE `([^`]+)`", RegexOptions.Multiline )]
	private static partial Regex CreateTablePattern();

	/// <summary>The tables of <see cref="SchemaTables"/> that <paramref name="databaseName"/> does not have.</summary>
	internal static async Task<IReadOnlyList<string>> MissingTablesAsync( MySqlConnection connection, string databaseName, CancellationToken cancellationToken )
	{
		using var command = new MySqlCommand(
			"SELECT TABLE_NAME FROM information_schema.TABLES WHERE TABLE_SCHEMA = @name AND TABLE_TYPE = 'BASE TABLE'", connection );
		command.Parameters.AddWithValue( "@name", databaseName );

		var present = new HashSet<string>( StringComparer.OrdinalIgnoreCase );
		using ( var reader = await command.ExecuteReaderAsync( cancellationToken ) )
		{
			while ( await reader.ReadAsync( cancellationToken ) )
				present.Add( reader.GetString( 0 ) );
		}

		return SchemaTables.Where( table => !present.Contains( table ) ).ToList();
	}

	private static async Task<bool> ExistsAsync( MySqlConnection connection, string databaseName, CancellationToken cancellationToken )
	{
		using var command = new MySqlCommand( "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME = @name", connection );
		command.Parameters.AddWithValue( "@name", databaseName );
		return Convert.ToInt64( await command.ExecuteScalarAsync( cancellationToken ), CultureInfo.InvariantCulture ) > 0;
	}

	private static string WithoutDatabase( string connectionString ) =>
		new MySqlConnectionStringBuilder( connectionString ) { Database = string.Empty }.ConnectionString;

	private static async Task ExecuteAsync( MySqlConnection connection, string sql, CancellationToken cancellationToken )
	{
		using var command = new MySqlCommand( sql, connection );
		await command.ExecuteNonQueryAsync( cancellationToken );
	}

	private static async Task ExecuteAsync( MySqlConnection connection, MySqlTransaction transaction, string sql,
		CancellationToken cancellationToken, params (string Name, object Value)[] parameters )
	{
		using var command = new MySqlCommand( sql, connection, transaction );
		foreach ( var (name, value) in parameters )
			command.Parameters.AddWithValue( name, value );
		await command.ExecuteNonQueryAsync( cancellationToken );
	}
}
