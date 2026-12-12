using System.ComponentModel;

using DocumentFormat.OpenXml.Office2010.Excel;

namespace Modelbouwer.Models;

public partial class ProductModel : ObservableObject
{
	[ObservableProperty] private byte [ ]? _productImage;

	[ObservableProperty] private double _productMinimalStock;
	[ObservableProperty] private double _currentInventory;
	[ObservableProperty] private double _inOrder;

	[ObservableProperty] private double _productPrice;

	[ObservableProperty] private double _productPackagePrice;

	[ObservableProperty] private double _productStandardQuantity;

	[ObservableProperty] private int _productBrandId;

	[ObservableProperty] private int _productCategoryId;

	[ObservableProperty] private int _productId;

	[ObservableProperty] private int _productProjectCosts;

	[ObservableProperty] private int _productStorageId;

	[ObservableProperty] private int _productUnitId;

	[ObservableProperty] private int _productHide;

	[ObservableProperty] private string? _productCode;

	[ObservableProperty] private string? _productDimensions;

	[ObservableProperty] private double _productImageRotationAngle;

	[ObservableProperty] private string? _productMemo;

	[ObservableProperty] private string? _productName;

	// Define the property that you want to use in TLists (for example in the errorList
	public string? Name => ProductName;

	// KAN-307: names of the related items and yes/no texts, for the extra columns of the product list (and their
	// export, sorting and grouping). Filled by the product screen; not stored, and no unsaved change.
	[ObservableProperty] private string? _brandName;
	[ObservableProperty] private string? _categoryName;
	[ObservableProperty] private string? _unitName;
	[ObservableProperty] private string? _storageName;

	public string ProjectCostsText => ProductProjectCosts != 0 ? Lang.ExcelValueYes : Lang.ExcelValueNo;
	public string HiddenText => ProductHide != 0 ? Lang.ExcelValueYes : Lang.ExcelValueNo;

	partial void OnProductProjectCostsChanged( int value ) => OnPropertyChanged( nameof( ProjectCostsText ) );
	partial void OnProductHideChanged( int value ) => OnPropertyChanged( nameof( HiddenText ) );

	/// <summary>Properties that only show data; a change of them is not a change of the product.</summary>
	public static readonly IReadOnlySet<string> DisplayOnlyProperties = new HashSet<string>( StringComparer.Ordinal )
	{
		nameof( BrandName ), nameof( CategoryName ), nameof( UnitName ), nameof( StorageName ),
		nameof( ProjectCostsText ), nameof( HiddenText ), nameof( CurrentInventory ), nameof( InOrder )
	};

	partial void OnProductPriceChanged( double value )
	{
		if ( ProductStandardQuantity > 0 )
		{
			ProductPackagePrice = Math.Round( value * ProductStandardQuantity, 2, MidpointRounding.AwayFromZero );
		}
	}

	partial void OnProductPackagePriceChanged( double value )
	{
		if ( ProductStandardQuantity > 0 )
		{
			ProductPrice = Math.Round( value / ProductStandardQuantity, 6, MidpointRounding.AwayFromZero );
		}
	}

	partial void OnProductStandardQuantityChanged( double value )
	{
		// Herbereken indien nodig
		if ( ProductPrice > 0 )
		{
			ProductPackagePrice = Math.Round( ProductPrice * value, 2, MidpointRounding.AwayFromZero );
		}
		else if ( ProductPackagePrice > 0 )
		{
			ProductPrice = Math.Round( ProductPackagePrice / value, 6, MidpointRounding.AwayFromZero );
		}
	}

	#region ColumnMappings
	public static readonly Dictionary<string, string[]> ColumnMappings = new()
	{
		[nameof(Id)] = [ "ID" ],

		[nameof(ProductCode)] =
		[
			"Zoek naam",
			"Search name",
			"Suchname" ],

		[nameof(ProductName)] = [
			"Produktnaam",
			"Product name",
			"Produktname" ],

	};
	#endregion

	// Mapping dictionary for mapping Database Header to Property name
	public static readonly Dictionary<string, string> HeaderToPropertyMap = new()
	{
		{ DBNames.ProductFieldNameBrandId, "_productBrandId" },
		{ DBNames.ProductFieldNameCategoryId, "_productCategoryId" },
		{ DBNames.ProductFieldNameCode, "_productCode" },
		{ DBNames.ProductFieldNameDimensions, "_productDimensions" },
		{ DBNames.ProductFieldNameId, "_productId" },
		{ DBNames.ProductFieldNameImage, "_productImage" },
		{ DBNames.ProductFieldNameImageRotationAngle, "_productImageRotationAngle" },
		{ DBNames.ProductFieldNameMinimalStock, "_productMinimalStock" },
		{ DBNames.ProductFieldNameName, "_productName" },
		{ DBNames.ProductFieldNamePrice, "_productPrice" },
		{ DBNames.ProductFieldNameProjectCosts, "_productProjectCosts" },
		{ DBNames.ProductFieldNameStandardOrderQuantity, "_productStandardQuantity" },
		{ DBNames.ProductFieldNameStorageId, "_productStorageId" },
		{ DBNames.ProductFieldNameUnitId, "_productUnitId" },
	};

	public ProductModel()
	{
		// Subscribe to property changed events from generated properties to mark state
		this.PropertyChanged += ProductModel_PropertyChanged;
	}

	private void ProductModel_PropertyChanged( object? sender, PropertyChangedEventArgs e )
	{
		if ( e.PropertyName == nameof( State ) )
			return;

		if ( State == RecordState.Unchanged )
		{
			// set backing field directly to avoid recursion into SetProperty
			_state = RecordState.Modified;
			OnPropertyChanged( nameof( StatusMarker ) );
		}
	}

	// Copy constructor
	public ProductModel( ProductModel other )
	{
		_productPrice = other._productPrice;
		_productPackagePrice = other._productPackagePrice;
		_productStandardQuantity = other._productStandardQuantity;
	}

	// Added record state tracking
	public enum RecordState
	{
		Unchanged,
		Added,
		Modified,
		Deleted
	}

	private RecordState _state = RecordState.Unchanged;
	public RecordState State
	{
		get => _state;
		set => SetProperty( ref _state, value );
	}

	public string StatusMarker => State == RecordState.Unchanged ? string.Empty : "*";

}