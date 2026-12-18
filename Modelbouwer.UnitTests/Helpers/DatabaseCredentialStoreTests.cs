using System.Text;

namespace Modelbouwer.UnitTests.Helpers;

[TestClass]
[DoNotParallelize]
public class DatabaseCredentialStoreTests
{
	private string _originalPath = string.Empty;
	private string _folder = string.Empty;

	[TestInitialize]
	public void UseTemporaryFile()
	{
		_originalPath = DatabaseCredentialStore.FilePath;
		_folder = Path.Combine( Path.GetTempPath(), "mbw-credentials-" + Guid.NewGuid().ToString( "N" ) );
		DatabaseCredentialStore.FilePath = Path.Combine( _folder, "database.dat" );
	}

	[TestCleanup]
	public void RestoreFile()
	{
		DatabaseCredentialStore.FilePath = _originalPath;
		if ( Directory.Exists( _folder ) )
			Directory.Delete( _folder, recursive: true );
	}

	[TestMethod]
	public void Load_NothingSaved_IsNull()
	{
		Assert.IsFalse( DatabaseCredentialStore.Exists );
		Assert.IsNull( DatabaseCredentialStore.Load() );
	}

	[TestMethod]
	public void Save_ThenLoad_GivesTheSameSettings()
	{
		DatabaseCredentialStore.Save( new StoredDatabaseConnection( " localhost ", 3307, " modelbouwer ", "test-only-value" ) );

		Assert.AreEqual( new StoredDatabaseConnection( "localhost", 3307, "modelbouwer", "test-only-value" ), DatabaseCredentialStore.Load() );
	}

	[TestMethod]
	public void Save_TheFileDoesNotHoldThePasswordAsText()
	{
		DatabaseCredentialStore.Save( new StoredDatabaseConnection( "localhost", 3306, "root", "VisibleIfNotEncrypted" ) );

		var bytes = File.ReadAllBytes( DatabaseCredentialStore.FilePath );
		var asText = Encoding.UTF8.GetString( bytes ) + Encoding.Unicode.GetString( bytes );
		Assert.IsFalse( asText.Contains( "VisibleIfNotEncrypted", StringComparison.Ordinal ) );
		Assert.IsFalse( asText.Contains( "localhost", StringComparison.Ordinal ) );
	}

	[TestMethod]
	public void Save_Again_ReplacesTheSettings()
	{
		DatabaseCredentialStore.Save( new StoredDatabaseConnection( "first", 3306, "root", "a" ) );
		DatabaseCredentialStore.Save( new StoredDatabaseConnection( "second", 3306, "root", "b" ) );

		Assert.AreEqual( "second", DatabaseCredentialStore.Load()?.Server );
		Assert.AreEqual( 0, Directory.GetFiles( _folder, "*.tmp" ).Length, "No temporary file stays behind." );
	}

	[TestMethod]
	public void SettingsSnapshot_ReadsTheSavedSettingsOnce()
	{
		var loads = 0;
		var read = DBConnect.SettingsSnapshot( _ => null, () => { loads++; return Saved; } );

		Assert.AreEqual( "saved-server", read( DBConnect.ServerVariable ) );
		Assert.AreEqual( "3310", read( DBConnect.PortVariable ) );
		Assert.AreEqual( "saved-user", read( DBConnect.UserVariable ) );
		Assert.AreEqual( "saved-secret", read( DBConnect.PasswordVariable ) );
		Assert.AreEqual( 1, loads );
	}

	[TestMethod]
	public void Save_WithoutServerOrPassword_IsRefused()
	{
		Assert.ThrowsExactly<ArgumentException>( () => DatabaseCredentialStore.Save( new StoredDatabaseConnection( " ", 3306, "root", "a" ) ) );
		Assert.ThrowsExactly<ArgumentException>( () => DatabaseCredentialStore.Save( new StoredDatabaseConnection( "localhost", 3306, "root", "" ) ) );
		Assert.IsFalse( DatabaseCredentialStore.Exists );
	}

	[TestMethod]
	public void Load_DamagedFile_IsNull()
	{
		Directory.CreateDirectory( _folder );
		File.WriteAllBytes( DatabaseCredentialStore.FilePath, [1, 2, 3, 4] );

		Assert.IsNull( DatabaseCredentialStore.Load() );
	}

