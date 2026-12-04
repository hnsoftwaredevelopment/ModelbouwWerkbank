namespace Modelbouwer.ViewModels;

// KAN-306: which data of an item goes into the Excel export of each master data screen. All data of the item, related
// items by name instead of id, numbers and dates with their own type. The order of the rows and the filter come from
// the grid. Memo fields (formatted text) and pictures are left out.

public partial class BrandPageViewModel
{
	public override IReadOnlyList<ExcelColumn<BrandModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderBrand, b => b.BrandName ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableBrands;
}

public partial class UnitPageViewModel
{
	public override IReadOnlyList<ExcelColumn<UnitModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderUnit, u => u.UnitName ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableUnits;
}

public partial class ContactTypePageViewModel
{
	public override IReadOnlyList<ExcelColumn<ContactTypeModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderContactType, c => c.ContactTypeName ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableContactTypes;
}

public partial class CountryPageViewModel
{
	public override IReadOnlyList<ExcelColumn<CountryModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderCountryCode, c => c.CountryCode ),
		new( Lang.ExcelHeaderCountry, c => c.CountryName ),
		new( Lang.ExcelHeaderCurrency, c => Currencies.FirstOrDefault( x => x.CurrencyId == c.CountryCurrencyId )?.CurrencyCode ?? c.CountryCurrencySymbol ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableCountries;
}

public partial class CurrencyPageViewModel
{
	public override IReadOnlyList<ExcelColumn<CurrencyModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderCurrencyCode, c => c.CurrencyCode ),
		new( Lang.ExcelHeaderName, c => c.CurrencyName ),
		new( Lang.ExcelHeaderSymbol, c => c.CurrencySymbol ),
		new( Lang.ExcelHeaderConversionRate, c => c.CurrencyConversionRate ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableCurrencies;
}

public partial class CategoryPageViewModel
{
	public override IReadOnlyList<ExcelColumn<CategoryModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderCategory, c => c.CategoryName ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableCategories;
}

public partial class StorageLocationPageViewModel
{
	public override IReadOnlyList<ExcelColumn<StorageLocationModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderStorageLocation, s => s.StorageName ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableStorageLocations;
}

public partial class WorkTypePageViewModel
{
	public override IReadOnlyList<ExcelColumn<WorkTypeModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderWorkType, w => w.WorktypeName ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableWorkTypes;
}

public partial class ProductPageViewModel
{
	public override IReadOnlyList<ExcelColumn<ProductModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderCode, p => p.ProductCode ),
		new( Lang.ExcelHeaderProductName, p => p.ProductName ),
		new( Lang.ExcelHeaderDimensions, p => p.ProductDimensions ),
		new( Lang.ExcelHeaderBrand, p => ProductBrand.FirstOrDefault( b => b.BrandId == p.ProductBrandId )?.BrandName ),
		new( Lang.ExcelHeaderCategory, p => AllCategories.FirstOrDefault( c => c.CategoryId == p.ProductCategoryId )?.CategoryName ),
		new( Lang.ExcelHeaderUnit, p => ProductUnit.FirstOrDefault( u => u.UnitId == p.ProductUnitId )?.UnitName ),
		new( Lang.ExcelHeaderStorageLocation, p => AllStorageLocations.FirstOrDefault( s => s.StorageId == p.ProductStorageId )?.StorageName ),
		new( Lang.ExcelHeaderCostPrice, p => p.ProductPrice ),
		new( Lang.ExcelHeaderPackagePrice, p => p.ProductPackagePrice ),
		new( Lang.ExcelHeaderStandardQuantity, p => p.ProductStandardQuantity ),
		new( Lang.ExcelHeaderMinimalStock, p => p.ProductMinimalStock ),
		new( Lang.ExcelHeaderStock, p => p.CurrentInventory ),
		new( Lang.ExcelHeaderInOrder, p => p.InOrder ),
		new( Lang.ExcelHeaderProjectCosts, p => YesNo( p.ProductProjectCosts != 0 ) ),
		new( Lang.ExcelHeaderHidden, p => YesNo( p.ProductHide != 0 ) ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableProducts;
}

public partial class SupplierPageViewModel
{
	public override IReadOnlyList<ExcelColumn<SupplierModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderCode, s => s.Code ),
		new( Lang.ExcelHeaderName, s => s.Name ),
		new( Lang.ExcelHeaderAddress1, s => s.Address1 ),
		new( Lang.ExcelHeaderAddress2, s => s.Address2 ),
		new( Lang.ExcelHeaderZip, s => s.Zip ),
		new( Lang.ExcelHeaderCity, s => s.City ),
		new( Lang.ExcelHeaderCountry, s => s.CountryName ?? s.Country ),
		new( Lang.ExcelHeaderCurrency, s => s.Currency ),
		new( Lang.ExcelHeaderWebsite, s => s.Url ),
		new( Lang.ExcelHeaderMail, s => s.Mail ),
		new( Lang.ExcelHeaderPhone, s => s.Phone ),
		new( Lang.ExcelHeaderShippingCosts, s => s.ShippingCosts ),
		new( Lang.ExcelHeaderShippingCostsMax, s => s.MinShippingCosts ),
		new( Lang.ExcelHeaderOrderCosts, s => s.OrderCosts ),
		new( Lang.ExcelHeaderOrderCostsMax, s => s.MinOrderCosts ),
		UsageColumn()
	];

	public override string ExcelTableName => Lang.ExcelTableSuppliers;
}

