using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;

using MySqlConnector;

namespace Modelbouwer.Mobile.Services;

internal static class TabletConnection
{
	// Bind only to the local SSH forward. Verify the exact server certificate
	// independently of the tunnel. Recheck the pin before certificate rotation.
	internal const string ServerPin = "FDB588E0D9EB7B244F4922AF3314FE2384610E42AD0AD37DC7958A5EDEF0B26F";

	internal static bool Matches( X509Certificate? certificate, string pin, DateTime now ) =>
		certificate is X509Certificate2 leaf && now >= leaf.NotBefore.ToUniversalTime()
		&& now <= leaf.NotAfter.ToUniversalTime()
		&& string.Equals( leaf.GetCertHashString( HashAlgorithmName.SHA256 ), pin, StringComparison.Ordinal );

	internal static void Validate( string user, string password )
	{
		if ( !Regex.IsMatch( user, @"\Ambtab_[a-z0-9_]{1,24}\z" ) || string.IsNullOrWhiteSpace( password ) )
			throw new ArgumentException( "Gebruik de persoonlijke tabletaccount en het bijbehorende wachtwoord." );
	}

	internal static async Task<MySqlConnection> OpenAsync( ITabletTunnel tunnel, string user, string password, string? pem )
	{
		MySqlConnection? connection = null;
		try
		{
			uint port = pem == null ? 43353u : await tunnel.ListenAsync( user, pem );
			connection = Create( user, password, port );
			await connection.OpenAsync();
			return connection;
		}
		catch
		{
			// Other operations may still be using the same SSH session.
			if ( connection != null ) await connection.DisposeAsync();
			throw new InvalidOperationException( "Controleer de SSH-verbinding, het servercertificaat en de toegang onder Verbinding." );
		}
	}

	internal static MySqlConnection Create( string user, string password, uint port = 43353 )
	{
		Validate( user, password );
		var options = new MySqlConnectionStringBuilder
		{
			Server = "127.0.0.1",
			Port = port,
			Database = "modelbuilder",
			UserID = user,
			Password = password,
			SslMode = MySqlSslMode.Required,
			Pooling = false,
			ConnectionTimeout = 8,
			DefaultCommandTimeout = 20
		};
		return new MySqlConnection( options.ConnectionString )
		{
			RemoteCertificateValidationCallback = ( _, certificate, _, _ ) =>
				Matches( certificate, ServerPin, DateTime.UtcNow )
		};
	}
}
