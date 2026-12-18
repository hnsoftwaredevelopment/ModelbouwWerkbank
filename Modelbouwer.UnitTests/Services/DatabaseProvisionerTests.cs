using System.Text;

namespace Modelbouwer.UnitTests.Services;

[TestClass]
[DoNotParallelize]
public class DatabaseProvisionerTests
{
	private Func<string, string, CancellationToken, Task<ServerCheckResult>> _check = null!;
	private Func<string, string, string, CancellationToken, Task<DatabaseCreateResult>> _create = null!;
	private Action<StoredDatabaseConnection> _save = null!;

	private List<ServerCheckResult> _checks = null!;
	private List<string> _created = null!;
	private List<StoredDatabaseConnection> _saved = null!;
	private Exception? _createFails;

	[TestInitialize]
	public void UseFakes()
	{
		(_check, _create, _save) = (DatabaseProvisioner.CheckServer, DatabaseProvisioner.CreateDatabase, DatabaseProvisioner.SaveSettings);
		_checks = [];
		_created = [];
		_saved = [];
		_createFails = null;

		DatabaseProvisioner.CheckServer = ( _, _, _ ) =>
		{
			var result = _checks.Count > 1 ? _checks [ 0 ] : _checks [ ^1 ];
			if ( _checks.Count > 1 )
				_checks.RemoveAt( 0 );
			return Task.FromResult( result );
		};
		DatabaseProvisioner.CreateDatabase = ( _, _, language, _ ) =>
		{
			if ( _createFails != null )
				throw _createFails;
			_created.Add( language );
			return Task.FromResult( DatabaseCreateResult.Created );
		};
		DatabaseProvisioner.SaveSettings = _saved.Add;
	}

	[TestCleanup]
	public void RestoreFakes() =>
		(DatabaseProvisioner.CheckServer, DatabaseProvisioner.CreateDatabase, DatabaseProvisioner.SaveSettings) = (_check, _create, _save);

	private static readonly ProvisionRequest Request = new( "localhost", 3306, "root", "secret", "DE" );
	private static ServerCheckResult Missing => new( ServerCheckProblem.None, DatabaseExists: false );
	private static ServerCheckResult Complete => new( ServerCheckProblem.None, DatabaseExists: true );
	private static ServerCheckResult Incomplete => new( ServerCheckProblem.None, DatabaseExists: true, DatabaseComplete: false );

	[TestMethod]
	public async Task Run_NoDatabase_CreatesItInTheLanguageAndSaves()
	{
		_checks.AddRange( [Missing, Complete] );

		Assert.AreEqual( ProvisionResult.Ready, await DatabaseProvisioner.RunAsync( Request ) );
		CollectionAssert.AreEqual( new [] { "DE" }, _created );
		Assert.AreEqual( new StoredDatabaseConnection( "localhost", 3306, "root", "secret" ), _saved.Single() );
	}

	[TestMethod]
	public async Task Run_CompleteDatabase_UsesItAsItIs()
	{
		_checks.Add( Complete );

		Assert.AreEqual( ProvisionResult.Ready, await DatabaseProvisioner.RunAsync( Request ) );
		Assert.AreEqual( 0, _created.Count );
		Assert.AreEqual( 1, _saved.Count );
	}

	[TestMethod]
	public async Task Run_IncompleteDatabase_ChangesNothingButKeepsTheLogon()
	{
		_checks.Add( Incomplete );

		Assert.AreEqual( ProvisionResult.Incomplete, await DatabaseProvisioner.RunAsync( Request ) );
		Assert.AreEqual( 0, _created.Count );
		Assert.AreEqual( 1, _saved.Count, "The setup window repairs it at the first start with these settings." );
	}

	[TestMethod]
	public async Task Run_CreatedDatabaseIsIncomplete_KeepsTheLogon()
	{
		_checks.AddRange( [Missing, Incomplete] );

		Assert.AreEqual( ProvisionResult.Incomplete, await DatabaseProvisioner.RunAsync( Request ) );
		Assert.AreEqual( 1, _saved.Count );
	}

	[TestMethod]
	[DataRow( ServerCheckProblem.AccessDenied, ProvisionResult.AccessDenied )]
	[DataRow( ServerCheckProblem.Unreachable, ProvisionResult.Unreachable )]
	[DataRow( ServerCheckProblem.Other, ProvisionResult.ConnectionFailed )]
	public async Task Run_ConnectionProblem_SavesNothing( ServerCheckProblem problem, ProvisionResult expected )
	{
		_checks.Add( new ServerCheckResult( problem, false ) );

		Assert.AreEqual( expected, await DatabaseProvisioner.RunAsync( Request ) );
		Assert.AreEqual( 0, _created.Count );
		Assert.AreEqual( 0, _saved.Count );
	}

	[TestMethod]
	public async Task Run_CreateFails_KeepsTheLogon()
	{
		_checks.Add( Missing );
		_createFails = new InvalidOperationException( "broken" );

		Assert.AreEqual( ProvisionResult.CreateFailed, await DatabaseProvisioner.RunAsync( Request ) );
		Assert.AreEqual( new StoredDatabaseConnection( "localhost", 3306, "root", "secret" ), _saved.Single(),
			"A password the installer chose must not get lost when the database cannot be made." );
	}

	[TestMethod]
	public async Task Run_LogonCannotBeSaved_MakesNoDatabase()
	{
		_checks.Add( Missing );
		DatabaseProvisioner.SaveSettings = _ => throw new UnauthorizedAccessException();

		Assert.AreEqual( ProvisionResult.SaveFailed, await DatabaseProvisioner.RunAsync( Request ) );
		Assert.AreEqual( 0, _created.Count );
	}

	[TestMethod]
	public async Task RunFromFile_NoFile_IsAnInvalidRequest()
	{
		Assert.AreEqual( ProvisionResult.InvalidRequest, await DatabaseProvisioner.RunFromFileAsync( null ) );
		Assert.AreEqual( ProvisionResult.InvalidRequest, await DatabaseProvisioner.RunFromFileAsync( Path.Combine( Path.GetTempPath(), Guid.NewGuid() + ".txt" ) ) );
	}

	[TestMethod]
	public void ReadAndDelete_ReadsTheRequestAndDeletesTheFile()
	{
		var path = WriteRequest( "server=nas.local", "port=3307", "user=bouwer", "password=a=b;c\"d", "language=en" );

		var request = DatabaseProvisioner.ReadAndDelete( path );

		Assert.AreEqual( new ProvisionRequest( "nas.local", 3307, "bouwer", "a=b;c\"d", "EN" ), request );
		Assert.IsFalse( File.Exists( path ), "The file with the password is gone." );
	}

	[TestMethod]
	public void ReadAndDelete_OnlyServerAndPassword_UsesTheDefaults()
	{
		var request = DatabaseProvisioner.ReadAndDelete( WriteRequest( "server=localhost", "password=x" ) );

		Assert.AreEqual( new ProvisionRequest( "localhost", 3306, "root", "x", "NL" ), request );
	}

	[TestMethod]
	public void ReadAndDelete_WithoutPassword_IsRefusedAndStillDeleted()
	{
		var path = WriteRequest( "server=localhost", "port=99999" );

		Assert.IsNull( DatabaseProvisioner.ReadAndDelete( path ) );
		Assert.IsFalse( File.Exists( path ) );
	}

	private static string WriteRequest( params string [] lines )
	{
		var path = Path.Combine( Path.GetTempPath(), "mbw-provision-" + Guid.NewGuid().ToString( "N" ) + ".txt" );
		File.WriteAllLines( path, lines, new UTF8Encoding( false ) );
		return path;
	}
}
