using MySql.Data.MySqlClient;

namespace Modelbouwer.UnitTests.Services;

[TestClass]
public class DatabaseCreatorTests
{
	/// <summary>
	/// Server for the test that really creates a database, for example localhost. Not set means that test is skipped,
	/// so a test run never creates anything on a server by accident. Password and user come from the usual variables.
	/// </summary>
	private const string CreateTestServerVariable = "MODELBOUWER_DB_CREATE_TEST_SERVER";

	private static readonly string [] Tables =
	[
		"currency", "country", "brand", "unit", "category", "storage", "contacttype", "supplier", "suppliercontact",
		"product", "productsupplier", "project", "worktype", "time", "productusage", "supplyorder", "supplyorderline",
		"stocklog", "settings"
	];

	[TestMethod]
	public void SchemaScript_IsPartOfTheApp()
	{
		Assert.IsFalse( string.IsNullOrWhiteSpace( DatabaseCreator.LoadSchemaScript() ) );
	}

	[TestMethod]
	public void SchemaScript_CreatesEveryTableViewAndRoutine()
	{
		var statements = SqlScriptSplitter.Split( DatabaseCreator.LoadSchemaScript() );

		foreach ( var table in Tables )
			Assert.AreEqual( 1, statements.Count( s => StartsWithCreate( s, $"CREATE TABLE `{table}`" ) ), table );

		foreach ( var other in new [] { "VIEW `view_supplyorder`", "VIEW `view_time`", "FUNCTION `GetCategoryPath`",
			"FUNCTION `GetStockLocationPath`", "PROCEDURE `GetProductsByProject`", "PROCEDURE `GetProjectEndDate`" } )
			Assert.AreEqual( 1, statements.Count( s => s.Contains( other, StringComparison.Ordinal ) ), other );

		Assert.AreEqual( Tables.Length + 6, statements.Count );
	}

	[TestMethod]
	public void SchemaTables_AreTheTablesOfTheScript()
	{
		CollectionAssert.AreEquivalent( Tables, DatabaseCreator.SchemaTables.ToArray() );
	}

	[TestMethod]
	public void SchemaScript_RunsOnAnyServerAndUnderAnyName()
	{
		var script = DatabaseCreator.LoadSchemaScript();

		// MariaDB executes MySQL version comments, a definer ties objects to one account, a start value copies our
		// own counters, and a database name in front of a table breaks a database with another name.
		StringAssert.DoesNotMatch( script, new System.Text.RegularExpressions.Regex( @"/\*!" ) );
		StringAssert.DoesNotMatch( script, new System.Text.RegularExpressions.Regex( "DEFINER", System.Text.RegularExpressions.RegexOptions.IgnoreCase ) );
		StringAssert.DoesNotMatch( script, new System.Text.RegularExpressions.Regex( @"AUTO_INCREMENT\s*=" ) );
		StringAssert.DoesNotMatch( script, new System.Text.RegularExpressions.Regex( @"modelbuilder\s*\.", System.Text.RegularExpressions.RegexOptions.IgnoreCase ) );
	}

	[TestMethod]
	public void SchemaScript_ViewsRunWithTheRightsOfTheUser()
	{
		var views = SqlScriptSplitter.Split( DatabaseCreator.LoadSchemaScript() ).Where( s => s.Contains( " VIEW ", StringComparison.Ordinal ) ).ToList();

		Assert.AreEqual( 2, views.Count );
		Assert.IsTrue( views.All( v => v.Contains( "SQL SECURITY INVOKER", StringComparison.Ordinal ) ) );
	}

	[TestMethod]
	public async Task Create_InvalidDatabaseName_IsRefusedBeforeConnecting()
	{
		await Assert.ThrowsExactlyAsync<ArgumentException>( () => DatabaseCreator.CreateAsync( "Server=nowhere", "bad name; DROP", "NL" ) );
	}

