using System.IO;

namespace Modelbouwer.UnitTests.Helpers;

// KAN-379: which database the app uses, installed and in development
[TestClass]
public class DatabaseSelectorTests
{
	private const string Nas = "203.0.113.7";

	private static readonly Dictionary<string, string> Both = new()
	{
		[ DatabaseSelector.ProdPasswordVariable ] = "prod-secret",
		[ DBConnect.PasswordVariable ] = "test-secret"
	};

	private static Task<DatabaseSelection> Select( DatabaseChoice choice, bool development, IDictionary<string, string> variables,
		params DatabaseTarget[] reachable ) =>
		DatabaseSelector.SelectAsync( choice, development, name => variables.TryGetValue( name, out var v ) ? v : null,
			() => Nas, () => Nas, c => Task.FromResult( reachable.Contains( c.Target ) ) );

	// ---- KAN-400: the switch to the NAS is only offered when the NAS can be reached ----

	private static Task<bool> CanReachNas( IDictionary<string, string> variables, bool reachable, List<DatabaseConnection>? tried = null ) =>
		DatabaseSelector.CanReachProductionAsync( name => variables.TryGetValue( name, out var v ) ? v : null, () => Nas, () => Nas,
			c => { tried?.Add( c ); return Task.FromResult( reachable ); } );

	[TestMethod]
	public async Task CanReachNas_ChecksTheNasWithTheProductionSettings()
	{
		var tried = new List<DatabaseConnection>();

		Assert.IsTrue( await CanReachNas( Both, reachable: true, tried ) );

		var connection = tried.Single();
		Assert.AreEqual( DatabaseTarget.Production, connection.Target );
		Assert.AreEqual( Nas, connection.Server );
		StringAssert.Contains( connection.ConnectionString, "prod-secret" );
	}

	[TestMethod]
	public async Task CanReachNas_NotReachable_OrNoProductionSettings_OffersNoSwitch()
	{
		Assert.IsFalse( await CanReachNas( Both, reachable: false ), "Herbert's case: no NAS from where he works." );

		var tried = new List<DatabaseConnection>();
		var onlyTest = new Dictionary<string, string> { [ DBConnect.PasswordVariable ] = "test-secret" };
		Assert.IsFalse( await CanReachNas( onlyTest, reachable: true, tried ) );
		Assert.AreEqual( 0, tried.Count, "Without production settings nothing is tried." );
	}

	[TestMethod]
	public async Task Development_Automatic_UsesTheNasWhenItCanBeReached()
	{
		var selection = await Select( DatabaseChoice.Automatic, true, Both, DatabaseTarget.Production, DatabaseTarget.Test );

		Assert.AreEqual( DatabaseTarget.Production, selection.Connection!.Target );
		Assert.AreEqual( Nas, selection.Connection.Server );
		StringAssert.Contains( selection.Connection.ConnectionString, "prod-secret" );
	}

	[TestMethod]
	public async Task Development_Automatic_FallsBackToTheLocalTestServer()
	{
		var selection = await Select( DatabaseChoice.Automatic, true, Both, DatabaseTarget.Test );

		Assert.AreEqual( DatabaseTarget.Test, selection.Connection!.Target );
		Assert.AreEqual( DatabaseSelector.LocalServer, selection.Connection.Server );
		StringAssert.Contains( selection.Connection.ConnectionString, "test-secret" );
	}

	[TestMethod]
	public async Task Development_Automatic_WithoutProductionSettings_UsesTheTestServer()
	{
		var onlyTest = new Dictionary<string, string> { [ DBConnect.PasswordVariable ] = "test-secret" };

		var selection = await Select( DatabaseChoice.Automatic, true, onlyTest, DatabaseTarget.Production, DatabaseTarget.Test );

		Assert.AreEqual( DatabaseTarget.Test, selection.Connection!.Target );
	}

	[TestMethod]
	public async Task Development_Automatic_NothingReachable_NamesBoth()
	{
		var selection = await Select( DatabaseChoice.Automatic, true, Both );

		Assert.IsNull( selection.Connection );
		StringAssert.Contains( selection.Problem, Nas );
		StringAssert.Contains( selection.Problem, DatabaseSelector.LocalServer );
	}

	[TestMethod]
	public async Task Development_ChosenTest_StaysOnTestEvenWhenTheNasIsThere()
	{
		var selection = await Select( DatabaseChoice.Test, true, Both, DatabaseTarget.Production, DatabaseTarget.Test );

		Assert.AreEqual( DatabaseTarget.Test, selection.Connection!.Target );
	}

