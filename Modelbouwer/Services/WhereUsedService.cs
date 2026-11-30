using System.Globalization;

namespace Modelbouwer.Services;

/// <summary>
/// Finds where master data items are used (KAN-149). Each master table has one SQL source that returns a row per
/// usage: MasterId, Kind, IsChild, TargetId, Code, Description and the detail columns ContactName, ProductNumber,
/// OrderDate, TimeEntries and AmountUsed. Counts group that source by MasterId.
/// </summary>
/// <remarks>
/// Text columns all come from tables with utf8mb4_general_ci. The kind is a literal, so it gets the same collation
/// explicitly; otherwise a connection with another collation fails with "Illegal mix of collations for operation 'UNION'".
/// Details keep their own type (date, number) for the same reason: converting them to text gives them the connection collation.
/// </remarks>
public class WhereUsedService : IWhereUsedService
{
	private const string Db = "modelbuilder";
	private const string Collation = "utf8mb4_general_ci";
	private readonly GenericDataService _dataService;

	public WhereUsedService( GenericDataService dataService )
	{
		_dataService = dataService;
	}

	/// <summary>The kind as text with the collation of the tables.</summary>
	private static string K( MasterDataKind kind ) => $"CONVERT('{kind}' USING utf8mb4) COLLATE {Collation}";

	/// <summary>One SELECT of the source, with the columns always in the same order.</summary>
	private static string Line( string masterId, MasterDataKind kind, bool isChild, string targetId, string code, string description,
		string contactName = "NULL", string productNumber = "NULL", string orderDate = "NULL", string timeEntries = "NULL", string amountUsed = "NULL" ) =>
		$"SELECT {masterId} AS MasterId, {K( kind )} AS Kind, {( isChild ? 1 : 0 )} AS IsChild, {targetId} AS TargetId, " +
		$"{code} AS Code, {description} AS Description, {contactName} AS ContactName, {productNumber} AS ProductNumber, " +
		$"{orderDate} AS OrderDate, {timeEntries} AS TimeEntries, {amountUsed} AS AmountUsed";

	private static string Products( string column ) =>
		$"{Line( $"p.{column}", MasterDataKind.Product, false, "p.Id", "p.Code", "p.Name" )} FROM {Db}.product p WHERE p.{column} IS NOT NULL";

	private static string Children( string table, MasterDataKind kind ) =>
		$"{Line( "c.ParentId", kind, true, "c.Id", "NULL", "c.Name" )} FROM {Db}.{table} c WHERE c.ParentId IS NOT NULL";

	private static string Orders( string column ) =>
		$"{Line( $"o.{column}", MasterDataKind.Order, false, "o.Id", "o.OrderNumber", "s.Name", orderDate: "o.OrderDate" )} " +
		$"FROM {Db}.supplyorder o LEFT JOIN {Db}.supplier s ON s.Id = o.Supplier_Id WHERE o.{column} IS NOT NULL";

	private static string Union( params string [] parts ) => string.Join( " UNION ALL ", parts );

	/// <summary>The usage source per master table. Internal so tests can check every table has one.</summary>
	internal static readonly IReadOnlyDictionary<MasterDataKind, string> Sources = new Dictionary<MasterDataKind, string>
	{
		[ MasterDataKind.Brand ] = Products( "Brand_Id" ),
		[ MasterDataKind.Unit ] = Products( "Unit_Id" ),
		[ MasterDataKind.Category ] = Union( Products( "Category_Id" ), Children( "category", MasterDataKind.Category ) ),
		[ MasterDataKind.StorageLocation ] = Union( Products( "Storage_Id" ), Children( "storage", MasterDataKind.StorageLocation ) ),
		[ MasterDataKind.ContactType ] =
			$"{Line( "sc.Contacttype_Id", MasterDataKind.Supplier, false, "s.Id", "s.Code", "s.Name", contactName: "sc.Name" )} " +
			$"FROM {Db}.suppliercontact sc JOIN {Db}.supplier s ON s.Id = sc.Supplier_Id WHERE sc.Contacttype_Id IS NOT NULL",
		[ MasterDataKind.Country ] =
			$"{Line( "s.Country_Id", MasterDataKind.Supplier, false, "s.Id", "s.Code", "s.Name" )} FROM {Db}.supplier s WHERE s.Country_Id IS NOT NULL",
		[ MasterDataKind.Currency ] = Union(
			$"{Line( "c.Defaultcurrency_Id", MasterDataKind.Country, false, "c.Id", "c.Code", "c.Name" )} FROM {Db}.country c WHERE c.Defaultcurrency_Id IS NOT NULL",
			$"{Line( "s.Currency_Id", MasterDataKind.Supplier, false, "s.Id", "s.Code", "s.Name" )} FROM {Db}.supplier s WHERE s.Currency_Id IS NOT NULL",
			Orders( "Currency_Id" ) ),
		[ MasterDataKind.Supplier ] = Union(
			$"{Line( "ps.Supplier_Id", MasterDataKind.Product, false, "p.Id", "p.Code", "p.Name", productNumber: "ps.ProductNumber" )} " +
			$"FROM {Db}.productsupplier ps JOIN {Db}.product p ON p.Id = ps.Product_Id",
			Orders( "Supplier_Id" ) ),
		[ MasterDataKind.WorkType ] = Union(
			$"{Line( "t.worktype_Id", MasterDataKind.Project, false, "pr.Id", "pr.Code", "pr.Name", timeEntries: "COUNT(*)" )} " +
			$"FROM {Db}.time t JOIN {Db}.project pr ON pr.Id = t.project_Id WHERE t.worktype_Id IS NOT NULL GROUP BY t.worktype_Id, pr.Id, pr.Code, pr.Name",
			Children( "worktype", MasterDataKind.WorkType ) ),
		[ MasterDataKind.Product ] = Union(
			$"{Line( "ps.Product_Id", MasterDataKind.Supplier, false, "s.Id", "s.Code", "s.Name", productNumber: "ps.ProductNumber" )} " +
			$"FROM {Db}.productsupplier ps JOIN {Db}.supplier s ON s.Id = ps.Supplier_Id",
			$"SELECT DISTINCT {Line( "ol.Product_Id", MasterDataKind.Order, false, "o.Id", "o.OrderNumber", "s.Name", orderDate: "o.OrderDate" ).Substring( "SELECT ".Length )} " +
			$"FROM {Db}.supplyorderline ol JOIN {Db}.supplyorder o ON o.Id = ol.Supplyorder_Id LEFT JOIN {Db}.supplier s ON s.Id = o.Supplier_Id",
			$"{Line( "pu.product_Id", MasterDataKind.Project, false, "pr.Id", "pr.Code", "pr.Name", amountUsed: "SUM(pu.AmountUsed)" )} " +
			$"FROM {Db}.productusage pu JOIN {Db}.project pr ON pr.Id = pu.project_Id GROUP BY pu.product_Id, pr.Id, pr.Code, pr.Name" )
	};

