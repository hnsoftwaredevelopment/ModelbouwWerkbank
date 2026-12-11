namespace Modelbouwer.Models;

/// <summary>
/// The fields to change on several products at once (KAN-368). A field that is <c>null</c> is not changed, so each
/// product keeps its own value for it.
/// </summary>
public sealed record ProductBulkChanges
{
	public int? CategoryId { get; init; }
	public int? StorageId { get; init; }
	public int? BrandId { get; init; }
	public int? UnitId { get; init; }
	public double? MinimalStock { get; init; }

	/// <summary>True: hidden in the stock screens; false: shown again.</summary>
	public bool? Hide { get; init; }

	/// <summary>True: counts as project costs; false: does not.</summary>
	public bool? ProjectCosts { get; init; }

	/// <summary>True when at least one field is changed.</summary>
	public bool HasChanges =>
		CategoryId != null || StorageId != null || BrandId != null || UnitId != null ||
		MinimalStock != null || Hide != null || ProjectCosts != null;

	/// <summary>Puts the changed fields on a product that is already in memory.</summary>
	public void ApplyTo( ProductModel product )
	{
		if ( CategoryId is { } category )
			product.ProductCategoryId = category;
		if ( StorageId is { } storage )
			product.ProductStorageId = storage;
		if ( BrandId is { } brand )
			product.ProductBrandId = brand;
		if ( UnitId is { } unit )
			product.ProductUnitId = unit;
		if ( MinimalStock is { } minimal )
			product.ProductMinimalStock = minimal;
		if ( Hide is { } hide )
			product.ProductHide = hide ? 1 : 0;
		if ( ProjectCosts is { } costs )
			product.ProductProjectCosts = costs ? 1 : 0;
	}
}
