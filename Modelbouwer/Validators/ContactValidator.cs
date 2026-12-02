namespace Modelbouwer.Validators;

public class ContactValidator : IEntityValidator<SupplierContactModel>
{
	private readonly IContactService _dataService;

	public ContactValidator( IContactService dataService ) => _dataService = dataService;

	public Task<ValidationResult> ValidateAsync( SupplierContactModel contact ) => ValidateAsync( contact, CancellationToken.None );

	public async Task<ValidationResult> ValidateAsync( SupplierContactModel contact, CancellationToken cancellationToken )
	{
		var result = new ValidationResult();

		// Name
		if ( string.IsNullOrWhiteSpace( contact.Name ) )
		{
			result.Errors.Add( Lang.ExportValidationMessageNameRequirered );
		}
		else if ( contact.Name.Length > 100 )
		{
			result.Errors.Add( Lang.ExportValidationMessageNameLength );
		}

		// Duplicate name within the same supplier (KAN-299): two suppliers may each have a contact "Algemeen", and an
		// existing contact does not clash with itself.
		if ( !string.IsNullOrWhiteSpace( contact.Name ) &&
			await _dataService.NameExistsForSupplierAsync( contact.SupplierId, contact.Name, contact.SupplierContactId, cancellationToken ) )
		{
			result.Errors.Add( Lang.ExportValidationContactNameExists );
		}

		// Function
		if ( contact.ContactTypeId <= 0 )
		{
			result.Errors.Add( Lang.ContactValidationFunctionRequired );
		}

		return result;
	}
}