	internal static string CountQuery( MasterDataKind table ) =>
		$"SELECT u.MasterId AS MasterId, COUNT(*) AS UsageCount FROM ( {Source( table )} ) u GROUP BY u.MasterId;";

	internal static string ListQuery( MasterDataKind table ) =>
		$"SELECT u.Kind, u.IsChild, u.TargetId, u.Code, u.Description, u.ContactName, u.ProductNumber, u.OrderDate, u.TimeEntries, u.AmountUsed " +
		$"FROM ( {Source( table )} ) u WHERE u.MasterId = @MasterId ORDER BY u.IsChild, u.Kind, u.Code, u.Description;";

	private static string Source( MasterDataKind table ) =>
		Sources.TryGetValue( table, out var sql )
			? sql
			: throw new ArgumentOutOfRangeException( nameof( table ), table, "No where-used source for this table." );

	public async Task<Dictionary<int, int>> GetUsageCountsAsync( MasterDataKind table, CancellationToken cancellationToken = default )
	{
		var rows = await _dataService.ExecuteQueryAsync( CountQuery( table ), reader => (
			Id: DatabaseValueConverter.GetInt( reader [ "MasterId" ] ),
			Count: DatabaseValueConverter.GetInt( reader [ "UsageCount" ] ) ), null, cancellationToken ) ?? [];

		return rows.ToDictionary( r => r.Id, r => r.Count );
	}

	public async Task<List<WhereUsedItemModel>> GetUsagesAsync( MasterDataKind table, int id, CancellationToken cancellationToken = default )
	{
		var parameters = new Dictionary<string, object> { { "@MasterId", id } };

		return await _dataService.ExecuteQueryAsync( ListQuery( table ), reader =>
		{
			var kind = Enum.Parse<MasterDataKind>( DatabaseValueConverter.GetString( reader [ "Kind" ] ) ?? string.Empty );
			var isChild = DatabaseValueConverter.GetInt( reader [ "IsChild" ] ) == 1;
			return new WhereUsedItemModel
			{
				Kind = kind,
				IsChild = isChild,
				TargetId = DatabaseValueConverter.GetInt( reader [ "TargetId" ] ),
				KindText = KindText( kind, isChild ),
				Code = DatabaseValueConverter.GetString( reader [ "Code" ] ),
				Description = DatabaseValueConverter.GetString( reader [ "Description" ] ),
				ContactName = OptionalText( reader [ "ContactName" ] ),
				SupplierProductNumber = OptionalText( reader [ "ProductNumber" ] ),
				OrderDate = reader [ "OrderDate" ] is DBNull or null ? null : Convert.ToDateTime( reader [ "OrderDate" ], CultureInfo.InvariantCulture ),
				TimeEntries = reader [ "TimeEntries" ] is DBNull or null ? null : Convert.ToInt32( reader [ "TimeEntries" ], CultureInfo.InvariantCulture ),
				AmountUsed = reader [ "AmountUsed" ] is DBNull or null ? null : Convert.ToDouble( reader [ "AmountUsed" ], CultureInfo.InvariantCulture )
			};
		}, parameters, cancellationToken ) ?? [];
	}

	/// <summary>
	/// A detail text, or null when the line has none. DatabaseValueConverter.GetString turns NULL into an empty string,
	/// which made the window show detail columns that apply to no line at all.
	/// </summary>
	internal static string? OptionalText( object? value )
	{
		var text = value is null or DBNull ? null : value.ToString();
		return string.IsNullOrWhiteSpace( text ) ? null : text;
	}

	internal static string KindText( MasterDataKind kind, bool isChild ) => kind switch
	{
		_ when isChild => Lang.WhereUsedKindChild,
		MasterDataKind.Product => Lang.WhereUsedKindProduct,
		MasterDataKind.Supplier => Lang.WhereUsedKindSupplier,
		MasterDataKind.Country => Lang.WhereUsedKindCountry,
		MasterDataKind.Order => Lang.WhereUsedKindOrder,
		MasterDataKind.Project => Lang.WhereUsedKindProject,
		_ => kind.ToString()
	};
}
