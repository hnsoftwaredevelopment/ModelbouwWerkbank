namespace Modelbouwer.Models;

public partial class SupplierContactFunctionsModel : ObservableObject
{
	[ObservableProperty] private int _contactTypeId;
	[ObservableProperty] private string ? _contactTypeName;

	public static readonly Dictionary<string, string> HeaderToPropertyMap = new()
	{
		{ DBNames.ContactTypeFieldNameId, "ContactTypeId" },
		{ DBNames.ContactTypeFieldNameName, "ContactTypeName" }
	};
}