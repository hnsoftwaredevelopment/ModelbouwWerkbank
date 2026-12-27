using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

using Modelbouwer.Mobile.Services;

using MySqlConnector;

namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public sealed class MobileConnectionTests
{
	private sealed class SharedTunnel( uint port ) : ITabletTunnel
	{
		public TcpClient ActiveChannel { get; } = new();

		public Task<uint> ListenAsync( string account, string pem ) => Task.FromResult( port );

		public Task DisconnectAsync()
		{
			ActiveChannel.Dispose();
			return Task.CompletedTask;
		}

		public void Dispose() => ActiveChannel.Dispose();
	}

	[TestMethod]
	public async Task RejectedSecondConnectionLeavesFirstQueryRunning()
	{
		using var listener = new TcpListener( IPAddress.Loopback, 0 );
		listener.Start();
		using var tunnel = new SharedTunnel( (uint)( (IPEndPoint)listener.LocalEndpoint ).Port );
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 10 ) );
		var existing = tunnel.ActiveChannel;
		await existing.ConnectAsync( (IPEndPoint)listener.LocalEndpoint, timeout.Token );
		using var firstSocket = await listener.AcceptTcpClientAsync( timeout.Token );

		var opening = TabletConnection.OpenAsync( tunnel, "mbtab_a", Guid.NewGuid().ToString(), "test" );
		using ( var rejected = await listener.AcceptTcpClientAsync( timeout.Token ) )
			rejected.Close();
		await Assert.ThrowsAsync<InvalidOperationException>( () => opening );

		Assert.IsTrue( existing.Connected );
		await existing.GetStream().WriteAsync( new byte[] { 1 }, timeout.Token );
		var buffer = new byte[1];
		await firstSocket.GetStream().ReadExactlyAsync( buffer, timeout.Token );
		Assert.AreEqual( 1, (int)buffer[0] );
		await tunnel.DisconnectAsync();
		Assert.IsFalse( existing.Connected );
	}

	[TestMethod]
	public void SshRequiresTheExpectedHostAndKeepsThePrivateKeyLocal()
	{
		Assert.IsFalse( TabletSsh.Trusted( "ssh-ed25519", "untrusted" ) );
		Assert.IsFalse( TabletSsh.Trusted( "ssh-rsa", "Kyb1sg62nD6UFucRmPcPbV2WT0CWsYf9i9QR3DPXYLU" ) );
		Assert.IsTrue( TabletSsh.Trusted( "ssh-ed25519", "Kyb1sg62nD6UFucRmPcPbV2WT0CWsYf9i9QR3DPXYLU" ) );
		var pem = TabletSsh.NewKey();
		var pub = TabletSsh.PublicKey( pem );
		Assert.StartsWith( "ssh-rsa ", pub );
		Assert.AreEqual( pub, TabletSsh.PublicKey( pem ) );
		Assert.IsFalse( pub.Contains( "PRIVATE", StringComparison.Ordinal ) );
		using var connection = TabletConnection.Create( "mbtab_a", Guid.NewGuid().ToString(), 51800 );
		Assert.AreEqual( 51800u, new MySqlConnectionStringBuilder( connection.ConnectionString ).Port );
	}
	[TestMethod]
	public void RequiresDedicatedAccountAndLocalEncryptedTunnel()
	{
		var password = Guid.NewGuid().ToString();
		Assert.Throws<ArgumentException>( () => TabletConnection.Create( "root", password ) );
		Assert.Throws<ArgumentException>( () => TabletConnection.Create( "mbtab_a;server=other", password ) );
		Assert.Throws<ArgumentException>( () => TabletConnection.Create( "mbtab_a", "" ) );
		using var connection = TabletConnection.Create( "mbtab_a", password );
		var options = new MySqlConnectionStringBuilder( connection.ConnectionString );
		Assert.AreEqual( "127.0.0.1", options.Server );
		Assert.AreEqual( 43353u, options.Port );
		Assert.AreEqual( "modelbuilder", options.Database );
		Assert.IsFalse( options.Pooling );
		Assert.AreEqual( MySqlSslMode.Required, options.SslMode );
		Assert.IsNotNull( connection.RemoteCertificateValidationCallback );
		Assert.AreEqual( 32, Convert.FromHexString( TabletConnection.ServerPin ).Length );
	}

	[TestMethod]
	public void OnlyAcceptsPinnedLeafWithinValidityPeriod()
	{
		using var key = RSA.Create( 2048 );
		var request = new CertificateRequest( "CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1 );
		var now = DateTime.UtcNow;
		using var cert = request.CreateSelfSigned( now.AddHours( -1 ), now.AddHours( 1 ) );
		var pin = cert.GetCertHashString( HashAlgorithmName.SHA256 );
		Assert.IsTrue( TabletConnection.Matches( cert, pin, now ) );
		Assert.IsFalse( TabletConnection.Matches( null, pin, now ) );
		Assert.IsFalse( TabletConnection.Matches( cert, TabletConnection.ServerPin, now ) );
		Assert.IsFalse( TabletConnection.Matches( cert, pin, now.AddDays( -1 ) ) );
		Assert.IsFalse( TabletConnection.Matches( cert, pin, now.AddDays( 1 ) ) );
	}
}
