namespace Modelbouwer.Models;

/// <summary>
/// What a web shop's product page says about a product (KAN-303): the schema.org Product data that shops publish for
/// search engines, completed with OpenGraph and product meta tags. Every field can be missing.
/// </summary>
public sealed class WebProductInfo
{
	public string? Name { get; set; }
	public string? Description { get; set; }
	public string? Brand { get; set; }

	/// <summary>schema.org sku: usually the shop's article number, but some shops put the EAN here.</summary>
	public string? Sku { get; set; }

	/// <summary>schema.org productID: Cornwall Model Boats puts its article number here.</summary>
	public string? ProductId { get; set; }

	/// <summary>schema.org mpn: the manufacturer's part number.</summary>
	public string? Mpn { get; set; }

	/// <summary>EAN / GTIN barcode.</summary>
	public string? Gtin { get; set; }

	public double? Price { get; set; }

	/// <summary>ISO currency code of the price, for example EUR or GBP.</summary>
	public string? Currency { get; set; }

	/// <summary>Absolute image URLs, best first, without duplicates.</summary>
	public List<string> Images { get; } = [];

	/// <summary>The name of the shop (og:site_name or the Organization data).</summary>
	public string? SiteName { get; set; }

	/// <summary>The page the data comes from.</summary>
	public string Url { get; set; } = string.Empty;

	/// <summary>True when the page had product data at all.</summary>
	public bool HasProductData => !string.IsNullOrWhiteSpace( Name ) || Price != null || Sku != null || ProductId != null;
}
