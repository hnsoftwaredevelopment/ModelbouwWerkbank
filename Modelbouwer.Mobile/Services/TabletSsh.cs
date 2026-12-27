using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

using Renci.SshNet;

namespace Modelbouwer.Mobile.Services;

internal interface ITabletTunnel : IDisposable
{
	Task<uint> ListenAsync( string account, string pem );
	Task DisconnectAsync();
}

// One SSH session per device. The server forces an unprivileged byte relay
// for each command. No shell, generic forwarding or remote command selection.
internal sealed class TabletSsh : ITabletTunnel
{
	private const string HostKey = "Kyb1sg62nD6UFucRmPcPbV2WT0CWsYf9i9QR3DPXYLU";
	private readonly SemaphoreSlim gate = new( 1, 1 );
	private SshClient? client;
	private PrivateKeyFile? file;

	internal static string NewKey()
	{
		using var rsa = RSA.Create( 3072 );
		return rsa.ExportRSAPrivateKeyPem();
	}

	private static PrivateKeyFile ReadKey( string pem )
	{
		using var input = new MemoryStream( Encoding.ASCII.GetBytes( pem ) );
		return new PrivateKeyFile( input );
	}

	internal static string PublicKey( string pem )
	{
		using var key = ReadKey( pem );
		return "ssh-rsa " + Convert.ToBase64String( key.HostKeyAlgorithms.First().Data );
	}

	internal static bool Trusted( string type, string fingerprint ) =>
		type == "ssh-ed25519" && string.Equals( fingerprint, HostKey, StringComparison.Ordinal );

	public async Task<uint> ListenAsync( string account, string pem )
	{
		await gate.WaitAsync().ConfigureAwait( false );
		try
		{
			if ( client?.IsConnected != true || client.ConnectionInfo.Username != account )
			{
				Close();
				file = ReadKey( pem );
				var info = new PrivateKeyConnectionInfo( "hnsoftwaredevelopment.nl", account, file )
				{
					Timeout = TimeSpan.FromSeconds( 15 )
				};
				foreach ( var name in info.HostKeyAlgorithms.Keys.Where( x => x != "ssh-ed25519" ).ToArray() )
					info.HostKeyAlgorithms.Remove( name );
				client = new SshClient( info ) { KeepAliveInterval = TimeSpan.FromSeconds( 25 ) };
				client.HostKeyReceived += ( _, e ) => e.CanTrust = Trusted( e.HostKeyName, e.FingerPrintSHA256 );
				using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 20 ) );
				await client.ConnectAsync( timeout.Token ).ConfigureAwait( false );
			}
			var listener = new TcpListener( IPAddress.Loopback, 0 );
			try { listener.Start( 1 ); }
			catch
			{
				listener.Stop();
				throw;
			}
			var port = (uint)( (IPEndPoint)listener.LocalEndpoint ).Port;
			_ = RelayAsync( listener, client );
			return port;
		}
		catch when ( client?.IsConnected != true )
		{
			Close();
			throw;
		}
		finally { gate.Release(); }
	}

	private static async Task RelayAsync( TcpListener listener, SshClient session )
	{
		try
		{
			using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 10 ) );
			using var socket = await listener.AcceptTcpClientAsync( timeout.Token ).ConfigureAwait( false );
			listener.Stop();
			using var network = socket.GetStream();
			using var command = session.CreateCommand( "modelbuilder" );
			using var stop = new CancellationTokenSource( TimeSpan.FromMinutes( 2 ) );
			var execution = command.ExecuteAsync( stop.Token );
			using var input = command.CreateInputStream();
			var outbound = network.CopyToAsync( input, stop.Token );
			var inbound = command.OutputStream.CopyToAsync( network, stop.Token );
			var first = await Task.WhenAny( execution, outbound, inbound ).ConfigureAwait( false );
			await first.ConfigureAwait( false );
			await stop.CancelAsync().ConfigureAwait( false );
		}
		catch ( Exception )
		{
			// Close the local socket on any failure. The database caller reports
			// the failed operation and never replays a partially sent write.
		}
		finally { listener.Stop(); }
	}

	private void Close()
	{
		client?.Dispose();
		client = null;
		file?.Dispose();
		file = null;
	}

	public async Task DisconnectAsync()
	{
		await gate.WaitAsync().ConfigureAwait( false );
		try { Close(); }
		finally { gate.Release(); }
	}

	public void Dispose()
	{
		Close();
		gate.Dispose();
	}
}