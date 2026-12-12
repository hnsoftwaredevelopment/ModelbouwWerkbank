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
		Assert.AreEqual( string.Format( Lang.DatabaseNasUnreachable, Nas ), selection.Problem );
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
		Assert.AreEqual( string.Format( Lang.DatabaseNasUnreachable, Nas ), selection.Problem );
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
