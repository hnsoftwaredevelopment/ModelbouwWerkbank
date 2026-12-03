using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Modelbouwer.Helpers;

/// <summary>
/// Reads product data from the HTML of a web shop's product page (KAN-303). No code per shop: it reads the schema.org
/// Product data (JSON-LD) that shops publish for search engines, and fills gaps from OpenGraph and product meta tags.
/// </summary>
public static partial class WebProductParser
{
	public static WebProductInfo Parse( string html, string pageUrl )
	{
		var info = new WebProductInfo { Url = pageUrl };
		var baseUri = Uri.TryCreate( pageUrl, UriKind.Absolute, out var uri ) ? uri : null;

		// One product, one source: a page can also publish related products, whose sku or price must not fill the
		// gaps of the main product. The first Product with a name or offers is the product of the page.
		var productRead = false;
		foreach ( var element in JsonLdObjects( html ) )
		{
			if ( IsType( element, "Product" ) )
			{
				if ( !productRead && ( element.TryGetProperty( "name", out _ ) || element.TryGetProperty( "offers", out _ ) ) )
				{
					ReadProduct( element, info, baseUri );
					productRead = true;
				}
			}
			else if ( IsType( element, "Organization" ) || IsType( element, "WebSite" ) )
				info.SiteName ??= Text( element, "name" );
		}

		ReadMetaTags( html, info, baseUri );
		return info;
	}

	// ---- JSON-LD ----

