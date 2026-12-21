namespace Modelbouwer.Models;

public partial class CountryModel : ObservableObject
{
	[ObservableProperty] private int _countryCurrencyId;

	[ObservableProperty] private int _countryId;

	[ObservableProperty] private string? _countryCode;

	[ObservableProperty] private string? _countryCurrencySymbol;

	[ObservableProperty] private string? _countryName;

	private CurrencyModel? _defaultCurrency;

	public CurrencyModel? DefaultCurrency
	{
		get => _defaultCurrency;
		set
		{
			if ( SetProperty( ref _defaultCurrency, value ) )
			{
				CountryCurrencyId = value?.CurrencyId ?? 0;
				CountryCurrencySymbol = value?.CurrencySymbol;
			}
		}
	}

	/// <summary>
	/// Gives the mapping between CSV column headers and model property names, for 3 languages Dutch, English, German.
	/// </summary>
	public static readonly Dictionary<string, string[]> ColumnMappings = new()
	{
		[nameof(CountryCurrencyId)] =
		[
			"Valuta ID",
			"Currency ID",
			"Währungs ID" ],

		[nameof(CountryId)] = [ "ID" ],

		[nameof(CountryCode)] = [
			"Landcode",
			"Country Code",
			"Ländercode" ],

		[nameof(CountryName)] = [
			"Land",
			"Country",
			"Land (DE)" ],

		[nameof(CountryCurrencySymbol)] = [
			"Valuta",
			"Currency",
			"Währung" ]
	};
}