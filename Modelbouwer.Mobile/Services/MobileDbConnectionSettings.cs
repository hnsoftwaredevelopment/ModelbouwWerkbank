using System.Text.Json;

using Microsoft.Maui.Storage;

using MySqlConnector;

namespace Modelbouwer.Mobile.Services;

public sealed class MobileDbConnectionSettings : IDisposable
{
	private const string Key = "modelbouwer.tablet.v1";
	private const string Identity = "modelbouwer.ssh.v1";
	private readonly TabletSsh tunnel = new();

	public async Task<string> PublicKeyAsync()
	{
		var pem = await SecureStorage.Default.GetAsync( Identity );
		if ( pem is null )
		{
			pem = await Task.Run( TabletSsh.NewKey );
			await SecureStorage.Default.SetAsync( Identity, pem );
			await tunnel.DisconnectAsync();
		}
		return TabletSsh.PublicKey( pem );
	}

	public async Task ConfigureAsync( string user, string password )
	{
		await tunnel.DisconnectAsync();
		await using var connection = await ConnectAsync( user, password );
		await using var command = new MySqlCommand( "SELECT 1 FROM modelbuilder.project LIMIT 1", connection );
		await command.ExecuteScalarAsync();
		await SecureStorage.Default.SetAsync( Key, JsonSerializer.Serialize( new[] { user, password } ) );
	}

	public async Task ForgetAsync()
	{
		await tunnel.DisconnectAsync();
		SecureStorage.Default.Remove( Key );
		SecureStorage.Default.Remove( Identity );
	}

	public async Task<MySqlConnection> OpenAsync()
	{
		var value = await SecureStorage.Default.GetAsync( Key );
		if ( value is null || JsonSerializer.Deserialize<string[]>( value ) is not { Length: 2 } credentials )
			throw new InvalidOperationException( "Stel eerst de tablet in onder Verbinding." );
		return await ConnectAsync( credentials[0], credentials[1] );
	}

	private async Task<MySqlConnection> ConnectAsync( string user, string password )
	{
		TabletConnection.Validate( user, password );
		var pem = await SecureStorage.Default.GetAsync( Identity );
		MySqlConnection? connection = null;
		try
		{
			uint port = pem == null ? 43353u : await tunnel.ListenAsync( user, pem );
			connection = TabletConnection.Create( user, password, port );
			await connection.OpenAsync();
			return connection;
		}
		catch
		{
			if ( connection != null ) await connection.DisposeAsync();
			await tunnel.DisconnectAsync();
			throw new InvalidOperationException( "Controleer de SSH-verbinding, het servercertificaat en de toegang onder Verbinding." );
		}
	}

	public void Dispose() => tunnel.Dispose();
}