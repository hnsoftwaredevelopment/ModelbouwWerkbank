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

		var client = new HttpClient( handler ) { Timeout = TimeSpan.FromSeconds( 30 ) };
		client.DefaultRequestHeaders.UserAgent.ParseAdd( "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36" );
		client.DefaultRequestHeaders.AcceptLanguage.ParseAdd( "nl-NL,nl;q=0.9,en;q=0.8" );
		return client;
	}

	public async Task<string> GetPageAsync( string url, CancellationToken cancellationToken )
	{
		using var request = new HttpRequestMessage( HttpMethod.Get, url );
		request.Headers.Accept.ParseAdd( "text/html,application/xhtml+xml" );

		using var response = await SendAsync( request, cancellationToken );
		return await response.Content.ReadAsStringAsync( cancellationToken );
	}

	public async Task<byte[]> GetImageAsync( string url, CancellationToken cancellationToken )
	{
		using var request = new HttpRequestMessage( HttpMethod.Get, url );
		request.Headers.Accept.ParseAdd( "image/avif,image/webp,image/png,image/jpeg,image/*" );

		using var response = await SendAsync( request, cancellationToken );
		if ( response.Content.Headers.ContentLength > MaxImageBytes )
			throw new WebPageException( Lang.ProductFromUrlImageTooLarge );

		var bytes = await response.Content.ReadAsByteArrayAsync( cancellationToken );
		return bytes.Length > MaxImageBytes ? throw new WebPageException( Lang.ProductFromUrlImageTooLarge ) : bytes;
	}

	private static async Task<HttpResponseMessage> SendAsync( HttpRequestMessage request, CancellationToken cancellationToken )
	{
		HttpResponseMessage response;
		try
		{
			response = await Client.SendAsync( request, HttpCompletionOption.ResponseHeadersRead, cancellationToken );
		}
		catch ( HttpRequestException ex )
		{
			throw new WebPageException( string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlNotReachable, ex.Message ) );
		}
		catch ( TaskCanceledException ) when ( !cancellationToken.IsCancellationRequested )
		{
			throw new WebPageException( Lang.ProductFromUrlTimeout );
		}

		if ( response.IsSuccessStatusCode )
			return response;

		var status = response.StatusCode;
		response.Dispose();
		throw new WebPageException(
			status is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden
				? string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlRefused, ( int ) status )
				: string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlHttpError, ( int ) status ),
			status );
	}
}
