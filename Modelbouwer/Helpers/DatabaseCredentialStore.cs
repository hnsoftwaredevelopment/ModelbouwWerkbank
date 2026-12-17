using System.Security.Cryptography;
using System.Text.Json;

namespace Modelbouwer.Helpers;

/// <summary>The database settings the setup window saves for this computer (KAN-421).</summary>
public sealed record StoredDatabaseConnection( string Server, uint Port, string User, string Password );

/// <summary>
/// Keeps the database settings for every user of this computer in ProgramData\Modelbouwer, encrypted with Windows
/// (DPAPI, machine scope). Only programs on this computer can read the file; copied to another computer it is
/// useless. The MODELBOUWER_DB_* environment variables keep priority, so a developer setup stays as it is.
/// </summary>
public static class DatabaseCredentialStore
{
	// Not a secret (the code is public): it only keeps other programs that use DPAPI from reading this file by accident.
	private static readonly byte [] Entropy = Encoding.UTF8.GetBytes( "ModelbouwWerkbank.DatabaseConnection.v1" );

	internal static string FilePath { get; set; } =
		Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.CommonApplicationData ), "Modelbouwer", "database.dat" );

	/// <summary>True when settings were saved on this computer.</summary>
	public static bool Exists => File.Exists( FilePath );

	/// <summary>The saved settings; null when there are none or the file cannot be read on this computer.</summary>
	public static StoredDatabaseConnection? Load()
	{
		try
		{
			if ( !File.Exists( FilePath ) )
				return null;

			var json = ProtectedData.Unprotect( File.ReadAllBytes( FilePath ), Entropy, DataProtectionScope.LocalMachine );
			var stored = JsonSerializer.Deserialize<StoredDatabaseConnection>( json );
			return stored is { Server.Length: > 0, Password.Length: > 0 } ? stored : null;
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException )
		{
			// The message names the problem, never the content of the file.
			Trace.TraceWarning( $"Saved database settings could not be read: {ex.GetType().Name}" );
			return null;
		}
	}

	/// <summary>Saves the settings for every user of this computer. The old file is replaced only after the new one is complete.</summary>
	public static void Save( StoredDatabaseConnection connection )
	{
		ArgumentNullException.ThrowIfNull( connection );
		if ( string.IsNullOrWhiteSpace( connection.Server ) || string.IsNullOrEmpty( connection.Password ) )
			throw new ArgumentException( "Server and password are required.", nameof( connection ) );

		var folder = Path.GetDirectoryName( FilePath )!;
		Directory.CreateDirectory( folder );

		var data = ProtectedData.Protect( JsonSerializer.SerializeToUtf8Bytes( connection with { Server = connection.Server.Trim(), User = connection.User.Trim() } ),
			Entropy, DataProtectionScope.LocalMachine );

		// A name of its own per save, so two setup windows at the same time never move each other's file (PR #96 review)
		var temporary = $"{FilePath}.{Guid.NewGuid():N}.tmp";
		try
		{
			File.WriteAllBytes( temporary, data );
			File.Move( temporary, FilePath, overwrite: true );
		}
		finally
		{
			if ( File.Exists( temporary ) )
				File.Delete( temporary );
		}
	}

	/// <summary>Removes the saved settings.</summary>
	public static void Delete()
	{
		if ( File.Exists( FilePath ) )
			File.Delete( FilePath );
	}

	/// <summary>
	/// The saved value for one of the MODELBOUWER_DB_* variable names of <see cref="DBConnect"/>; null for any other
	/// name or when nothing is saved.
	/// </summary>
	public static string? Value( string variableName, StoredDatabaseConnection? stored ) =>
		stored == null
			? null
			: variableName switch
			{
				DBConnect.PasswordVariable => stored.Password,
				DBConnect.ServerVariable => stored.Server,
				DBConnect.PortVariable => stored.Port.ToString( CultureInfo.InvariantCulture ),
				DBConnect.UserVariable => string.IsNullOrWhiteSpace( stored.User ) ? null : stored.User,
				_ => null
			};
}