	/// <summary>All JSON objects in the JSON-LD scripts, including those in arrays and @graph.</summary>
	internal static IEnumerable<JsonElement> JsonLdObjects( string html )
	{
		foreach ( Match match in JsonLdScript().Matches( html ) )
		{
			JsonDocument? document = null;
			try
			{
				document = JsonDocument.Parse( match.Groups [ 1 ].Value, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip } );
			}
			catch ( JsonException )
			{
				// A shop with broken JSON-LD: the meta tags may still help.
			}

			if ( document == null )
				continue;

			using ( document )
			{
				foreach ( var element in Flatten( document.RootElement ) )
					yield return element.Clone();
			}
		}
	}

	private static IEnumerable<JsonElement> Flatten( JsonElement element )
	{
		if ( element.ValueKind == JsonValueKind.Array )
		{
			foreach ( var item in element.EnumerateArray() )
				foreach ( var nested in Flatten( item ) )
					yield return nested;
		}
		else if ( element.ValueKind == JsonValueKind.Object )
		{
			yield return element;
			if ( element.TryGetProperty( "@graph", out var graph ) )
				foreach ( var nested in Flatten( graph ) )
					yield return nested;
		}
	}

	private static bool IsType( JsonElement element, string type )
	{
		if ( !element.TryGetProperty( "@type", out var value ) )
			return false;

		return value.ValueKind switch
		{
			JsonValueKind.String => string.Equals( value.GetString(), type, StringComparison.OrdinalIgnoreCase ),
			JsonValueKind.Array => value.EnumerateArray().Any( t => t.ValueKind == JsonValueKind.String && string.Equals( t.GetString(), type, StringComparison.OrdinalIgnoreCase ) ),
			_ => false
		};
	}

	private static void ReadProduct( JsonElement product, WebProductInfo info, Uri? baseUri )
	{
		info.Name ??= Text( product, "name" );
		info.Description ??= Text( product, "description" );
		info.Sku ??= Text( product, "sku" );
		info.ProductId ??= Text( product, "productID" );
		info.Mpn ??= Text( product, "mpn" );
		info.Gtin ??= Text( product, "gtin13" ) ?? Text( product, "gtin" ) ?? Text( product, "gtin14" ) ?? Text( product, "gtin12" ) ?? Text( product, "gtin8" );

		if ( product.TryGetProperty( "brand", out var brand ) )
			info.Brand ??= brand.ValueKind == JsonValueKind.Object ? Text( brand, "name" ) : Clean( ValueText( brand ) );

		if ( product.TryGetProperty( "image", out var image ) )
			AddImages( image, info, baseUri );

		if ( product.TryGetProperty( "offers", out var offers ) )
		{
			foreach ( var offer in Flatten( offers ) )
			{
				info.Price ??= Number( offer, "price" ) ?? Number( offer, "lowPrice" );
				info.Currency ??= Text( offer, "priceCurrency" )?.ToUpperInvariant();
				info.Sku ??= Text( offer, "sku" );
				info.Gtin ??= Text( offer, "gtin13" ) ?? Text( offer, "gtin" );
				if ( offer.TryGetProperty( "image", out var offerImage ) )
					AddImages( offerImage, info, baseUri );
			}
		}
	}

	private static void AddImages( JsonElement image, WebProductInfo info, Uri? baseUri )
	{
		switch ( image.ValueKind )
		{
			case JsonValueKind.String:
				AddImage( info, image.GetString(), baseUri );
				break;
			case JsonValueKind.Array:
				foreach ( var item in image.EnumerateArray() )
					AddImages( item, info, baseUri );
				break;
			case JsonValueKind.Object:
				AddImage( info, Text( image, "url" ) ?? Text( image, "contentUrl" ), baseUri );
				break;
		}
	}

	private static void AddImage( WebProductInfo info, string? url, Uri? baseUri )
	{
		if ( string.IsNullOrWhiteSpace( url ) )
			return;

		url = WebUtility.HtmlDecode( url.Trim() );
		if ( url.StartsWith( "//", StringComparison.Ordinal ) )
			url = ( baseUri?.Scheme ?? "https" ) + ":" + url;

		if ( !Uri.TryCreate( url, UriKind.Absolute, out var absolute ) )
		{
			// Cornwall Model Boats gives "AM-F1100.jpg": relative to the page.
			if ( baseUri == null || !Uri.TryCreate( baseUri, url, out absolute ) )
				return;
		}

		if ( absolute.Scheme is not ("http" or "https") )
			return;

		var text = absolute.ToString();
		if ( info.Images.Contains( text, StringComparer.OrdinalIgnoreCase ) )
			return;

		// The same photo in another size (PrestaShop: 7072-home_default and 7072-thickbox_default; size suffixes;
		// query strings): keep one, the later one, because shops list the large version last.
		var key = ImageKey( absolute );
		// Occre lists the same photo over https (JSON-LD) and http (og:image): keep the https one.
		var same = info.Images.FindIndex( existing => ImageKey( new Uri( existing ) ) == key );
		if ( same >= 0 )
		{
			if ( absolute.Scheme == "https" || !info.Images [ same ].StartsWith( "https:", StringComparison.OrdinalIgnoreCase ) )
				info.Images [ same ] = text;
		}
		else
			info.Images.Add( text );
	}

	/// <summary>Query parameters that only set the size of an image; other parameters (an id) tell photos apart.</summary>
	private static readonly HashSet<string> ImageSizeParameters = new( StringComparer.OrdinalIgnoreCase )
	{
		"w", "h", "width", "height", "size", "s", "resize", "fit", "quality", "q", "dpr", "v"
	};

	/// <summary>The image without size markers, to recognise the same photo in different sizes.</summary>
	internal static string ImageKey( Uri image )
	{
		// Without the scheme: http and https of the same photo are one photo. A port other than the standard one is a
		// different source and stays in the key.
		var host = image.IsDefaultPort ? image.Host : $"{image.Host}:{image.Port}";
		var path = ImageSizeMarker().Replace( ( host + image.AbsolutePath ).ToLowerInvariant(), string.Empty );
		var parameters = image.Query.TrimStart( '?' )
			.Split( '&', StringSplitOptions.RemoveEmptyEntries )
			.Where( parameter => !ImageSizeParameters.Contains( parameter.Split( '=' ) [ 0 ] ) )
			.Select( parameter => parameter.ToLowerInvariant() )
			.Order( StringComparer.Ordinal )
			.ToList();

		return parameters.Count == 0 ? path : $"{path}?{string.Join( '&', parameters )}";
	}

	private static string? Text( JsonElement element, string property ) =>
		element.ValueKind == JsonValueKind.Object && element.TryGetProperty( property, out var value ) ? Clean( ValueText( value ) ) : null;

	private static string? ValueText( JsonElement value ) => value.ValueKind switch
	{
		JsonValueKind.String => value.GetString(),
		JsonValueKind.Number => value.GetRawText(),
		JsonValueKind.Object => value.TryGetProperty( "name", out var name ) ? ValueText( name ) : null,
		JsonValueKind.Array => value.EnumerateArray().Select( ValueText ).FirstOrDefault( v => !string.IsNullOrWhiteSpace( v ) ),
		_ => null
	};

	private static double? Number( JsonElement element, string property ) =>
		element.TryGetProperty( property, out var value ) ? ParsePrice( ValueText( value ) ) : null;

	/// <summary>A price as shops write it: "389.00", 7.50, "2,99" or "1.234,50".</summary>
	internal static double? ParsePrice( string? text )
	{
		if ( string.IsNullOrWhiteSpace( text ) )
			return null;

		var digits = PriceCharacters().Replace( text, string.Empty );
		var lastComma = digits.LastIndexOf( ',' );
		var lastDot = digits.LastIndexOf( '.' );
		if ( lastComma > lastDot )
			digits = digits.Replace( ".", string.Empty, StringComparison.Ordinal ).Replace( ',', '.' );
		else
			digits = digits.Replace( ",", string.Empty, StringComparison.Ordinal );

		return double.TryParse( digits, NumberStyles.Float, CultureInfo.InvariantCulture, out var price ) && price > 0 ? price : null;
	}

	// ---- Meta tags ----

	private static void ReadMetaTags( string html, WebProductInfo info, Uri? baseUri )
	{
		var meta = MetaTags( html );

		info.Name ??= Clean( First( meta, "og:title" ) );
		info.Description ??= Clean( First( meta, "og:description" ) ?? First( meta, "description" ) );
		info.Brand ??= Clean( First( meta, "product:brand" ) ?? First( meta, "og:brand" ) );
		info.SiteName ??= Clean( First( meta, "og:site_name" ) );
		info.Price ??= ParsePrice( First( meta, "product:price:amount" ) ?? First( meta, "og:price:amount" ) );
		info.Currency ??= ( First( meta, "product:price:currency" ) ?? First( meta, "og:price:currency" ) )?.Trim().ToUpperInvariant();
		info.Sku ??= Clean( First( meta, "product:retailer_item_id" ) );

		if ( meta.TryGetValue( "og:image", out var images ) )
			foreach ( var image in images )
				AddImage( info, image, baseUri );
	}

	/// <summary>Meta tags by property or name (lower case), in page order.</summary>
	internal static Dictionary<string, List<string>> MetaTags( string html )
	{
		var tags = new Dictionary<string, List<string>>( StringComparer.OrdinalIgnoreCase );
		foreach ( Match tag in MetaTag().Matches( html ) )
		{
			var attributes = AttributeRegex().Matches( tag.Value ).ToDictionary(
				a => a.Groups [ 1 ].Value.ToLowerInvariant(), a => a.Groups [ 3 ].Value, StringComparer.OrdinalIgnoreCase );

			var key = attributes.GetValueOrDefault( "property" ) ?? attributes.GetValueOrDefault( "name" ) ?? attributes.GetValueOrDefault( "itemprop" );
			if ( key == null || !attributes.TryGetValue( "content", out var content ) )
				continue;

			if ( !tags.TryGetValue( key, out var list ) )
				tags [ key ] = list = [];
			list.Add( WebUtility.HtmlDecode( content ) );
		}

		return tags;
	}

	private static string? First( Dictionary<string, List<string>> meta, string key ) =>
		meta.TryGetValue( key, out var values ) ? values.FirstOrDefault( v => !string.IsNullOrWhiteSpace( v ) ) : null;

	/// <summary>Plain text: HTML codes decoded (also double coded, like "&amp;#58;"), tags removed, white space tidied.</summary>
	internal static string? Clean( string? text )
	{
		if ( string.IsNullOrWhiteSpace( text ) )
			return null;

		var decoded = WebUtility.HtmlDecode( WebUtility.HtmlDecode( text ) );
		decoded = BreakTags().Replace( decoded, "\n" );
		decoded = HtmlTag().Replace( decoded, " " );
		decoded = decoded.Replace( "\r\n", "\n", StringComparison.Ordinal ).Replace( '\r', '\n' );
		decoded = SpacesAndTabs().Replace( decoded, " " );
		decoded = string.Join( "\n", decoded.Split( '\n' ).Select( line => line.Trim() ) );
		decoded = ManyNewLines().Replace( decoded, "\n\n" ).Trim();
		return decoded.Length == 0 ? null : decoded;
	}

	[GeneratedRegex( @"<script[^>]*type\s*=\s*[""']application/ld\+json[""'][^>]*>(.*?)</script>", RegexOptions.IgnoreCase | RegexOptions.Singleline )]
	private static partial Regex JsonLdScript();

	[GeneratedRegex( @"<meta\b[^>]*>", RegexOptions.IgnoreCase )]
	private static partial Regex MetaTag();

	[GeneratedRegex( @"([\w:-]+)\s*=\s*([""'])(.*?)\2", RegexOptions.Singleline )]
	private static partial Regex AttributeRegex();

	[GeneratedRegex( @"<\s*(br|/p|/li|/div|/h\d)\b[^>]*>", RegexOptions.IgnoreCase )]
	private static partial Regex BreakTags();

	[GeneratedRegex( @"<[^>]+>" )]
	private static partial Regex HtmlTag();

	[GeneratedRegex( @"[ \t ]+" )]
	private static partial Regex SpacesAndTabs();

	[GeneratedRegex( @"\n{3,}" )]
	private static partial Regex ManyNewLines();

	[GeneratedRegex( @"[^\d,.]" )]
	private static partial Regex PriceCharacters();

	[GeneratedRegex( @"-(home|thickbox|large|medium|small|cart|small)_default|[_-]\d{2,4}x\d{2,4}" )]
	private static partial Regex ImageSizeMarker();
}
