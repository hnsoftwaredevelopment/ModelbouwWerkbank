namespace Modelbouwer.Models;

/// <summary>The screens a "where used" line can lead to, and the master data tables that have a used count (KAN-149).</summary>
public enum MasterDataKind
{
	Brand,
	Category,
	ContactType,
	Country,
	Currency,
	StorageLocation,
	Supplier,
	Unit,
	WorkType,
	Product,
	Project,
	Order
}

/// <summary>One place where a master data item is used, for example a product that has the brand (KAN-149).</summary>
public class WhereUsedItemModel
{
	/// <summary>The screen the line leads to.</summary>
	public MasterDataKind Kind { get; init; }

	/// <summary>True when the line is a child item in the same tree (a subcategory of a category, and so on).</summary>
	public bool IsChild { get; init; }

	/// <summary>Id of the item to open in that screen.</summary>
	public int TargetId { get; init; }

	public string KindText { get; init; } = string.Empty;
	public string? Code { get; init; }
	public string? Description { get; init; }

	// Details; the where-used window only shows the columns that have a value on at least one line.

	/// <summary>Contact with this contact type (contact type → supplier).</summary>
	public string? ContactName { get; init; }

	/// <summary>The supplier's article number (supplier ↔ product).</summary>
	public string? SupplierProductNumber { get; init; }

	/// <summary>Date of the order (lines that lead to an order).</summary>
	public DateTime? OrderDate { get; init; }

	/// <summary>Number of time entries on the project (work type → project).</summary>
	public int? TimeEntries { get; init; }

	/// <summary>Amount of the product used on the project (product → project).</summary>
	public double? AmountUsed { get; init; }
}
