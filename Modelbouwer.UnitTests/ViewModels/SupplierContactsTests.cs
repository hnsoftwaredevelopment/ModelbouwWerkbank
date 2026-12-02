using Modelbouwer.Validators;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-299: supplier contacts are saved and deleted in the database.</summary>
[TestClass]
public class SupplierContactsTests
{
	private Mock<IContactService> _contacts = null!;
	private Mock<IEntityValidator<SupplierContactModel>> _validator = null!;
	private List<string> _messages = null!;

	private static readonly SupplierModel Cornwall = new() { Id = 1, Name = "Cornwall" };
	private static readonly SupplierModel Krikke = new() { Id = 3, Name = "Krikke" };

	[TestInitialize]
	public void Setup()
	{
		_contacts = new Mock<IContactService>();
		_contacts.Setup( s => s.GetAllContactsAsync() ).ReturnsAsync(
		[
			new SupplierContactModel { SupplierContactId = 10, SupplierId = 1, Name = "Algemeen", ContactTypeId = 1 },
			new SupplierContactModel { SupplierContactId = 11, SupplierId = 3, Name = "Ron", ContactTypeId = 1 }
		] );
		_contacts.Setup( s => s.InsertNewContactAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( 42 );
		_validator = new Mock<IEntityValidator<SupplierContactModel>>();
		_validator.Setup( v => v.ValidateAsync( It.IsAny<SupplierContactModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );
		_messages = [];
	}

	private async Task<SupplierPageViewModel> CreateAsync()
	{
		var suppliers = new Mock<ISupplierService>();
		suppliers.Setup( s => s.GetAllSuppliersAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ Cornwall, Krikke ] );
		var countries = new Mock<ICountryService>();
		countries.Setup( s => s.GetAllCountriesAsync() ).ReturnsAsync( [ ] );
		var currencies = new Mock<ICurrencyService>();
		currencies.Setup( s => s.GetAllCurrenciesAsync() ).ReturnsAsync( [ ] );
		var types = new Mock<IContactTypeService>();
		types.Setup( s => s.GetAllContactTypesAsync() ).ReturnsAsync( [ new ContactTypeModel { ContactTypeId = 1, ContactTypeName = "Algemeen" } ] );
		var orders = new Mock<IStockOrderService>();
		orders.Setup( s => s.GetAllOrdersAsync() ).ReturnsAsync( [ ] );

		var vm = new SupplierPageViewModel( suppliers.Object, countries.Object, currencies.Object, _contacts.Object, types.Object, orders.Object,
			new Mock<IEntityValidator<SupplierModel>>().Object, null, _validator.Object )
		{
			ShowContactMessage = _messages.Add,
			ConfirmDeleteContact = _ => true,
			AskUnsavedContact = message => throw new AssertFailedException( $"Unexpected question: {message}" )
		};

		await WaitUntilAsync( () => vm.Items.Count == 2 && vm.Contacts.Count == 2 );
		vm.SelectedItem = Cornwall;
		return vm;
	}

	[TestMethod]
	public async Task SelectingAContact_EnablesDelete_NotSave()
	{
		var vm = await CreateAsync();

		Assert.AreEqual( "Algemeen", vm.SelectedContact?.Name, "The supplier's first contact is selected." );
		Assert.IsTrue( vm.DeleteContactCommand.CanExecute( null ), "Bug from KAN-149 testing: delete stayed disabled." );
		Assert.IsFalse( vm.SaveContactCommand.CanExecute( null ), "Nothing edited yet." );

		vm.SelectedContact = null;
		Assert.IsFalse( vm.DeleteContactCommand.CanExecute( null ) );
	}

	[TestMethod]
	public async Task SwitchingSupplier_SelectsOneOfItsOwnContacts()
	{
		var vm = await CreateAsync();

		vm.SelectedItem = Krikke;

		Assert.AreEqual( "Ron", vm.SelectedContact?.Name, "Delete can never hit Cornwall's contact while Krikke is shown." );
	}

	[TestMethod]
	public async Task EditingAContact_EnablesSave_AndSaveUpdatesTheDatabase()
	{
		var vm = await CreateAsync();
		Dictionary<string, object?>? saved = null;
		_contacts.Setup( s => s.UpdateContactAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.Callback<Dictionary<string, object?>, CancellationToken>( ( p, _ ) => saved = p )
			.Returns( Task.CompletedTask );

		vm.SelectedContact!.Mail = " info@cornwall.co.uk ";
		Assert.IsTrue( vm.SaveContactCommand.CanExecute( null ) );

		await vm.SaveContactCommand.ExecuteAsync( null );

		Assert.IsNotNull( saved );
		Assert.AreEqual( 10, saved [ $"@{DBNames.SupplierContactFieldNameId}" ] );
		Assert.AreEqual( "info@cornwall.co.uk", saved [ $"@{DBNames.SupplierContactFieldNameMail}" ], "Trimmed." );
		Assert.IsFalse( vm.HasUnsavedContactChanges );
		Assert.IsFalse( vm.SaveContactCommand.CanExecute( null ) );
	}

	[TestMethod]
	public async Task NewContact_IsInsertedAndGetsItsId()
	{
		var vm = await CreateAsync();

		vm.AddContactCommand.Execute( null );
		var contact = vm.SelectedContact!;
		Assert.IsTrue( vm.SaveContactCommand.CanExecute( null ), "A new contact can be saved at once." );
		contact.Name = "Matthias Lauterborn";

		await vm.SaveContactCommand.ExecuteAsync( null );

		Assert.AreEqual( 42, contact.SupplierContactId );
		Assert.AreEqual( "Algemeen", contact.ContactTypeName, "The function shows in the list." );
		_contacts.Verify( s => s.InsertNewContactAsync( It.Is<Dictionary<string, object?>>( p =>
			( int ) p [ $"@{DBNames.SupplierContactFieldNameSupplierId}" ]! == 1 &&
			( string ) p [ $"@{DBNames.SupplierContactFieldNameName}" ]! == "Matthias Lauterborn" ), It.IsAny<CancellationToken>() ), Times.Once );
		Assert.IsFalse( vm.HasUnsavedContactChanges );
	}

	[TestMethod]
	public async Task InvalidContact_ShowsTheErrorsAndIsNotSaved()
	{
		var vm = await CreateAsync();
		var invalid = new ValidationResult();
		invalid.Errors.Add( "Naam is verplicht" );
		_validator.Setup( v => v.ValidateAsync( It.IsAny<SupplierContactModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( invalid );
		vm.AddContactCommand.Execute( null );

		await vm.SaveContactCommand.ExecuteAsync( null );

		CollectionAssert.AreEqual( new [ ] { "Naam is verplicht" }, _messages );
		_contacts.Verify( s => s.InsertNewContactAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Never );
		Assert.IsTrue( vm.HasUnsavedContactChanges );
	}

	[TestMethod]
	public async Task DeletingAnUnsavedContact_OnlyRemovesItFromTheList()
	{
		var vm = await CreateAsync();
		vm.ConfirmDeleteContact = _ => throw new AssertFailedException( "No question for a contact that was never saved." );
		vm.AddContactCommand.Execute( null );

		await vm.DeleteContactCommand.ExecuteAsync( null );

		Assert.AreEqual( 1, vm.FilteredContacts.Count );
		_contacts.Verify( s => s.DeleteContactAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task CancelledDelete_KeepsTheContact()
	{
		var vm = await CreateAsync();
		vm.ConfirmDeleteContact = _ => false;

		await vm.DeleteContactCommand.ExecuteAsync( null );

		Assert.AreEqual( 1, vm.FilteredContacts.Count );
		_contacts.Verify( s => s.DeleteContactAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task DeleteRefusedByTheDatabase_ShowsTheMessageAndKeepsTheContact()
	{
		var vm = await CreateAsync();
		_contacts.Setup( s => s.DeleteContactAsync( 10, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new EntityInUseException( "In gebruik." ) );

		await vm.DeleteContactCommand.ExecuteAsync( null );

		CollectionAssert.AreEqual( new [ ] { "In gebruik." }, _messages );
		Assert.AreEqual( 1, vm.FilteredContacts.Count );
	}

	[TestMethod]
	public async Task UnsavedSupplier_CannotGetContacts()
	{
		var vm = await CreateAsync();
		vm.SelectedItem = new SupplierModel { Id = 0, Name = "Nieuw" };

		vm.AddContactCommand.Execute( null );

		Assert.AreEqual( 0, vm.FilteredContacts.Count, "The database needs the supplier's id." );
	}

	// ---- Unsaved contact: ask before leaving (Herbert, KAN-299 test) ----

	[TestMethod]
	public async Task NewContact_SwitchSupplier_Discard_RemovesItAndSwitches()
	{
		var vm = await CreateAsync();
		vm.AddContactCommand.Execute( null );
		string? asked = null;
		vm.AskUnsavedContact = message => { asked = message; return UnsavedChoice.Discard; };

		vm.SelectedItem = Krikke;

		StringAssert.Contains( asked, Lang.SupplierContactNewName, "A contact without a name is called 'new contact'." );
		Assert.AreSame( Krikke, vm.SelectedItem );
		Assert.AreEqual( "Ron", vm.SelectedContact?.Name );
		Assert.IsFalse( vm.Contacts.Any( c => c.SupplierContactId == 0 ), "The new contact is gone." );
	}

	[TestMethod]
	public async Task NewContact_SwitchSupplier_Cancel_StaysOnTheContact()
	{
		var vm = await CreateAsync();
		vm.AddContactCommand.Execute( null );
		var contact = vm.SelectedContact!;
		contact.Name = "Matthias";
		vm.AskUnsavedContact = _ => UnsavedChoice.Cancel;

		vm.SelectedItem = Krikke;

		Assert.AreSame( Cornwall, vm.SelectedItem, "Back to the supplier of the contact." );
		Assert.AreSame( contact, vm.SelectedContact );
		Assert.IsTrue( vm.HasUnsavedContactChanges );
		Assert.AreEqual( "Matthias", contact.Name );
	}

	[TestMethod]
	public async Task NewContact_SwitchSupplier_Save_SavesAndThenSwitches()
	{
		var vm = await CreateAsync();
		vm.AddContactCommand.Execute( null );
		var contact = vm.SelectedContact!;
		contact.Name = "Matthias";
		vm.AskUnsavedContact = _ => UnsavedChoice.Save;

		vm.SelectedItem = Krikke;
		await WaitUntilAsync( () => ReferenceEquals( vm.SelectedItem, Krikke ) );

		Assert.AreEqual( 42, contact.SupplierContactId );
		Assert.AreEqual( "Ron", vm.SelectedContact?.Name );
		Assert.IsTrue( vm.Contacts.Contains( contact ), "Saved, so it stays with Cornwall." );
	}

	[TestMethod]
	public async Task NewContact_SaveFailsValidation_StaysOnTheSupplier()
	{
		var vm = await CreateAsync();
		var invalid = new ValidationResult();
		invalid.Errors.Add( "Naam is verplicht" );
		_validator.Setup( v => v.ValidateAsync( It.IsAny<SupplierContactModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( invalid );
		vm.AddContactCommand.Execute( null );
		vm.AskUnsavedContact = _ => UnsavedChoice.Save;

		vm.SelectedItem = Krikke;
		await WaitUntilAsync( () => _messages.Count == 1 );

		Assert.AreSame( Cornwall, vm.SelectedItem );
		Assert.IsTrue( vm.HasUnsavedContactChanges );
	}

	[TestMethod]
	public async Task EditedContact_LeavingTheScreen_Discard_PutsTheSavedValuesBack()
	{
		var vm = await CreateAsync();
		var contact = vm.SelectedContact!;
		contact.Mail = "nieuw@cornwall.co.uk";
		vm.AskUnsavedContact = _ => UnsavedChoice.Discard;

		var mayLeave = vm.ConfirmLeave( () => Assert.Fail( "Nothing to continue after a discard." ) );

		Assert.IsTrue( mayLeave );
		Assert.IsNull( contact.Mail, "The value from the database." );
		Assert.IsFalse( vm.HasUnsavedContactChanges );
	}

	[TestMethod]
	public async Task LeavingTheScreen_WithoutChanges_AsksNothing()
	{
		var vm = await CreateAsync();

		Assert.IsTrue( vm.ConfirmLeave( () => { } ) );
	}

	[TestMethod]
	public async Task NewContact_AddAnother_AsksFirst()
	{
		var vm = await CreateAsync();
		vm.AddContactCommand.Execute( null );
		var asked = 0;
		vm.AskUnsavedContact = _ => { asked++; return UnsavedChoice.Cancel; };

		vm.AddContactCommand.Execute( null );

		Assert.AreEqual( 1, asked );
		Assert.AreEqual( 1, vm.Contacts.Count( c => c.SupplierContactId == 0 ), "No second new contact." );
	}

	[TestMethod]
	public void Navigation_AsksTheScreenBeforeOpeningAnother()
	{
		var source = File.ReadAllText( Path.Combine( RepoRoot(), "Modelbouwer", "ViewModels", "NavigationViewModel.cs" ) );

		StringAssert.Contains( source, "DataContext: ILeaveGuard guard } && !guard.ConfirmLeave( () =>" );
		StringAssert.Contains( source, "if ( attempt == _navigationAttempt )", "A save that finishes late does not undo a later navigation (CodeRabbit, PR #65)." );
	}

	[TestMethod]
	public async Task WhileSaving_LeavingIsRefusedWithoutASecondSave()
	{
		// CodeRabbit, PR #65: a second "save" or a "discard" during the insert gave a double or a lost contact.
		var vm = await CreateAsync();
		var insert = new TaskCompletionSource<int>();
		_contacts.Setup( s => s.InsertNewContactAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).Returns( insert.Task );
		vm.AddContactCommand.Execute( null );
		var contact = vm.SelectedContact!;
		contact.Name = "Matthias";

		var save = vm.SaveContactCommand.ExecuteAsync( null );

		Assert.IsFalse( vm.AddContactCommand.CanExecute( null ) );
		Assert.IsFalse( vm.ConfirmLeave( () => Assert.Fail( "Must not continue." ) ), "Stay until the save is done; no question." );
		vm.SelectedItem = Krikke;
		Assert.AreSame( Cornwall, vm.SelectedItem );

		insert.SetResult( 42 );
		await save;

		Assert.AreEqual( 42, contact.SupplierContactId );
		_contacts.Verify( s => s.InsertNewContactAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Once );
		Assert.IsTrue( vm.Contacts.Contains( contact ) );
	}

	[TestMethod]
	public async Task EditDuringTheSave_StaysUnsaved()
	{
		// CodeRabbit, PR #65: an edit made while the update ran was marked as saved.
		var vm = await CreateAsync();
		var update = new TaskCompletionSource();
		_contacts.Setup( s => s.UpdateContactAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).Returns( update.Task );
		var contact = vm.SelectedContact!;
		contact.Mail = "eerste@cornwall.co.uk";

		var save = vm.SaveContactCommand.ExecuteAsync( null );
		contact.Mail = "tweede@cornwall.co.uk";
		update.SetResult();
		await save;

		Assert.IsTrue( vm.HasUnsavedContactChanges, "The second address is not in the database yet." );

		vm.AskUnsavedContact = _ => UnsavedChoice.Discard;
		Assert.IsTrue( vm.ConfirmLeave( () => { } ) );
		Assert.AreEqual( "eerste@cornwall.co.uk", contact.Mail, "Discard goes back to what was saved." );
	}

	[TestMethod]
	public void UnsavedQuestion_ButtonsFollowTheLanguageOfTheSettings()
	{
		// Herbert, KAN-299 test: MessageBox showed Yes/No/Cancel in the language of Windows.
		Exception? error = null;
		var thread = new Thread( () =>
		{
			try
			{
				_ = System.IO.Packaging.PackUriHelper.UriSchemePack;
				var window = new Modelbouwer.Views.UnsavedChangesWindow( "test" );
				var buttons = FindButtons( window ).Select( b => b.Content as string ).ToArray();
				CollectionAssert.AreEqual( new [ ] { Lang.UnsavedChoiceSave, Lang.UnsavedChoiceDiscard, Lang.UnsavedChoiceCancel }, buttons );
				window.Close();
			}
			catch ( Exception ex ) { error = ex; }
		} );
		thread.SetApartmentState( ApartmentState.STA );
		thread.Start();
		thread.Join();
		if ( error != null )
			System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture( error ).Throw();

		var source = File.ReadAllText( Path.Combine( RepoRoot(), "Modelbouwer", "Helpers", "LeaveGuard.cs" ) );
		Assert.IsFalse( source.Contains( "MessageBox.Show", StringComparison.Ordinal ), "No MessageBox: its buttons are in the language of Windows." );
	}

	private static IEnumerable<System.Windows.Controls.Button> FindButtons( System.Windows.DependencyObject parent )
	{
		foreach ( var child in System.Windows.LogicalTreeHelper.GetChildren( parent ).OfType<System.Windows.DependencyObject>() )
		{
			if ( child is System.Windows.Controls.Button button )
				yield return button;
			foreach ( var nested in FindButtons( child ) )
				yield return nested;
		}
	}

	private static string RepoRoot()
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
			directory = Directory.GetParent( directory )?.FullName;
		return directory ?? throw new DirectoryNotFoundException();
	}

	// ---- Validator ----

	[TestMethod]
	public async Task Validator_SameNameAtAnotherSupplier_IsAllowed()
	{
		var service = new Mock<IContactService>();
		service.Setup( s => s.NameExistsForSupplierAsync( 3, "Algemeen", 0, It.IsAny<CancellationToken>() ) ).ReturnsAsync( false );

		var result = await new ContactValidator( service.Object ).ValidateAsync( new SupplierContactModel { SupplierId = 3, Name = "Algemeen", ContactTypeId = 1 }, CancellationToken.None );

		Assert.IsTrue( result.IsValid );
	}

	[TestMethod]
	public async Task Validator_ChecksDuplicatesWithinTheSupplierExcludingItself()
	{
		var service = new Mock<IContactService>();
		service.Setup( s => s.NameExistsForSupplierAsync( 1, "Ron", 10, It.IsAny<CancellationToken>() ) ).ReturnsAsync( true );

		var result = await new ContactValidator( service.Object ).ValidateAsync( new SupplierContactModel { SupplierContactId = 10, SupplierId = 1, Name = "Ron", ContactTypeId = 1 }, CancellationToken.None );

		CollectionAssert.Contains( result.Errors, Lang.ExportValidationContactNameExists );
	}

	[TestMethod]
	public async Task Validator_RequiresAFunction()
	{
		var result = await new ContactValidator( new Mock<IContactService>().Object ).ValidateAsync( new SupplierContactModel { SupplierId = 1, Name = "Ron", ContactTypeId = 0 }, CancellationToken.None );

		CollectionAssert.Contains( result.Errors, Lang.ContactValidationFunctionRequired );
	}

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 2 ) );
		while ( !condition() )
		{
			if ( timeout.IsCancellationRequested )
				Assert.Fail( "Condition was not met before timeout." );
			await Task.Delay( 10 );
		}
	}
}
