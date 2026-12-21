using MySql.Data.MySqlClient;

namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public class DatabaseSetupViewModelTests
{
	private sealed class Fake
	{
		public ServerCheckResult Check { get; set; } = new( ServerCheckProblem.None, DatabaseExists: false );
		public int Checks { get; private set; }
		public List<(string ConnectionString, string Database, string Language)> Created { get; } = [];
		public List<StoredDatabaseConnection> Saved { get; } = [];
		public List<string> Languages { get; } = [];
		public Exception? CreateFails { get; set; }
		public ServerCheckResult? AfterCreate { get; set; } = new( ServerCheckProblem.None, DatabaseExists: true );
		public Action? DuringCreate { get; set; }

		public DatabaseSetupViewModel Make( string? unreachableServer = null, bool development = false, string? language = "NL", StoredDatabaseConnection? current = null, bool databaseIncomplete = false )
		{
			var vm = new DatabaseSetupViewModel( unreachableServer, development, language, current, databaseIncomplete )
			{
				// After a creation the server reports the database as made, unless a test says otherwise
				CheckServer = ( _, _, _ ) =>
				{
					Checks++;
					return Task.FromResult( Created.Count > 0 && AfterCreate != null ? AfterCreate : Check );
				},
				CreateDatabase = ( cs, db, lang, _ ) =>
				{
					DuringCreate?.Invoke();
					if ( CreateFails != null )
						throw CreateFails;
					Created.Add( (cs, db, lang) );
					return Task.FromResult( DatabaseCreateResult.Created );
				},
				SaveSettings = Saved.Add,
				ApplyLanguage = ( lang, _ ) => Languages.Add( lang )
			};
			return vm;
		}
	}

	[TestMethod]
	public void New_StartsWithTheUsualLocalServer()
	{
		var vm = new Fake().Make();

		Assert.AreEqual( "localhost", vm.Server );
		Assert.AreEqual( "3306", vm.Port );
		Assert.AreEqual( "root", vm.User );
		Assert.IsNull( vm.StartupProblem );
	}

	[TestMethod]
	public void New_WithSavedSettings_FillsThemIn()
	{
		var vm = new Fake().Make( "nas.local", current: new StoredDatabaseConnection( "nas.local", 3307, "bouwer", "x" ) );

		Assert.AreEqual( "nas.local", vm.Server );
		Assert.AreEqual( "3307", vm.Port );
		Assert.AreEqual( "bouwer", vm.User );
		Assert.AreEqual( "x", vm.Password );
		StringAssert.Contains( vm.StartupProblem, "nas.local" );
	}

	/// <summary>KAN-433: the start reached the server, but its database is incomplete; the window says so.</summary>
	[TestMethod]
	public void New_WithAnIncompleteDatabase_SaysSo()
	{
		var vm = new Fake().Make( "nas.local", current: new StoredDatabaseConnection( "nas.local", 3306, "root", "x" ), databaseIncomplete: true );

		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.SetupStartupIncomplete, DBNames.Database, "nas.local" ), vm.StartupProblem );
	}

	[TestMethod]
	public void ChoosingALanguage_SwitchesTheApp()
	{
		var fake = new Fake();
		var vm = fake.Make();

		vm.SelectedLanguage = vm.Languages.Single( l => l.Code == "DE" );

		CollectionAssert.AreEqual( new [] { "DE" }, fake.Languages );
	}

	[TestMethod]
	public async Task Test_WithoutPassword_DoesNotConnect()
	{
		var fake = new Fake();
		var vm = fake.Make();

		await vm.TestConnectionCommand.ExecuteAsync( null );

		Assert.AreEqual( 0, fake.Checks );
		Assert.IsTrue( vm.StatusIsError );
		Assert.AreEqual( Lang.SetupPasswordRequired, vm.StatusMessage );
	}

	[TestMethod]
	[DataRow( "" )]
	[DataRow( "0" )]
	[DataRow( "70000" )]
	[DataRow( "abc" )]
	public async Task Test_WithAWrongPort_DoesNotConnect( string port )
	{
		var fake = new Fake();
		var vm = fake.Make();
		vm.UseSecret( "x" );
		vm.Port = port;

		await vm.TestConnectionCommand.ExecuteAsync( null );

		Assert.AreEqual( 0, fake.Checks );
		Assert.AreEqual( Lang.SetupPortInvalid, vm.StatusMessage );
	}

	[TestMethod]
	public async Task Test_ShowsWhatTheServerSaid()
	{
		var fake = new Fake { Check = new( ServerCheckProblem.AccessDenied, false ) };
		var vm = fake.Make();
		vm.UseSecret( "x" );

		await vm.TestConnectionCommand.ExecuteAsync( null );
		Assert.AreEqual( Lang.SetupAccessDenied, vm.StatusMessage );
		Assert.IsTrue( vm.StatusIsError );

		fake.Check = new( ServerCheckProblem.None, DatabaseExists: true );
		await vm.TestConnectionCommand.ExecuteAsync( null );
		Assert.AreEqual( Lang.SetupDatabaseExists, vm.StatusMessage );
		Assert.IsFalse( vm.StatusIsError );
	}

	[TestMethod]
	public async Task Start_NoDatabaseYet_CreatesItInTheChosenLanguageAndSaves()
	{
		var fake = new Fake();
		var vm = fake.Make();
		bool? closed = null;
		vm.CloseRequested += ( _, start ) => closed = start;
		vm.SelectedLanguage = vm.Languages.Single( l => l.Code == "EN" );
		vm.Server = " myserver ";
		vm.Port = "3307";
		vm.UseSecret( "secret" );

		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 1, fake.Created.Count );
		Assert.AreEqual( DBNames.Database, fake.Created [ 0 ].Database );
		Assert.AreEqual( "EN", fake.Created [ 0 ].Language );
		Assert.AreEqual( new StoredDatabaseConnection( "myserver", 3307, "root", "secret" ), fake.Saved.Single() );
		Assert.IsTrue( closed );
		Assert.AreEqual( DatabaseTarget.Production, vm.Result?.Target );

		var connection = new MySqlConnectionStringBuilder( vm.Result!.ConnectionString );
		Assert.AreEqual( "myserver", connection.Server );
		Assert.AreEqual( 3307u, connection.Port );
		Assert.AreEqual( DBNames.Database, connection.Database );
	}

	[TestMethod]
	public async Task Start_DatabaseExists_UsesItWithoutCreating()
	{
		var fake = new Fake { Check = new( ServerCheckProblem.None, DatabaseExists: true ) };
		var vm = fake.Make( development: true );
		vm.UseSecret( "secret" );

		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 0, fake.Created.Count );
		Assert.AreEqual( 1, fake.Saved.Count );
		Assert.AreEqual( DatabaseTarget.Test, vm.Result?.Target, "A development version names it a test database." );
	}

	[TestMethod]
	public async Task Start_ServerUnreachable_SavesNothingAndStaysOpen()
	{
		var fake = new Fake { Check = new( ServerCheckProblem.Unreachable, false ) };
		var vm = fake.Make();
		var closed = false;
		vm.CloseRequested += ( _, _ ) => closed = true;
		vm.UseSecret( "secret" );

		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 0, fake.Saved.Count );
		Assert.AreEqual( 0, fake.Created.Count );
		Assert.IsFalse( closed );
		Assert.IsNull( vm.Result );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.SetupServerUnreachable, "localhost" ), vm.StatusMessage );
	}

	[TestMethod]
	public async Task Start_CreateFails_SavesNothingAndShowsWhy()
	{
		var fake = new Fake { CreateFails = new InvalidOperationException( "disk full" ) };
		var vm = fake.Make();
		vm.UseSecret( "secret" );

		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 0, fake.Saved.Count );
		Assert.IsNull( vm.Result );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.SetupCreateFailed, "disk full" ), vm.StatusMessage );
		Assert.IsFalse( vm.IsBusy );
	}

	// PR #96 review

	[TestMethod]
	public async Task Start_IncompleteDatabase_IsRefused()
	{
		var fake = new Fake { Check = new( ServerCheckProblem.None, DatabaseExists: true, DatabaseComplete: false ) };
		var vm = fake.Make();
		vm.UseSecret( "secret" );

		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 0, fake.Created.Count );
		Assert.AreEqual( 0, fake.Saved.Count );
		Assert.IsNull( vm.Result );
		Assert.IsTrue( vm.StatusIsError );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.SetupDatabaseIncomplete, DBNames.Database ), vm.StatusMessage );
	}

	[TestMethod]
	public async Task Start_CreatedDatabaseIsIncomplete_SavesNothing()
	{
		var fake = new Fake { AfterCreate = new( ServerCheckProblem.None, DatabaseExists: true, DatabaseComplete: false ) };
		var vm = fake.Make();
		vm.UseSecret( "secret" );

		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 1, fake.Created.Count );
		Assert.AreEqual( 0, fake.Saved.Count );
		Assert.IsNull( vm.Result );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.SetupDatabaseIncomplete, DBNames.Database ), vm.StatusMessage );
	}

	[TestMethod]
	public async Task Start_FieldsChangedDuringCreation_SavesWhatWasCreated()
	{
		var fake = new Fake();
		var vm = fake.Make();
		vm.Server = "server-a";
		vm.UseSecret( "secret" );
		var editableDuringCreate = true;
		fake.DuringCreate = () =>
		{
			editableDuringCreate = vm.IsEditable;
			vm.Server = "server-b";
		};

		await vm.StartCommand.ExecuteAsync( null );

		Assert.IsFalse( editableDuringCreate, "The fields are locked while the database is made." );
		Assert.AreEqual( "server-a", fake.Saved.Single().Server );
		Assert.AreEqual( "server-a", vm.Result?.Server );
		Assert.AreEqual( "server-a", new MySqlConnectionStringBuilder( vm.Result!.ConnectionString ).Server );
		Assert.IsTrue( vm.IsEditable );
	}

	[TestMethod]
	public async Task Start_AfterATest_DoesNotCheckAgain_ButAChangeDoes()
	{
		var fake = new Fake { Check = new( ServerCheckProblem.None, DatabaseExists: true ) };
		var vm = fake.Make();
		vm.UseSecret( "secret" );

		await vm.TestConnectionCommand.ExecuteAsync( null );
		vm.Server = "other";
		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 2, fake.Checks );
		Assert.AreEqual( "other", fake.Saved.Single().Server );
	}

	/// <summary>PR #105 review: a test that found the database incomplete is not reused; it may have been repaired since.</summary>
	[TestMethod]
	public async Task Start_AfterATestThatFoundItIncomplete_ChecksAgain()
	{
		var fake = new Fake { Check = new( ServerCheckProblem.None, DatabaseExists: true, DatabaseComplete: false ) };
		var vm = fake.Make();
		vm.UseSecret( "secret" );
		await vm.TestConnectionCommand.ExecuteAsync( null );

		fake.Check = new( ServerCheckProblem.None, DatabaseExists: true ); // repaired
		await vm.StartCommand.ExecuteAsync( null );

		Assert.AreEqual( 2, fake.Checks );
		Assert.AreEqual( 1, fake.Saved.Count );
		Assert.IsNotNull( vm.Result );
	}
}