	[TestMethod]
	public void Delete_RemovesTheSettings()
	{
		DatabaseCredentialStore.Save( new StoredDatabaseConnection( "localhost", 3306, "root", "a" ) );
		DatabaseCredentialStore.Delete();
		DatabaseCredentialStore.Delete();

		Assert.IsNull( DatabaseCredentialStore.Load() );
	}

	[TestMethod]
	public void Value_MapsTheVariableNames()
	{
		var stored = new StoredDatabaseConnection( "server", 3307, "user", "secret" );

		Assert.AreEqual( "secret", DatabaseCredentialStore.Value( DBConnect.PasswordVariable, stored ) );
		Assert.AreEqual( "server", DatabaseCredentialStore.Value( DBConnect.ServerVariable, stored ) );
		Assert.AreEqual( "3307", DatabaseCredentialStore.Value( DBConnect.PortVariable, stored ) );
		Assert.AreEqual( "user", DatabaseCredentialStore.Value( DBConnect.UserVariable, stored ) );
		Assert.IsNull( DatabaseCredentialStore.Value( DatabaseSelector.ProdPasswordVariable, stored ) );
		Assert.IsNull( DatabaseCredentialStore.Value( DBConnect.PasswordVariable, null ) );
		Assert.IsNull( DatabaseCredentialStore.Value( DBConnect.UserVariable, stored with { User = "" } ) );
	}

	// DBConnect.ReadSetting: variables first, the saved settings otherwise, never a mix of the two

	private static readonly StoredDatabaseConnection Saved = new( "saved-server", 3310, "saved-user", "saved-secret" );

	private static Func<string, string?> Variables( Dictionary<string, string> values ) =>
		name => values.TryGetValue( name, out var value ) ? value : null;

	[TestMethod]
	public void ReadSetting_PasswordVariableSet_UsesOnlyTheVariables()
	{
		var variables = Variables( new() { [ DBConnect.PasswordVariable ] = "env-secret" } );

		Assert.AreEqual( "env-secret", DBConnect.ReadSetting( DBConnect.PasswordVariable, variables, () => Saved ) );
		Assert.IsNull( DBConnect.ReadSetting( DBConnect.ServerVariable, variables, () => Saved ) );
	}

	[TestMethod]
	public void ReadSetting_NoPasswordVariable_UsesTheSavedSettings()
	{
		var variables = Variables( new() { [ DBConnect.ServerVariable ] = "env-server" } );

		Assert.AreEqual( "saved-secret", DBConnect.ReadSetting( DBConnect.PasswordVariable, variables, () => Saved ) );
		Assert.AreEqual( "saved-server", DBConnect.ReadSetting( DBConnect.ServerVariable, variables, () => Saved ) );
		Assert.AreEqual( "3310", DBConnect.ReadSetting( DBConnect.PortVariable, variables, () => Saved ) );
		Assert.AreEqual( "saved-user", DBConnect.ReadSetting( DBConnect.UserVariable, variables, () => Saved ) );
	}

	[TestMethod]
	public void ReadSetting_NothingSaved_ReadsTheVariables()
	{
		var variables = Variables( new() { [ DBConnect.ServerVariable ] = "env-server" } );

		Assert.AreEqual( "env-server", DBConnect.ReadSetting( DBConnect.ServerVariable, variables, () => null ) );
		Assert.IsNull( DBConnect.ReadSetting( DBConnect.PasswordVariable, variables, () => null ) );
	}

	[TestMethod]
	public void ReadSetting_OtherVariables_AreNeverReadFromTheSavedSettings()
	{
		var variables = Variables( new() { [ DatabaseSelector.ProdPasswordVariable ] = "prod" } );
		var loaded = false;

		Assert.AreEqual( "prod", DBConnect.ReadSetting( DatabaseSelector.ProdPasswordVariable, variables, () => { loaded = true; return Saved; } ) );
		Assert.IsFalse( loaded );
	}

	[TestMethod]
	public void Build_WithSavedSettings_ConnectsToTheSavedServer()
	{
		var connection = new MySql.Data.MySqlClient.MySqlConnectionStringBuilder(
			DBConnect.Build( name => DBConnect.ReadSetting( name, _ => null, () => Saved ), () => "configured-server" ) );

		Assert.AreEqual( "saved-server", connection.Server );
		Assert.AreEqual( 3310u, connection.Port );
		Assert.AreEqual( "saved-user", connection.UserID );
		Assert.AreEqual( "saved-secret", connection.Password );
	}
}
