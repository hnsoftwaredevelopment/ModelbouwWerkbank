namespace Modelbouwer.Models;

public partial class SupplierContactModel : ObservableObject
{
	[ObservableProperty] private int _supplierContactId;
	[ObservableProperty] private int _supplierId;
	[ObservableProperty] private int _contactId;

	private int _contactTypeId;
	public int ContactTypeId
	{
		get => _contactTypeId;
		set
		{
			if ( SetProperty( ref _contactTypeId, value ) )
			{
				// Notify ContactTypeName changes whenever ContactTypeId changes
				OnPropertyChanged( nameof( ContactTypeName ) );
			}
		}
	}
	[ObservableProperty] private string? _name;
	[ObservableProperty] private string? _mail;
	[ObservableProperty] private string? _phone;

	// Lookup voor contacttypes
	[ObservableProperty] private IReadOnlyList<ContactTypeModel>? _contactTypeList;

	public string? ContactTypeName => ContactTypeList?.FirstOrDefault( ct => ct.ContactTypeId == ContactTypeId )?.ContactTypeName;

	public void RefreshContactTypeName() => OnPropertyChanged( nameof( ContactTypeName ) );
}