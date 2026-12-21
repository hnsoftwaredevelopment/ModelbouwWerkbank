using System.Reflection;

namespace Modelbouwer.Helpers;

/// <summary>
/// Finds the Syncfusion license key for this application without storing it in the repository.
/// Order: environment variable MODELBOUWER_SYNCFUSION_LICENSE_KEY, then SyncfusionLicense.txt next to
/// the executable, then docs\SyncfusionLicense.txt in the application folder or one of its parents,
/// then the key an installer build compiled into the executable (KAN-432).
/// </summary>
/// <remarks>
/// The variable name is specific to this application because it uses an older Syncfusion version
/// than other projects; a general SYNCFUSION_LICENSE_KEY would hold a key for a newer version.
/// </remarks>
public static class SyncfusionLicenseKeyResolver
{
	public const string EnvironmentVariable = "MODELBOUWER_SYNCFUSION_LICENSE_KEY";
	public const string LicenseFileName = "SyncfusionLicense.txt";

	/// <summary>Name of the assembly metadata that Modelbouwer.csproj fills from EmbedSyncfusionLicenseKey.</summary>
	public const string EmbeddedKeyMetadataName = "SyncfusionLicenseKey";

	public static string? Resolve( string? environmentKey, IEnumerable<string?> fileKeys, string? embeddedKey = null )
	{
		if ( !string.IsNullOrWhiteSpace( environmentKey ) )
			return environmentKey.Trim();

		var fileKey = fileKeys.FirstOrDefault( key => !string.IsNullOrWhiteSpace( key ) );
		if ( fileKey is not null )
			return fileKey.Trim();

		return string.IsNullOrWhiteSpace( embeddedKey ) ? null : embeddedKey.Trim();
	}

	public static string? ResolveFromEnvironmentAndLocalFiles()
	{
		var environmentKey = Environment.GetEnvironmentVariable( EnvironmentVariable )
			?? Environment.GetEnvironmentVariable( EnvironmentVariable, EnvironmentVariableTarget.User );

		var fileKeys = EnumerateCandidateFiles( AppContext.BaseDirectory )
			.Select( ReadLicenseFile );

		return Resolve( environmentKey, fileKeys, EmbeddedKey( typeof( SyncfusionLicenseKeyResolver ).Assembly ) );
	}

	/// <summary>The key compiled into the assembly by an installer build, or null.</summary>
	public static string? EmbeddedKey( Assembly assembly ) =>
		assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
			.FirstOrDefault( attribute => attribute.Key == EmbeddedKeyMetadataName )
			?.Value;

	public static IEnumerable<string> EnumerateCandidateFiles( string startDirectory )
	{
		yield return Path.Combine( startDirectory, LicenseFileName );

		var directory = new DirectoryInfo( startDirectory );
		while ( directory is not null )
		{
			yield return Path.Combine( directory.FullName, "docs", LicenseFileName );
			directory = directory.Parent;
		}
	}

	private static string? ReadLicenseFile( string path )
	{
		try
		{
			return File.Exists( path ) ? File.ReadAllText( path ) : null;
		}
		catch ( IOException )
		{
			return null;
		}
		catch ( UnauthorizedAccessException )
		{
			return null;
		}
	}
}
