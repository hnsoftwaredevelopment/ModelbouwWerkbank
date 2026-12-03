using System.Text;
using System.Text.RegularExpressions;

namespace Modelbouwer.Helpers;

/// <summary>
/// Turns what a product page says into a proposal for a new product (KAN-303): which brand and supplier it is, the
/// supplier's article number, a product code, the size, and which price goes where. Plain code, no database or UI.
/// </summary>
public static partial class ProductProposal
{
	/// <summary>Maximum length of a product code (column product.Code).</summary>
	public const int CodeMaxLength = 30;

	/// <summary>
	/// The supplier's article number: never the EAN (Herbert). Cornwall Model Boats puts the EAN in sku and its own
	/// number in productID, so productID comes first; a value that looks like an EAN is skipped.
	/// </summary>
	public static string? ArticleNumber( WebProductInfo info ) =>
		new [ ] { info.ProductId, info.Sku, info.Mpn }
			.Select( value => value?.Trim() )
			.FirstOrDefault( value => !string.IsNullOrWhiteSpace( value ) && !IsEan( value ) && value != info.Gtin );

	/// <summary>The EAN: the gtin field, or a sku/productID of 8, 12, 13 or 14 digits.</summary>
	public static string? Ean( WebProductInfo info ) =>
		new [ ] { info.Gtin, info.Sku, info.ProductId }
			.Select( value => value?.Trim() )
			.FirstOrDefault( value => !string.IsNullOrWhiteSpace( value ) && IsEan( value ) );

	public static bool IsEan( string value ) => EanPattern().IsMatch( value.Trim() );

	/// <summary>
	/// The size from the product name, as a proposal: "20 ml" → "20ml", "2- 8mm" → "2-8mm", "1:90". Empty when none.
	/// </summary>
	public static string? Dimensions( string? name )
	{
		if ( string.IsNullOrWhiteSpace( name ) )
			return null;

		var scale = ScalePattern().Match( name );
		if ( scale.Success )
			return scale.Value.Replace( " ", string.Empty, StringComparison.Ordinal );

		var size = SizePattern().Match( name );
		return size.Success ? WhiteSpace().Replace( size.Value, string.Empty ).ToLowerInvariant() : null;
	}

	/// <summary>
	/// A product code from the words of the name, upper case, at most 30 characters, and not one of
	/// <paramref name="existingCodes"/> (then -2, -3, ...). No brand letters: many products, like black thread, have
	/// no brand (Herbert).
	/// </summary>
	public static string Code( string? name, IEnumerable<string?> existingCodes )
	{
		var code = new StringBuilder();
		foreach ( var word in Words( name ) )
		{
			var extra = ( code.Length > 0 ? 1 : 0 ) + word.Length;
			if ( code.Length + extra > CodeMaxLength )
				break;
			if ( code.Length > 0 )
				code.Append( '-' );
			code.Append( word );
		}

		var result = code.Length > 0 ? code.ToString() : "PRODUCT";
		var taken = existingCodes.Where( c => !string.IsNullOrWhiteSpace( c ) ).Select( c => c!.Trim() ).ToHashSet( StringComparer.OrdinalIgnoreCase );
		if ( !taken.Contains( result ) )
			return result;

		for ( var number = 2; ; number++ )
		{
			var suffix = $"-{number}";
			var candidate = ( result.Length + suffix.Length > CodeMaxLength ? result [ ..( CodeMaxLength - suffix.Length ) ] : result ) + suffix;
			if ( !taken.Contains( candidate ) )
				return candidate;
		}
	}

	/// <summary>
	/// The cost price of the product: the page price when it is in the user's currency; otherwise empty (Herbert: do
	/// not convert, the supplier's unit price keeps the price in the supplier's currency).
	/// </summary>
	public static double? CostPrice( WebProductInfo info, string? userCurrency ) =>
		info.Price != null && ( string.IsNullOrWhiteSpace( info.Currency ) || string.Equals( info.Currency, userCurrency, StringComparison.OrdinalIgnoreCase ) )
			? info.Price
			: null;

	/// <summary>The host of a URL without "www.", in lower case; null for no valid URL.</summary>
	public static string? Host( string? url )
	{
		if ( string.IsNullOrWhiteSpace( url ) || !Uri.TryCreate( url.Trim(), UriKind.Absolute, out var uri ) )
			return null;

		var host = uri.Host.ToLowerInvariant();
		return host.StartsWith( "www.", StringComparison.Ordinal ) ? host [ 4.. ] : host;
	}