public partial class ProjectPageViewModel
{
	public override IReadOnlyList<ExcelColumn<ProjectModel>> ExcelColumns =>
	[
		new( Lang.ExcelHeaderCode, p => p.ProjectCode ),
		new( Lang.ExcelHeaderProjectName, p => p.ProjectName ),
		new( Lang.ExcelHeaderStartDate, p => p.ProjectStartDate ),
		new( Lang.ExcelHeaderEndDate, p => p.ProjectDisplayEndDate ),
		new( Lang.ExcelHeaderClosed, p => YesNo( p.ProjectClosed ) ),
		new( Lang.ExcelHeaderExpectedEndDate, p => p.ProjectExpectedEndDate ),
		new( Lang.ExcelHeaderExpectedHours, p => p.ProjectExpectedTime )
	];

	public override string ExcelTableName => Lang.ExcelTableProjects;

	/// <summary>The hours and the material usage of the exported projects, each on a worksheet of its own (Herbert).</summary>
	public override async Task<IReadOnlyList<ExcelSheet>> GetExtraSheetsAsync( IReadOnlyList<ProjectModel> items, CancellationToken cancellationToken )
	{
		var hours = new List<(ProjectModel Project, TimeEntryModel Entry)>();
		var usage = new List<(ProjectModel Project, MaterialUsageModel Usage)>();
		foreach ( var project in items.Where( p => p.ProjectId > 0 ) )
		{
			var entries = await _timeRegistrationService.GetTimeEntriesByProjectAsync( project.ProjectId, cancellationToken ) ?? [ ];
			hours.AddRange( entries.OrderBy( e => e.WorkDate ).ThenBy( e => e.StartTime, StringComparer.Ordinal ).Select( e => (project, e) ) );

			var usages = await _timeRegistrationService.GetMaterialUsageByProjectAsync( project.ProjectId, cancellationToken ) ?? [ ];
			usage.AddRange( usages.OrderBy( u => u.UsageDate ).Select( u => (project, u) ) );
		}

		return
		[
			ExcelSheet.Create( Lang.ExcelSheetHours, hours,
			[
				new( Lang.ExcelHeaderProject, h => h.Project.ProjectCode ),
				new( Lang.ExcelHeaderProjectName, h => h.Project.ProjectName ),
				new( Lang.ExcelHeaderDate, h => h.Entry.WorkDate ),
				new( Lang.ExcelHeaderStartTime, h => TimeOfDay( h.Entry.StartTime ) ),
				new( Lang.ExcelHeaderEndTime, h => TimeOfDay( h.Entry.EndTime ) ),
				new( Lang.ExcelHeaderHours, h => h.Entry.WorkedHours ),
				new( Lang.ExcelHeaderWorkType, h => h.Entry.WorktypeName ),
				new( Lang.ExcelHeaderComment, h => h.Entry.Comment )
			] ),
			ExcelSheet.Create( Lang.ExcelSheetUsage, usage,
			[
				new( Lang.ExcelHeaderProject, u => u.Project.ProjectCode ),
				new( Lang.ExcelHeaderProjectName, u => u.Project.ProjectName ),
				new( Lang.ExcelHeaderDate, u => u.Usage.UsageDate ),
				new( Lang.ExcelHeaderProductCode, u => u.Usage.ProductCode ),
				new( Lang.ExcelHeaderProduct, u => u.Usage.ProductName ),
				new( Lang.ExcelHeaderCategory, u => u.Usage.CategoryName ),
				new( Lang.ExcelHeaderAmount, u => u.Usage.Amount ),
				new( Lang.ExcelHeaderUnit, u => u.Usage.UnitName ),
				new( Lang.ExcelHeaderPrice, u => u.Usage.Price ),
				new( Lang.ExcelHeaderCosts, u => u.Usage.Costs ),
				new( Lang.ExcelHeaderComment, u => u.Usage.Comment )
			] )
		];
	}

	/// <summary>"09:30" as a time of day for Excel; the text itself when it is no time.</summary>
	internal static object? TimeOfDay( string? text ) =>
		TimeSpan.TryParse( text, CultureInfo.InvariantCulture, out var time ) ? time : text;
}
