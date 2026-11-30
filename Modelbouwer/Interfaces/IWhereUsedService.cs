namespace Modelbouwer.Interfaces;

/// <summary>Where master data items are used (KAN-149).</summary>
public interface IWhereUsedService
{
	/// <summary>Number of places each item of <paramref name="table"/> is used, by item id. Unused items are missing.</summary>
	Task<Dictionary<int, int>> GetUsageCountsAsync( MasterDataKind table, CancellationToken cancellationToken = default );

	/// <summary>The places item <paramref name="id"/> of <paramref name="table"/> is used.</summary>
	Task<List<WhereUsedItemModel>> GetUsagesAsync( MasterDataKind table, int id, CancellationToken cancellationToken = default );
}
