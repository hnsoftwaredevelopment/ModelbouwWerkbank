using System.IO;
using System.Net;
using System.Text.Json;
using System.Windows.Interop;

using Microsoft.Web.WebView2.Core;

namespace Modelbouwer.Services;

/// <summary>Loads a page the way a browser does, for shops that refuse a plain request (KAN-304).</summary>
public interface IBrowserPageLoader
{
	/// <summary>The HTML of the page after loading; <see cref="WebPageException"/> when it cannot be loaded.</summary>
	Task<string> GetPageAsync( string url, CancellationToken cancellationToken );
}

/// <summary>
/// Loads a page in WebView2 (the Edge engine of Windows) without showing it (KAN-304). Shopify shops such as Occre
/// answer a plain request with 429, but serve the page to a browser. Must be called on the UI thread.
/// </summary>
public sealed class WebView2PageLoader : IBrowserPageLoader
{
	/// <summary>How long loading one page may take; a browser loads more than the HTML alone.</summary>
	private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds( 45 );

	/// <summary>Cookies and cache of the browser; not next to the program, which may not be writable.</summary>
	internal static string UserDataFolder =>
		Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData ), "ModelbouwWerkbank", "WebView2" );

	/// <summary>True when the WebView2 Runtime is installed (standard on Windows 11).</summary>
	public static bool IsAvailable()
	{
		try
		{
			return !string.IsNullOrEmpty( CoreWebView2Environment.GetAvailableBrowserVersionString() );
		}
		catch ( WebView2RuntimeNotFoundException )
		{
			return false;
		}
	}

	public async Task<string> GetPageAsync( string url, CancellationToken cancellationToken )
	{
		if ( !IsAvailable() )
			throw new WebPageException( Lang.ProductFromUrlBrowserMissing );

		// A window that is never shown: it only gives the browser a window handle, so nothing appears on screen.
		var window = new Window();
		var handle = new WindowInteropHelper( window ).EnsureHandle();
		CoreWebView2Controller? controller = null;
		try
		{
			var environment = await CoreWebView2Environment.CreateAsync( null, UserDataFolder );
			controller = await environment.CreateCoreWebView2ControllerAsync( handle );
			var browser = controller.CoreWebView2;
			browser.Settings.AreDevToolsEnabled = false;
			browser.Settings.AreDefaultContextMenusEnabled = false;
			browser.Settings.IsStatusBarEnabled = false;

			var completed = new TaskCompletionSource<CoreWebView2NavigationCompletedEventArgs>( TaskCreationOptions.RunContinuationsAsynchronously );
			browser.NavigationCompleted += ( _, e ) => completed.TrySetResult( e );

			using var timeout = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken );
			timeout.CancelAfter( LoadTimeout );
			using var registration = timeout.Token.Register( () => completed.TrySetCanceled( timeout.Token ) );

			browser.Navigate( url );

			// Loading and reading the page share the one time limit: a page script can keep the reading waiting too.
			try
			{
				var result = await completed.Task;
				if ( result.HttpStatusCode >= 400 )
				{
					throw new WebPageException(
						string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlHttpError, result.HttpStatusCode ),
						( HttpStatusCode ) result.HttpStatusCode );
				}

				if ( !result.IsSuccess )
					throw new WebPageException( string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlNotReachable, result.WebErrorStatus ) );

				var html = await browser.ExecuteScriptAsync( "document.documentElement.outerHTML" ).WaitAsync( timeout.Token );
				return JsonSerializer.Deserialize<string>( html ) ?? string.Empty;
			}
			catch ( OperationCanceledException ) when ( !cancellationToken.IsCancellationRequested )
			{
				throw new WebPageException( Lang.ProductFromUrlTimeout );
			}
		}
		finally
		{
			controller?.Close();
			window.Close();
		}
	}
}
