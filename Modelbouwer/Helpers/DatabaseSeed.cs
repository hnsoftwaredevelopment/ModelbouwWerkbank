namespace Modelbouwer.Helpers;

/// <summary>
/// Start data for a new database (KAN-420), in the language chosen in the setup window. The rows with Id 1 are
/// required: they are the column defaults of supplier (currency, country), suppliercontact (contact type) and
/// product (storage location). No brands: the user adds their own.
/// </summary>
public sealed record DatabaseSeed(
	string Language,
	string Culture,
	string StorageRoot,
	IReadOnlyList<SeedCurrency> Currencies,
	IReadOnlyList<SeedCountry> Countries,
	IReadOnlyList<string> ContactTypes,
	IReadOnlyList<string> Units )
{
	public static readonly IReadOnlyList<string> Languages = ["NL", "EN", "DE"];

	/// <summary>The start data for <paramref name="language"/> (NL, EN or DE); Dutch for anything else.</summary>
	public static DatabaseSeed For( string? language ) =>
		language?.Trim().ToUpperInvariant() switch
		{
			"EN" => English,
			"DE" => German,
			_ => Dutch
		};

	private static readonly DatabaseSeed Dutch = new(
		"NL", "nl-NL", "Werkplaats",
		[
			new( "EUR", "€", "Euro", 1.0 ),
			new( "GBP", "£", "Britse pond", 1.1979 ),
			new( "USD", "$", "Amerikaanse dollar", 0.8442 )
		],
		[
			new( "NL", "Nederland", "EUR" ),
			new( "UK", "Verenigd Koninkrijk", "GBP" ),
			new( "US", "Verenigde Staten", "USD" ),
			new( "DE", "Duitsland", "EUR" ),
			new( "ESP", "Spanje", "EUR" ),
			new( "IT", "Italië", "EUR" ),
			new( "FR", "Frankrijk", "EUR" ),
			new( "AT", "Oostenrijk", "EUR" )
		],
		["<geen>", "Administratie", "Algemeen", "Service", "Verkoop"],
		["cm", "dl", "Fles", "gr", "kg", "Klos", "ltr", "mgr", "ml", "mm", "mtr", "Rol", "Set", "Stuk"] );

	private static readonly DatabaseSeed English = new(
		"EN", "en-GB", "Workshop",
		[
			new( "EUR", "€", "Euro", 1.0 ),
			new( "GBP", "£", "British pound", 1.1979 ),
			new( "USD", "$", "US dollar", 0.8442 )
		],
		[
			new( "UK", "United Kingdom", "GBP" ),
			new( "US", "United States", "USD" ),
			new( "NL", "Netherlands", "EUR" ),
			new( "DE", "Germany", "EUR" ),
			new( "ESP", "Spain", "EUR" ),
			new( "IT", "Italy", "EUR" ),
			new( "FR", "France", "EUR" ),
			new( "AT", "Austria", "EUR" )
		],
		["<none>", "Administration", "General", "Service", "Sales"],
		["cm", "dl", "Bottle", "g", "kg", "Spool", "l", "mg", "ml", "mm", "m", "Roll", "Set", "Piece"] );

	private static readonly DatabaseSeed German = new(
		"DE", "nl-NL", "Werkstatt",
		[
			new( "EUR", "€", "Euro", 1.0 ),
			new( "GBP", "£", "Britisches Pfund", 1.1979 ),
			new( "USD", "$", "US-Dollar", 0.8442 )
		],
		[
			new( "DE", "Deutschland", "EUR" ),
			new( "AT", "Österreich", "EUR" ),
			new( "NL", "Niederlande", "EUR" ),
			new( "UK", "Vereinigtes Königreich", "GBP" ),
			new( "US", "Vereinigte Staaten", "USD" ),
			new( "ESP", "Spanien", "EUR" ),
			new( "IT", "Italien", "EUR" ),
			new( "FR", "Frankreich", "EUR" )
		],
		["<keine>", "Verwaltung", "Allgemein", "Service", "Vertrieb"],
		["cm", "dl", "Flasche", "g", "kg", "Spule", "l", "mg", "ml", "mm", "m", "Rolle", "Set", "Stück"] );
}

/// <summary>A currency in the start data; the rate converts to euro, as in the currency screen.</summary>
public sealed record SeedCurrency( string Code, string Symbol, string Name, double ConversionRate );

/// <summary>A country in the start data with the code of its default currency.</summary>
public sealed record SeedCountry( string Code, string Name, string CurrencyCode );
