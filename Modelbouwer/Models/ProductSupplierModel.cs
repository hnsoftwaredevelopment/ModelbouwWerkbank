namespace Modelbouwer.Model;

public partial class ProductSupplierModel : ObservableObject
{
	[ObservableProperty] private int _productSupplierId;

	[ObservableProperty] private int _productId;

	[ObservableProperty] private int _supplierId;

	[ObservableProperty] private int _currencyId;

	[ObservableProperty] private string? _supplierName;

	[ObservableProperty] private string? _productNumber;

	[ObservableProperty] private string? _productName;

	[ObservableProperty] private double _price;

	[ObservableProperty] private string? _uRL;

	[ObservableProperty] private bool? _defaultSupplier;

	[ObservableProperty] private bool? _defaultSupplierCheck;

	[ObservableProperty] private string? _currencySymbol;

	// Define the property that you want to use in TLists (for example in the errorList
	public string? Name => ProductName;

	// Mapping dictionary for mapping Database Header to Property name
	public static readonly Dictionary<string, string> HeaderToPropertyMap = new()
	{
		{ DBNames.ProductSupplierFieldNameId, "ProductSupplierId" },
		{ DBNames.ProductSupplierFieldNameProductId, "ProductId" },
		{ DBNames.ProductSupplierFieldNameSupplierId, "SupplierId" },
		{ DBNames.ProductSupplierFieldNameCurrencyId, "CurrencyId" },
		{ DBNames.ProductSupplierFieldNameProductNumber, "ProductNumber" },
		{ DBNames.ProductSupplierFieldNameProductName, "ProductName" },
		{ DBNames.ProductSupplierFieldNameSupplierName, "SupplierName" },
		{ DBNames.ProductSupplierFieldNamePrice, "Price" },
		{ DBNames.ProductSupplierFieldNameProductUrl, "URL" },
		{ DBNames.ProductSupplierFieldNameDefaultSupplier, "ProductSupplierDefaultSupplier" }
	};
}