	[TestMethod]
	public async Task Create_OnARealServer_CreatesAWorkingDatabase()
	{
		var server = Environment.GetEnvironmentVariable( CreateTestServerVariable );
		if ( string.IsNullOrWhiteSpace( server ) )
			Assert.Inconclusive( $"Set {CreateTestServerVariable} to run this test against a server." );

		// Without a database: on a new server modelbuilder does not exist yet
		var connectionString = new MySqlConnectionStringBuilder( DBConnect.Build( DBConnect.ReadVariable, () => server ) )
		{
			Server = server,
			Database = string.Empty
		}.ConnectionString;
		var name = "mbw_create_test_" + Guid.NewGuid().ToString( "N" ) [ ..12 ];

		try
		{
			Assert.AreEqual( DatabaseCreateResult.Created, await DatabaseCreator.CreateAsync( connectionString, name, "DE" ) );
			Assert.AreEqual( DatabaseCreateResult.AlreadyExists, await DatabaseCreator.CreateAsync( connectionString, name, "NL" ) );

			using var connection = new MySqlConnection( new MySqlConnectionStringBuilder( connectionString ) { Database = name }.ConnectionString );
			await connection.OpenAsync();

			Assert.AreEqual( "Werkstatt", await ScalarAsync( connection, "SELECT Name FROM storage WHERE Id = 1" ) );
			Assert.AreEqual( "<keine>", await ScalarAsync( connection, "SELECT Name FROM contacttype WHERE Id = 1" ) );
			Assert.AreEqual( "€", await ScalarAsync( connection, "SELECT Symbol FROM currency WHERE Id = 1" ) );
			Assert.AreEqual( "Stück", await ScalarAsync( connection, "SELECT Name FROM unit WHERE Name = 'Stück'" ) );
			Assert.AreEqual( "DE", await ScalarAsync( connection, "SELECT `Value` FROM settings WHERE `Key` = 'Language'" ) );
			Assert.AreEqual( "0", await ScalarAsync( connection, "SELECT COUNT(*) FROM brand" ) );

			// The column defaults point at the start rows.
			await ScalarAsync( connection, "INSERT INTO supplier (Code, Name) VALUES ('S1', 'Test')" );
			await ScalarAsync( connection, "INSERT INTO suppliercontact (Supplier_Id, Name) VALUES (LAST_INSERT_ID(), 'Contact')" );
			await ScalarAsync( connection, "INSERT INTO product (Code, Name) VALUES ('P1', 'Product')" );
			Assert.AreEqual( "Deutschland", await ScalarAsync( connection, "SELECT c.Name FROM supplier s JOIN country c ON c.Id = s.Country_Id" ) );

			// Views and routines work in a database with another name than modelbuilder.
			await ScalarAsync( connection, "SELECT COUNT(*) FROM view_supplyorder" );
			await ScalarAsync( connection, "SELECT COUNT(*) FROM view_time" );
			Assert.AreEqual( "Werkstatt", await ScalarAsync( connection, "SELECT GetStockLocationPath(1)" ) );
			await ScalarAsync( connection, "CALL GetProductsByProject(1)" );

			// A complete database is recognised; one with a table missing is not (PR #96 review)
			Assert.IsTrue( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete );
			await ScalarAsync( connection, "DROP TABLE stocklog" );
			var incomplete = await DatabaseCreator.CheckServerAsync( connectionString, name );
			Assert.IsTrue( incomplete.DatabaseExists );
			Assert.IsFalse( incomplete.DatabaseComplete );
		}
		finally
		{
			using var cleanup = new MySqlConnection( connectionString );
			await cleanup.OpenAsync();
			using var drop = new MySqlCommand( $"DROP DATABASE IF EXISTS `{name}`", cleanup );
			await drop.ExecuteNonQueryAsync();
		}
	}

	/// <summary>
	/// PR #96 review: a creation that broke off after the last table (views, routines or start data missing) and could
	/// not be cleaned up must not count as a complete database. Built step by step, as an interrupted creation leaves it.
	/// </summary>
	[TestMethod]
	public async Task CheckServer_CreationBrokenOffAfterTheTables_IsIncompleteUntilTheLastStep()
	{
		var server = Environment.GetEnvironmentVariable( CreateTestServerVariable );
		if ( string.IsNullOrWhiteSpace( server ) )
			Assert.Inconclusive( $"Set {CreateTestServerVariable} to run this test against a server." );

		var connectionString = new MySqlConnectionStringBuilder( DBConnect.Build( DBConnect.ReadVariable, () => server ) )
		{
			Server = server,
			Database = string.Empty
		}.ConnectionString;
		var name = "mbw_create_test_" + Guid.NewGuid().ToString( "N" ) [ ..12 ];
		var statements = SqlScriptSplitter.Split( DatabaseCreator.LoadSchemaScript() );
		var tables = statements.Where( s => s.Contains( "CREATE TABLE", StringComparison.Ordinal ) ).ToList();
		var others = statements.Except( tables ).ToList();

		using var connection = new MySqlConnection( connectionString );
		await connection.OpenAsync();
		try
		{
			await ScalarAsync( connection, $"CREATE DATABASE `{name}` CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci" );
			await connection.ChangeDatabaseAsync( name );
			Assert.IsFalse( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete, "Empty" );

			foreach ( var statement in tables )
				await ScalarAsync( connection, statement );
			Assert.IsFalse( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete, "Only the tables" );

			foreach ( var statement in others.Take( others.Count - 1 ) )
				await ScalarAsync( connection, statement );
			Assert.IsFalse( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete, "Last routine missing" );

			await ScalarAsync( connection, others [ ^1 ] );
			Assert.IsFalse( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete, "Start data missing" );

			await DatabaseCreator.SeedAsync( connection, DatabaseSeed.For( "NL" ), CancellationToken.None );
			Assert.IsTrue( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete, "Complete" );
		}
		finally
		{
			await connection.ChangeDatabaseAsync( "information_schema" );
			await ScalarAsync( connection, $"DROP DATABASE IF EXISTS `{name}`" );
		}
	}

