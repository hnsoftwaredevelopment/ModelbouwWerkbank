using System.IO;
using System.Net;
using System.Net.Http;

namespace Modelbouwer.Services;

/// <summary>Fetches web pages and images for "product from URL" (KAN-303).</summary>
public interface IWebPageClient
{
	Task<string> GetPageAsync( string url, CancellationToken cancellationToken );
	Task<byte[]> GetImageAsync( string url, CancellationToken cancellationToken );
}

/// <summary>The website refused or failed the request; <see cref="StatusCode"/> says how (429 = too many requests).</summary>
public sealed class WebPageException( string message, HttpStatusCode? statusCode = null ) : Exception( message )
{
	public HttpStatusCode? StatusCode { get; } = statusCode;
}

/// <summary>One request per page or image, with the headers of a normal browser.</summary>
public sealed class WebPageClient : IWebPageClient
{
	/// <summary>Larger images are refused: a product photo of a web shop is far smaller.</summary>
	public const int MaxImageBytes = 10 * 1024 * 1024;

	private static readonly HttpClient Client = CreateClient();

	private static HttpClient CreateClient()
	{
		var handler = new HttpClientHandler
		{
			AutomaticDecompression = DecompressionMethods.All,
			AllowAutoRedirect = true,
			MaxAutomaticRedirections = 5
		};

		// The time limit is set per request, including reading the body (see RunAsync).
		var client = new HttpClient( handler ) { Timeout = Timeout.InfiniteTimeSpan };
		client.DefaultRequestHeaders.UserAgent.ParseAdd( "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36" );
		client.DefaultRequestHeaders.AcceptLanguage.ParseAdd( "nl-NL,nl;q=0.9,en;q=0.8" );
		return client;
	}

	/// <summary>How long one page or image may take, sending and reading together.</summary>
	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds( 30 );

	public Task<string> GetPageAsync( string url, CancellationToken cancellationToken ) =>
		RunAsync( url, "text/html,application/xhtml+xml",
			( response, token ) => response.Content.ReadAsStringAsync( token ), cancellationToken );

	public Task<byte[]> GetImageAsync( string url, CancellationToken cancellationToken ) =>
		RunAsync( url, "image/avif,image/webp,image/png,image/jpeg,image/*", ReadImageAsync, cancellationToken );

	/// <summary>Reads the image in parts and stops as soon as it is larger than <see cref="MaxImageBytes"/>.</summary>
	private static async Task<byte[]> ReadImageAsync( HttpResponseMessage response, CancellationToken token )
	{
		if ( response.Content.Headers.ContentLength > MaxImageBytes )
			throw new WebPageException( Lang.ProductFromUrlImageTooLarge );

		await using var stream = await response.Content.ReadAsStreamAsync( token );
		using var memory = new MemoryStream();
		var buffer = new byte[81920];
		int read;
		while ( ( read = await stream.ReadAsync( buffer, token ) ) > 0 )
		{
			if ( memory.Length + read > MaxImageBytes )
				throw new WebPageException( Lang.ProductFromUrlImageTooLarge );
			memory.Write( buffer, 0, read );
		}

		return memory.ToArray();
	}

	/// <summary>
	/// Sends the request and reads the body within one time limit and one error handling: a site that stops halfway
	/// gives the same clear message as one that does not answer. Cancelling by the caller stays a cancel.
	/// </summary>
	private static async Task<T> RunAsync<T>( string url, string accept, Func<HttpResponseMessage, CancellationToken, Task<T>> read,
		CancellationToken cancellationToken )
	{
		using var timeout = CancellationTokenSource.CreateLinkedTokenSource( cancellationToken );
		timeout.CancelAfter( RequestTimeout );
		var token = timeout.Token;

		try
		{
			using var request = new HttpRequestMessage( HttpMethod.Get, url );
			request.Headers.Accept.ParseAdd( accept );

			using var response = await Client.SendAsync( request, HttpCompletionOption.ResponseHeadersRead, token );
			if ( !response.IsSuccessStatusCode )
			{
				var status = response.StatusCode;
				throw new WebPageException(
					status is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden
						? string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlRefused, ( int ) status )
						: string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlHttpError, ( int ) status ),
					status );
			}

			return await read( response, token );
		}
		catch ( Exception ex ) when ( ex is HttpRequestException or IOException )
		{
			throw new WebPageException( string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlNotReachable, ex.Message ) );
		}
		catch ( OperationCanceledException ) when ( !cancellationToken.IsCancellationRequested )
		{
			throw new WebPageException( Lang.ProductFromUrlTimeout );
		}
	}
}