	[TestMethod]
	public async Task Development_ChosenProduction_DoesNotFallBack()
	{
		var selection = await Select( DatabaseChoice.Production, true, Both, DatabaseTarget.Test );

		Assert.IsNull( selection.Connection );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.DatabaseNasUnreachable, Nas ), selection.Problem );
	}

	// ---- KAN-402: the chosen database is gone, the other one can be reached ----

	[TestMethod]
	public async Task Development_ChosenProductionGone_OffersTheLocalDatabase()
	{
		var selection = await Select( DatabaseChoice.Production, true, Both, DatabaseTarget.Test );

		Assert.AreEqual( DatabaseTarget.Production, selection.Unreachable?.Target );
		Assert.AreEqual( DatabaseTarget.Test, selection.Alternative?.Target, "Herbert's case: NAS chosen, only the local database there." );
	}

	[TestMethod]
	public async Task Development_ChosenTestGone_OffersTheNas()
	{
		var selection = await Select( DatabaseChoice.Test, true, Both, DatabaseTarget.Production );

		Assert.IsNull( selection.Connection );
		Assert.AreEqual( DatabaseTarget.Production, selection.Alternative?.Target );
	}

	[TestMethod]
	public async Task Development_ChosenGone_AndNoOtherDatabase_OffersNothing()
	{
		Assert.IsNull( ( await Select( DatabaseChoice.Production, true, Both ) ).Alternative );

		var onlyProduction = new Dictionary<string, string> { [ DatabaseSelector.ProdPasswordVariable ] = "prod-secret" };
		Assert.IsNull( ( await Select( DatabaseChoice.Production, true, onlyProduction, DatabaseTarget.Test ) ).Alternative,
			"Without settings for the local database there is nothing to offer." );
	}

	[TestMethod]
	public async Task Installed_NasGone_OffersNoOtherDatabase()
	{
		var selection = await Select( DatabaseChoice.Automatic, false, Both, DatabaseTarget.Test );

		Assert.IsNull( selection.Alternative, "An installed version only works with the NAS." );
	}

	[TestMethod]
	public async Task Fallback_Automatic_SavesAutomatic_AndStartsWithTheOtherDatabase()
	{
		var selection = await Select( DatabaseChoice.Production, true, Both, DatabaseTarget.Test );
		var saved = new List<DatabaseChoice>();

		var connection = DatabaseSelector.ApplyFallback( selection, DatabaseFallbackAnswer.Automatic, saved.Add );

		Assert.AreSame( selection.Alternative, connection );
		CollectionAssert.AreEqual( new[] { DatabaseChoice.Automatic }, saved );
	}

	[TestMethod]
	public async Task Fallback_UseAlternative_KeepsTheOtherDatabaseAsTheChoice()
	{
		var saved = new List<DatabaseChoice>();

		var toTest = DatabaseSelector.ApplyFallback( await Select( DatabaseChoice.Production, true, Both, DatabaseTarget.Test ),
			DatabaseFallbackAnswer.UseAlternative, saved.Add );
		var toNas = DatabaseSelector.ApplyFallback( await Select( DatabaseChoice.Test, true, Both, DatabaseTarget.Production ),
			DatabaseFallbackAnswer.UseAlternative, saved.Add );

		Assert.AreEqual( DatabaseTarget.Test, toTest?.Target );
		Assert.AreEqual( DatabaseTarget.Production, toNas?.Target );
		CollectionAssert.AreEqual( new[] { DatabaseChoice.Test, DatabaseChoice.Production }, saved );
	}

	[TestMethod]
	public async Task Fallback_Close_SavesNothing_AndDoesNotStart()
	{
		var saved = new List<DatabaseChoice>();

		Assert.IsNull( DatabaseSelector.ApplyFallback( await Select( DatabaseChoice.Production, true, Both, DatabaseTarget.Test ),
			DatabaseFallbackAnswer.Close, saved.Add ) );
		Assert.AreEqual( 0, saved.Count );
	}

	[TestMethod]
	public async Task FallbackQuestion_NamesBothDatabases_WithoutTheAddressOfTheNas()
	{
		var question = DatabaseSelector.FallbackQuestion( await Select( DatabaseChoice.Production, true, Both, DatabaseTarget.Test ) );

		StringAssert.Contains( question, "(NAS)" );
		StringAssert.Contains( question, DatabaseSelector.LocalServer );
		Assert.IsFalse( question.Contains( Nas ), "The address of the NAS stays out of sight." );
	}

	[TestMethod]
	public async Task Development_ServerVariables_WinOverTheConfig()
	{
		var variables = new Dictionary<string, string>( Both )
		{
			[ DatabaseSelector.ProdServerVariable ] = "nas.local",
			[ DBConnect.ServerVariable ] = "devbox"
		};

		Assert.AreEqual( "nas.local", ( await Select( DatabaseChoice.Production, true, variables, DatabaseTarget.Production ) ).Connection!.Server );
		Assert.AreEqual( "devbox", ( await Select( DatabaseChoice.Test, true, variables, DatabaseTarget.Test ) ).Connection!.Server );
	}

	[TestMethod]
	public async Task Installed_AlwaysUsesTheNas_AndNeverTheLocalServer()
	{
		var selection = await Select( DatabaseChoice.Test, false, Both, DatabaseTarget.Production, DatabaseTarget.Test );

		Assert.AreEqual( DatabaseTarget.Production, selection.Connection!.Target );
		Assert.AreEqual( Nas, selection.Connection.Server, "Installed: the server of modelbouwer.config." );
	}

	[TestMethod]
	public async Task Installed_NasNotReachable_SaysSoAndDoesNotFallBack()
	{
		var selection = await Select( DatabaseChoice.Automatic, false, Both, DatabaseTarget.Test );

		Assert.IsNull( selection.Connection );
		Assert.AreEqual( string.Format( System.Globalization.CultureInfo.CurrentCulture, Lang.DatabaseNasUnreachable, Nas ), selection.Problem );
	}

	[TestMethod]
	public async Task Installed_WithoutPassword_NamesTheVariable()
	{
		var selection = await Select( DatabaseChoice.Automatic, false, new Dictionary<string, string>() );

		Assert.IsNull( selection.Connection );
		StringAssert.Contains( selection.Problem, DBConnect.PasswordVariable );
	}

	[TestMethod]
	public void ConfigFile_IsDecodedLikeTheApp()
	{
		Assert.AreEqual( "127.0.0.1", IpHelper.Decode( "3924, 2400, 2400, 2412" ) );
		Assert.IsNull( IpHelper.Decode( "not an address" ) );
	}

	/// <summary>PR #101 review: without a config file (new installs ship none) this pc is used and nothing is written.</summary>
	[TestMethod]
	public void ConfigFileMissing_GivesThisPcWithoutWriting()
	{
		var path = Path.Combine( Path.GetTempPath(), "mbw-" + Guid.NewGuid().ToString( "N" ), "modelbouwer.config" );

		Assert.AreEqual( "127.0.0.1", IpHelper.ReadConfiguredIP( path ) );
		Assert.IsFalse( File.Exists( path ) );
	}

	[TestMethod]
	public void ConfigFile_IsRead()
	{
		var path = Path.Combine( Path.GetTempPath(), "mbw-" + Guid.NewGuid().ToString( "N" ) + ".config" );
		File.WriteAllText( path, "3924, 2400, 2400, 2412" );
		try
		{
			Assert.AreEqual( "127.0.0.1", IpHelper.ReadConfiguredIP( path ) );
		}
		finally
		{
			File.Delete( path );
		}
	}

	[TestMethod]
	public void Choice_IsKeptOnThisComputer()
	{
		var previous = DatabaseChoiceStore.FilePath;
		DatabaseChoiceStore.FilePath = Path.Combine( Path.GetTempPath(), $"mb-choice-{Guid.NewGuid():N}", "choice.txt" );
		try
		{
			Assert.AreEqual( DatabaseChoice.Automatic, DatabaseChoiceStore.Load(), "Nothing stored: automatic." );
			DatabaseChoiceStore.Save( DatabaseChoice.Test );
			Assert.AreEqual( DatabaseChoice.Test, DatabaseChoiceStore.Load() );
		}
		finally
		{
			Directory.Delete( Path.GetDirectoryName( DatabaseChoiceStore.FilePath )!, true );
			DatabaseChoiceStore.FilePath = previous;
		}
	}

	[TestMethod]
	public void Title_AndSettings_NameTheDatabase()
	{
		var test = new DatabaseConnection( DatabaseTarget.Test, "localhost", "" );
		Assert.AreEqual( $"Modelbouwer Werkbank - {Lang.DatabaseTitleTest} (localhost)", MainWindow.DatabaseTitle( "Modelbouwer Werkbank", test ) );
		var nas = new DatabaseConnection( DatabaseTarget.Production, Nas, "" );
		Assert.IsFalse( MainWindow.DatabaseTitle( "Modelbouwer Werkbank", nas ).Contains( Nas, StringComparison.Ordinal ), "The address of the NAS stays out of sight." );

		DatabaseChoice? restarted = null;
		var vm = new DatabaseChoiceViewModel( true, test, DatabaseChoice.Automatic, c => restarted = c );
		StringAssert.Contains( vm.CurrentText, "localhost" );
		Assert.IsFalse( vm.IsChanged );

		vm.SelectedChoice = DatabaseChoice.Production;
		vm.RestartCommand.Execute( null );

		Assert.IsTrue( vm.IsChanged );
		Assert.AreEqual( DatabaseChoice.Production, restarted );
		Assert.IsFalse( new DatabaseChoiceViewModel( false, test, DatabaseChoice.Automatic, _ => { } ).IsVisible, "Installed: no database card." );
	}
}