	/// <summary>
	/// PR #96 review: after a creation and its cleanup both failed, a half-made database is left. A new attempt must
	/// neither accept it nor remove it. The failures themselves cannot be caused on a real server, so the test starts
	/// from the state they leave: a database with only the tables.
	/// </summary>
	[TestMethod]
	public async Task Create_AgainOnAHalfMadeDatabase_LeavesItAndKeepsItIncomplete()
	{
		var server = Environment.GetEnvironmentVariable( CreateTestServerVariable );
		if ( string.IsNullOrWhiteSpace( server ) )
			Assert.Inconclusive( $"Set {CreateTestServerVariable} to run this test against a server." );

		var connectionString = new MySqlConnectionStringBuilder( DBConnect.Build( DBConnect.ReadVariable, () => server ) )
		{
			Server = server,
			Database = string.Empty
		}.ConnectionString;
		var name = "mbw_create_test_" + Guid.NewGuid().ToString( "N" ) [ ..12 ];
		var tables = SqlScriptSplitter.Split( DatabaseCreator.LoadSchemaScript() )
			.Where( s => s.Contains( "CREATE TABLE", StringComparison.Ordinal ) ).ToList();

		using var connection = new MySqlConnection( connectionString );
		await connection.OpenAsync();
		try
		{
			await ScalarAsync( connection, $"CREATE DATABASE `{name}` CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci" );
			await connection.ChangeDatabaseAsync( name );
			foreach ( var statement in tables )
				await ScalarAsync( connection, statement );

			Assert.AreEqual( DatabaseCreateResult.AlreadyExists, await DatabaseCreator.CreateAsync( connectionString, name, "NL" ) );

			var check = await DatabaseCreator.CheckServerAsync( connectionString, name );
			Assert.IsTrue( check.DatabaseExists, "The half-made database is not removed." );
			Assert.IsFalse( check.DatabaseComplete, "The half-made database is not accepted." );
			Assert.AreEqual( tables.Count.ToString( System.Globalization.CultureInfo.InvariantCulture ), await ScalarAsync( connection,
				$"SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = '{name}'" ), "Nothing was added or removed." );
			Assert.AreEqual( "0", await ScalarAsync( connection, "SELECT COUNT(*) FROM currency" ), "No start data was added." );
		}
		finally
		{
			await connection.ChangeDatabaseAsync( "information_schema" );
			await ScalarAsync( connection, $"DROP DATABASE IF EXISTS `{name}`" );
		}
	}

	[TestMethod]
	public void SchemaViewsAndRoutines_AreReadFromTheScript()
	{
		CollectionAssert.AreEquivalent( new [] { "view_supplyorder", "view_time" }, DatabaseCreator.SchemaViews.ToArray() );
		CollectionAssert.AreEquivalent(
			new [] { "FUNCTION GetCategoryPath", "FUNCTION GetStockLocationPath", "PROCEDURE GetProductsByProject", "PROCEDURE GetProjectEndDate" },
			DatabaseCreator.SchemaRoutines.Select( r => $"{r.Type} {r.Name}" ).ToArray() );
	}

