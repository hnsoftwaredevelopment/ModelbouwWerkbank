namespace Modelbouwer.Models;

public partial class SupplierModel : ObservableObject
{
	#region General supplier information
	[ObservableProperty] private int _countryId;
	[ObservableProperty] private int _currencyId;
	[ObservableProperty] private int _id;
	[ObservableProperty] private double _currencyRate;
	[ObservableProperty] private double _minOrderCosts;
	[ObservableProperty] private double _minShippingCosts;
	[ObservableProperty] private double _orderCosts;
	[ObservableProperty] private double _shippingCosts;
	[ObservableProperty] private string? _address1;
	[ObservableProperty] private string? _address2;
	[ObservableProperty] private string? _city;
	[ObservableProperty] private string? _code;
	[ObservableProperty] private string? _country;
	[ObservableProperty] private string? _currency;
	[ObservableProperty] private string? _mail;
	[ObservableProperty] private string? _memo;
	[ObservableProperty] private string? _name;
	[ObservableProperty] private string? _phone;
	[ObservableProperty] private string? _url;
	[ObservableProperty] private string? _zip;
	#endregion

	// Injected lookup
	public IReadOnlyList<CountryModel>? CountryList { get; set; }

	public string? CountryName =>
		CountryList?.FirstOrDefault( c => c.CountryId == CountryId )?.CountryName;

	#region ColumnMappings
	public static readonly Dictionary<string, string[]> ColumnMappings = new()
	{
		[nameof(Id)] = [ "ID" ],

		[nameof(Code)] =
		[
			"Zoeknaam",
			"Search name",
			"Suchname" ],

		[nameof(Name)] = [
			"Suppliernaam",
			"Supplier name",
			"Lieferantenname" ],

	};
	#endregion

	// Mapping dictionary for mapping Database Header to Property name
	public static readonly Dictionary<string, string> HeaderToPropertyMap = new()
	{
		{ DBNames.SupplierFieldNameId, "Id" },
		{ DBNames.SupplierFieldNameCurrencyId, "CurrencyId" },
		{ DBNames.SupplierFieldNameCountryId, "CountryId" },
		{ DBNames.SupplierFieldNameCode, "Code" },
		{ DBNames.SupplierFieldNameName, "Name" },
		{ DBNames.SupplierFieldNameAddress1, "Address1" },
		{ DBNames.SupplierFieldNameAddress2, "Address2" },
		{ DBNames.SupplierFieldNameZip, "Zip" },
		{ DBNames.SupplierFieldNameCity, "City" },
		{ DBNames.SupplierFieldNameUrl, "Url" },
		{ DBNames.SupplierFieldNameMemo, "Memo" },
		{ DBNames.SupplierFieldNameShippingCosts, "ShippingCosts" },
		{ DBNames.SupplierFieldNameMinShippingCosts, "MinShippingCosts" },
		{ DBNames.SupplierFieldNameOrderCosts, "OrderCosts" },
	};
}