	/// <summary>
	/// The supplier whose website is on the same domain as the page (occre.com/en and occre.com/en/products/... match;
	/// shop.thecooltool.com matches thecooltool.com).
	/// </summary>
	public static SupplierModel? MatchSupplier( string pageUrl, IEnumerable<SupplierModel> suppliers )
	{
		var pageHost = Host( pageUrl );
		if ( pageHost == null )
			return null;

		return suppliers.FirstOrDefault( s => Host( s.Url ) is { } host &&
			( host == pageHost || pageHost.EndsWith( "." + host, StringComparison.Ordinal ) || host.EndsWith( "." + pageHost, StringComparison.Ordinal ) ) );
	}

	/// <summary>
	/// The brand in the list with the same name, ignoring accents, case and punctuation ("Artesanía Latina" is
	/// "Artesania Latina"). Without a brand on the page, the brand whose name is the shop's domain (occre.com → Occre).
	/// </summary>
	public static BrandModel? MatchBrand( string? brand, string pageUrl, IEnumerable<BrandModel> brands )
	{
		var list = brands.ToList();
		var key = Normalize( brand );
		if ( key.Length > 0 )
			return list.FirstOrDefault( b => Normalize( b.BrandName ) == key );

		var domain = Host( pageUrl )?.Split( '.' ) [ 0 ];
		var domainKey = Normalize( domain );
		return domainKey.Length > 0 ? list.FirstOrDefault( b => Normalize( b.BrandName ) == domainKey ) : null;
	}

	/// <summary>A proposal for a new supplier: the shop name, or the domain with a capital (verspaget.nl → Verspaget).</summary>
	public static string SupplierName( WebProductInfo info )
	{
		if ( !string.IsNullOrWhiteSpace( info.SiteName ) )
			return info.SiteName.Trim();

		var label = Host( info.Url )?.Split( '.' ) [ 0 ] ?? string.Empty;
		return label.Length > 0 ? char.ToUpperInvariant( label [ 0 ] ) + label [ 1.. ] : string.Empty;
	}

	/// <summary>A proposal for the code of a new supplier: the first part of the domain in capitals (verspaget.nl → VERSPAGET).</summary>
	public static string SupplierCode( string pageUrl ) =>
		Letters( Host( pageUrl )?.Split( '.' ) [ 0 ] ) is { Length: > 0 } code ? ( code.Length > 20 ? code [ ..20 ] : code ) : "LEVERANCIER";

	/// <summary>Lower case letters and digits without accents.</summary>
	internal static string Normalize( string? text )
	{
		if ( string.IsNullOrWhiteSpace( text ) )
			return string.Empty;

		var decomposed = text.Normalize( NormalizationForm.FormD );
		var builder = new StringBuilder();
		foreach ( var c in decomposed )
		{
			if ( CharUnicodeInfo.GetUnicodeCategory( c ) == UnicodeCategory.NonSpacingMark )
				continue;
			if ( char.IsLetterOrDigit( c ) )
				builder.Append( char.ToLowerInvariant( c ) );
		}

		return builder.ToString();
	}

	private static string Letters( string? text ) => Normalize( text ).ToUpperInvariant();

	/// <summary>Words of letters and digits, upper case without accents.</summary>
	private static IEnumerable<string> Words( string? text ) =>
		string.IsNullOrWhiteSpace( text )
			? []
			: WordSplit().Split( text ).Select( Letters ).Where( word => word.Length > 0 );

	[GeneratedRegex( @"^(\d{8}|\d{12}|\d{13}|\d{14})$" )]
	private static partial Regex EanPattern();

	[GeneratedRegex( @"\b1\s*:\s*\d{1,4}\b" )]
	private static partial Regex ScalePattern();

	[GeneratedRegex( @"(\d+(?:[.,]\d+)?\s*-\s*)?\d+(?:[.,]\d+)?\s*(ml|mm|cm|kg|gr|g|l|m)\b", RegexOptions.IgnoreCase )]
	private static partial Regex SizePattern();

	[GeneratedRegex( @"\s+" )]
	private static partial Regex WhiteSpace();

	[GeneratedRegex( @"[^\p{L}\p{N}]+" )]
	private static partial Regex WordSplit();
}