	/// <summary>PR #96 review: a procedure with the name of a required function does not make the database complete.</summary>
	[TestMethod]
	public async Task CheckServer_ProcedureInsteadOfFunction_IsIncomplete()
	{
		var server = Environment.GetEnvironmentVariable( CreateTestServerVariable );
		if ( string.IsNullOrWhiteSpace( server ) )
			Assert.Inconclusive( $"Set {CreateTestServerVariable} to run this test against a server." );

		var connectionString = new MySqlConnectionStringBuilder( DBConnect.Build( DBConnect.ReadVariable, () => server ) )
		{
			Server = server,
			Database = string.Empty
		}.ConnectionString;
		var name = "mbw_create_test_" + Guid.NewGuid().ToString( "N" ) [ ..12 ];

		using var connection = new MySqlConnection( connectionString );
		await connection.OpenAsync();
		try
		{
			Assert.AreEqual( DatabaseCreateResult.Created, await DatabaseCreator.CreateAsync( connectionString, name, "NL" ) );
			Assert.IsTrue( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete );

			await connection.ChangeDatabaseAsync( name );
			await ScalarAsync( connection, "DROP FUNCTION GetStockLocationPath" );
			await ScalarAsync( connection, "CREATE PROCEDURE GetStockLocationPath( IN stocklocation_Id INT ) SELECT stocklocation_Id" );

			Assert.IsFalse( ( await DatabaseCreator.CheckServerAsync( connectionString, name ) ).DatabaseComplete );
		}
		finally
		{
			await connection.ChangeDatabaseAsync( "information_schema" );
			await ScalarAsync( connection, $"DROP DATABASE IF EXISTS `{name}`" );
		}
	}

	private static bool StartsWithCreate( string statement, string create ) =>
		statement.Split( '\n' ).Any( line => line.StartsWith( create, StringComparison.Ordinal ) );

	private static async Task<string?> ScalarAsync( MySqlConnection connection, string sql )
	{
		using var command = new MySqlCommand( sql, connection );
		return ( await command.ExecuteScalarAsync() )?.ToString();
	}

	[TestMethod]
	public async Task Drop_RefusesAnUnsafeName()
	{
		await Assert.ThrowsExactlyAsync<ArgumentException>( () => DatabaseCreator.DropAsync( "Server=localhost", "x`; DROP DATABASE y" ) );
	}

	/// <summary>KAN-406, PR #101 review: provisioning removes a database it made itself when that turns out incomplete.</summary>
	[TestMethod]
	public async Task Drop_OnARealServer_RemovesTheDatabase()
	{
		var server = Environment.GetEnvironmentVariable( CreateTestServerVariable );
		if ( string.IsNullOrWhiteSpace( server ) )
			Assert.Inconclusive( $"Set {CreateTestServerVariable} to run this test against a server." );

		var connectionString = new MySqlConnectionStringBuilder( DBConnect.Build( DBConnect.ReadVariable, () => server ) )
		{
			Server = server,
			Database = string.Empty
		}.ConnectionString;
		var name = "mbw_drop_test_" + Guid.NewGuid().ToString( "N" ) [ ..12 ];

		using var connection = new MySqlConnection( connectionString );
		await connection.OpenAsync();
		try
		{
			await ScalarAsync( connection, $"CREATE DATABASE `{name}`" );

			await DatabaseCreator.DropAsync( connectionString, name );

			Assert.IsFalse( await DatabaseCreator.ExistsAsync( connectionString, name ) );
		}
		finally
		{
			await ScalarAsync( connection, $"DROP DATABASE IF EXISTS `{name}`" );
		}
	}

	/// <summary>KAN-433: what the start checks, against a real server.</summary>
	[TestMethod]
	public async Task FindMissingParts_OnARealServer_ListsTheMissingParts()
	{
		var server = Environment.GetEnvironmentVariable( CreateTestServerVariable );
		if ( string.IsNullOrWhiteSpace( server ) )
			Assert.Inconclusive( $"Set {CreateTestServerVariable} to run this test against a server." );

		var connectionString = new MySqlConnectionStringBuilder( DBConnect.Build( DBConnect.ReadVariable, () => server ) )
		{
			Server = server,
			Database = string.Empty
		}.ConnectionString;
		var name = "mbw_check_test_" + Guid.NewGuid().ToString( "N" ) [ ..12 ];

		Assert.IsNull( await DatabaseCreator.FindMissingPartsAsync( connectionString, name ), "No database: nothing to check." );
		try
		{
			await DatabaseCreator.CreateAsync( connectionString, name, "NL" );
			Assert.AreEqual( 0, ( await DatabaseCreator.FindMissingPartsAsync( connectionString, name ) )!.Count );

			using var connection = new MySqlConnection( connectionString );
			await connection.OpenAsync();
			await ScalarAsync( connection, $"DROP VIEW `{name}`.`{DatabaseCreator.SchemaViews [ 0 ]}`" );

			CollectionAssert.AreEqual( new [ ] { $"view {DatabaseCreator.SchemaViews [ 0 ]}" },
				( await DatabaseCreator.FindMissingPartsAsync( connectionString, name ) )!.ToList() );
		}
		finally
		{
			await DatabaseCreator.DropAsync( connectionString, name );
		}
	}
}