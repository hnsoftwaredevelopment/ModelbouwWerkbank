namespace Modelbouwer.UnitTests.Helpers;

[TestClass]
public class SyncfusionLicenseKeyResolverTests
{
	[TestMethod]
	public void Resolve_PrefersEnvironmentKey()
	{
		Assert.AreEqual( "from-env", SyncfusionLicenseKeyResolver.Resolve( " from-env ", [ "from-file" ] ) );
	}

	[TestMethod]
	public void Resolve_UsesFirstNonEmptyFileKey()
	{
		Assert.AreEqual( "from-file", SyncfusionLicenseKeyResolver.Resolve( null, [ null, "", "  from-file  ", "other" ] ) );
	}

	[TestMethod]
	public void Resolve_ReturnsNullWhenNothingFound()
	{
		Assert.IsNull( SyncfusionLicenseKeyResolver.Resolve( "", [ null, " " ] ) );
	}

	// KAN-432: the key compiled into an installer build comes last, so a key on the pc can still replace it.

	[TestMethod]
	public void Resolve_UsesEmbeddedKeyWhenNothingElseIsFound()
	{
		Assert.AreEqual( "embedded", SyncfusionLicenseKeyResolver.Resolve( null, [ null, " " ], " embedded " ) );
	}

	[TestMethod]
	public void Resolve_PrefersEnvironmentAndFileKeysOverTheEmbeddedKey()
	{
		Assert.AreEqual( "from-env", SyncfusionLicenseKeyResolver.Resolve( "from-env", [ "from-file" ], "embedded" ) );
		Assert.AreEqual( "from-file", SyncfusionLicenseKeyResolver.Resolve( null, [ "from-file" ], "embedded" ) );
	}

	[TestMethod]
	public void Resolve_EmptyEmbeddedKey_IsNoKey()
	{
		Assert.IsNull( SyncfusionLicenseKeyResolver.Resolve( null, [], "  " ) );
	}

	[TestMethod]
	public void EmbeddedKey_ReadsTheAssemblyMetadata()
	{
		var assembly = AssemblyWithMetadata( ("Other", "x"), (SyncfusionLicenseKeyResolver.EmbeddedKeyMetadataName, "embedded") );

		Assert.AreEqual( "embedded", SyncfusionLicenseKeyResolver.EmbeddedKey( assembly ) );
	}

	[TestMethod]
	public void EmbeddedKey_WithoutMetadata_IsNull()
	{
		Assert.IsNull( SyncfusionLicenseKeyResolver.EmbeddedKey( AssemblyWithMetadata( ("Other", "x") ) ) );
	}

	/// <summary>
	/// Only an installer build embeds the key. A normal build, such as the one these tests run on, must not.
	/// </summary>
	[TestMethod]
	public void NormalBuild_EmbedsNoKey()
	{
		Assert.IsNull( SyncfusionLicenseKeyResolver.EmbeddedKey( typeof( SyncfusionLicenseKeyResolver ).Assembly ) );
	}

	private static System.Reflection.Assembly AssemblyWithMetadata( params (string Key, string Value) [ ] metadata )
	{
		var builder = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(
			new System.Reflection.AssemblyName( "Metadata" + Guid.NewGuid().ToString( "N" ) ),
			System.Reflection.Emit.AssemblyBuilderAccess.Run );
		var constructor = typeof( System.Reflection.AssemblyMetadataAttribute ).GetConstructor( [ typeof( string ), typeof( string ) ] )!;
		foreach ( var (key, value) in metadata )
			builder.SetCustomAttribute( new System.Reflection.Emit.CustomAttributeBuilder( constructor, [ key, value ] ) );
		return builder;
	}

	[TestMethod]
	public void EnumerateCandidateFiles_ChecksExeFolderFirstThenDocsUpwards()
	{
		var start = Path.Combine( Path.GetTempPath(), "a", "b" );

		var candidates = SyncfusionLicenseKeyResolver.EnumerateCandidateFiles( start ).ToList();

		Assert.AreEqual( Path.Combine( start, "SyncfusionLicense.txt" ), candidates [ 0 ] );
		Assert.AreEqual( Path.Combine( start, "docs", "SyncfusionLicense.txt" ), candidates [ 1 ] );
		CollectionAssert.Contains( candidates, Path.Combine( Path.GetTempPath(), "a", "docs", "SyncfusionLicense.txt" ) );
	}

	/// <summary>
	/// KAN-87: a key belongs to one Syncfusion major version. After an upgrade the local key must be replaced,
	/// otherwise the app shows the trial notice. The release workflow runs it with the repository secret
	/// SYNCFUSION_LICENSE_KEY (KAN-432). Skipped where no key is available, such as a pull request from a fork.
	/// </summary>
	[TestMethod]
	public void LocalKey_IsValidForTheSyncfusionVersionInUse()
	{
		var key = SyncfusionLicenseKeyResolver.ResolveFromEnvironmentAndLocalFiles();
		if ( string.IsNullOrWhiteSpace( key ) )
			Assert.Inconclusive( "No Syncfusion license key available." );

		Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense( key );

		Assert.IsTrue( Syncfusion.Licensing.SyncfusionLicenseProvider.ValidateLicense( [ Syncfusion.Licensing.Platform.WPF ], out var message ),
			$"The local Syncfusion license key does not match this Syncfusion version: {message}" );
	}
}
