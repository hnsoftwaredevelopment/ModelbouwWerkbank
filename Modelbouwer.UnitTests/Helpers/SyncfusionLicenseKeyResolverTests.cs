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
	/// otherwise the app shows the trial notice. Skipped where no key is available (CI).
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
