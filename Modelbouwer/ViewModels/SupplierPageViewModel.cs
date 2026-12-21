using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public partial class SupplierPageViewModel : EntityPageViewModel<SupplierModel>
{
	private readonly ISupplierService _dataService;
	private readonly ICountryService _countryService;
	private readonly ICurrencyService _currencyService;
	private readonly IContactService _contactService;
	private readonly IContactTypeService _contactTypeService;
	private readonly IStockOrderService _stockOrderService;

	private int? _lastSelectedSupplierId;

	// Constructor
	public SupplierPageViewModel
		(
			ISupplierService dataService,
			ICountryService countryService,
			ICurrencyService currencyService,
			IContactService contactService,
			IContactTypeService contactTypeService,
			IStockOrderService stockOrderService,
			IEntityValidator<SupplierModel> validator, IWhereUsedService? whereUsedService = null,
			IEntityValidator<SupplierContactModel>? contactValidator = null ) : base( validator, whereUsedService )
	{
		_contactValidator = contactValidator;
		_stockOrderService = stockOrderService;
		_dataService = dataService;
		_countryService = countryService;
		_currencyService = currencyService;
		_contactService = contactService ?? throw new ArgumentNullException( nameof( contactService ) );
		_contactTypeService = contactTypeService ?? throw new ArgumentNullException( nameof( contactTypeService ) );

		ObserveBackgroundTask( LoadComboBoxesContentAsync() );
		ObserveBackgroundTask( LoadContactsAndFunctionsAsync() );
		ObserveBackgroundTask( ReloadAsync() );
	}

	#region Collections & Selected Items
	public ObservableCollection<CountryModel> SupplierCountry { get; } = [ ];
	public ObservableCollection<CurrencyModel> SupplierCurrency { get; } = [ ];
	public ObservableCollection<ContactTypeModel> SupplierContactFunctions { get; } = [ ];
	public ObservableCollection<SupplierContactModel> Contacts { get; } = [ ];
	public ObservableCollection<SupplierContactModel> FilteredContacts { get; } = [ ];

	private CountryModel? _selectedCountry;
	public CountryModel? SelectedCountry
	{
		get => _selectedCountry;
		set
		{
			if ( SetProperty( ref _selectedCountry, value ) && SelectedItem != null && value != null )
			{
				SelectedItem.CountryId = value.CountryId;
			}
		}
	}

	private CurrencyModel? _selectedCurrency;
	public CurrencyModel? SelectedCurrency
	{
		get => _selectedCurrency;
		set
		{
			if ( SetProperty( ref _selectedCurrency, value ) && SelectedItem != null && value != null )
			{
				SelectedItem.CurrencyId = value.CurrencyId;
				SelectedItem.Currency = value.CurrencyCode;
			}
		}
	}

	private SupplierContactModel? _selectedContact;
	public SupplierContactModel? SelectedContact
	{
		get => _selectedContact;
		set
		{
			if ( ReferenceEquals( _selectedContact, value ) )
				return;

			// Leaving a contact with unsaved changes: ask first (KAN-299).
#pragma warning disable CA2011 // The action runs later, after a save; not a recursion
			if ( !_suppressContactQuestion && !ConfirmLeaveContact( () => SelectedContact = value ) )
#pragma warning restore CA2011
			{
				// Stay: let the contacts grid select the old row again.
				RunOnUi( () => OnPropertyChanged( nameof( SelectedContact ) ) );
				return;
			}

			var oldValue = _selectedContact;
			SetProperty( ref _selectedContact, value );

			if ( oldValue != null )
				oldValue.PropertyChanged -= SelectedContact_PropertyChanged;

			if ( value != null )
			{
				// Zet de combobox SelectedContactFunction automatisch
				SelectedContactFunction = SupplierContactFunctions.FirstOrDefault( ct => ct.ContactTypeId == value.ContactTypeId );
				TakeSnapshot( value );
				value.PropertyChanged += SelectedContact_PropertyChanged;
			}

			RaiseContactState();
		}
	}

	/// <summary>The selected contact is new or has edits that are not saved yet (KAN-299).</summary>
	public bool HasUnsavedContactChanges => SelectedContact is { } contact && IsUnsaved( contact );

	/// <summary>Contacts with saved values in the database and edits on screen.</summary>
	private readonly HashSet<SupplierContactModel> _editedContacts = [];

	/// <summary>The values of a contact as last loaded or saved, to put back when its edits are discarded.</summary>
	private readonly Dictionary<SupplierContactModel, (string? Name, string? Mail, string? Phone, int ContactTypeId)> _contactSnapshots = [];

	/// <summary>True while the view model itself changes the selection, so that does not ask about unsaved changes.</summary>
	private bool _suppressContactQuestion;

	private static bool IsNew( SupplierContactModel contact ) => contact.SupplierContactId == 0;

	private bool IsUnsaved( SupplierContactModel contact ) => IsNew( contact ) || _editedContacts.Contains( contact );

	private void TakeSnapshot( SupplierContactModel contact )
	{
		if ( !IsUnsaved( contact ) )
			_contactSnapshots [ contact ] = (contact.Name, contact.Mail, contact.Phone, contact.ContactTypeId);
	}

	private void SelectedContact_PropertyChanged( object? sender, System.ComponentModel.PropertyChangedEventArgs e )
	{
		// Display helpers change without an edit.
		if ( sender is not SupplierContactModel contact ||
			e.PropertyName is nameof( SupplierContactModel.ContactTypeName ) or nameof( SupplierContactModel.ContactTypeList ) or nameof( SupplierContactModel.SupplierContactId ) )
			return;

		if ( !IsNew( contact ) && _editedContacts.Add( contact ) )
			RaiseContactState();
	}

	private void RaiseContactState()
	{
		OnPropertyChanged( nameof( HasUnsavedContactChanges ) );
		NotifyContactCommandsCanExecuteChanged();
	}

	/// <summary>Asks what to do with unsaved contact changes. Replaced in tests.</summary>
	internal Func<string, UnsavedChoice> AskUnsavedContact { get; set; } = UnsavedChangesDialog.Ask;

	/// <summary>
	/// True when the selected contact has no unsaved changes, or the user discarded them. False means stay; when the
	/// user chose to save, the contact is saved and <paramref name="continueLeaving"/> runs after a successful save.
	/// </summary>
	private bool ConfirmLeaveContact( Action continueLeaving )
	{
		var contact = _selectedContact;
		if ( contact == null || !IsUnsaved( contact ) )
			return true;

		// A save is running: stay until it is done. Asking now could discard a contact that is being inserted, or
		// start a second insert of the same contact (CodeRabbit, PR #65).
		if ( IsSavingContact )
			return false;

		var name = string.IsNullOrWhiteSpace( contact.Name ) ? Lang.SupplierContactNewName : contact.Name;
		switch ( AskUnsavedContact( string.Format( CultureInfo.CurrentCulture, Lang.SupplierContactUnsavedQuestion, name ) ) )
		{
			case UnsavedChoice.Discard:
				DiscardContactChanges( contact );
				return true;

			case UnsavedChoice.Save:
				ObserveBackgroundTask( SaveThenContinueAsync( contact, continueLeaving ) );
				return false;

			default:
				return false;
		}
	}

	private async Task SaveThenContinueAsync( SupplierContactModel contact, Action continueLeaving )
	{
		// Let the caller first finish "stay here" (for example going back to the old supplier), then save and leave.
		await Task.Yield();

		if ( await SaveContactCoreAsync( contact, CancellationToken.None ) )
			RunOnUi( continueLeaving );
	}

	/// <summary>A new contact leaves the list; an existing contact gets its saved values back.</summary>
	private void DiscardContactChanges( SupplierContactModel contact )
	{
		if ( IsNew( contact ) )
		{
			RemoveContactFromLists( contact );
		}
		else if ( _contactSnapshots.TryGetValue( contact, out var saved ) )
		{
			contact.Name = saved.Name;
			contact.Mail = saved.Mail;
			contact.Phone = saved.Phone;
			contact.ContactTypeId = saved.ContactTypeId;
			contact.RefreshContactTypeName();
			if ( ReferenceEquals( contact, _selectedContact ) )
				SelectedContactFunction = SupplierContactFunctions.FirstOrDefault( ct => ct.ContactTypeId == saved.ContactTypeId );
		}

		_editedContacts.Remove( contact );
		RaiseContactState();
	}

	/// <summary>
	/// Takes a contact out of the lists. The grid drops its selection when the row goes; that is not the user leaving
	/// a contact, so it asks nothing. Another contact of the supplier is selected.
	/// </summary>
	private void RemoveContactFromLists( SupplierContactModel contact )
	{
		var previous = _suppressContactQuestion;
		_suppressContactQuestion = true;
		try
		{
			_editedContacts.Remove( contact );
			_contactSnapshots.Remove( contact );
			Contacts.Remove( contact );
			FilteredContacts.Remove( contact );
			if ( ReferenceEquals( _selectedContact, contact ) || _selectedContact == null )
				SelectedContact = FilteredContacts.FirstOrDefault();
		}
		finally
		{
			_suppressContactQuestion = previous;
		}

		RaiseContactCounters();
	}

	/// <summary>Runs after the current UI work (selection changes) when there is a UI; directly in tests.</summary>
	private static void RunOnUi( Action action )
	{
		var dispatcher = Application.Current?.Dispatcher;
		if ( dispatcher == null )
			action();
		else
			dispatcher.BeginInvoke( action );
	}

	/// <summary>Asked by the navigation before another screen opens. First the contact person, then the supplier itself (KAN-299, KAN-315).</summary>
	public override bool ConfirmLeave( Action continueLeaving ) =>
		ConfirmLeaveContact( continueLeaving ) && base.ConfirmLeave( continueLeaving );

	private ContactTypeModel? _selectedContactFunction;
	public ContactTypeModel? SelectedContactFunction
	{
		get => _selectedContactFunction;
		set
		{
			if ( SetProperty( ref _selectedContactFunction, value ) && SelectedContact != null && value != null )
			{
				SelectedContact.ContactTypeId = value.ContactTypeId;
			}
		}
	}
	#endregion

	#region Load Methods
	private async Task LoadComboBoxesContentAsync()
	{
		SupplierCountry.Clear();
		SupplierCurrency.Clear();

		var countriesTask = _countryService.GetAllCountriesAsync();
		var currenciesTask = _currencyService.GetAllCurrenciesAsync();

		await Task.WhenAll( countriesTask, currenciesTask );

		var countries = await countriesTask;
		foreach ( var country in countries )
		{
			SupplierCountry.Add( country );
		}

		var currencies = await currenciesTask;
		foreach ( var currency in currencies )
		{
			SupplierCurrency.Add( currency );
		}

		FillCurrencies();
	}

	/// <summary>The currency code of every supplier, for the Valuta list column and the export (PR #85 review).</summary>
	internal void FillCurrencies()
	{
		foreach ( var supplier in Suppliers.ToList() )
			supplier.Currency = SupplierCurrency.FirstOrDefault( c => c.CurrencyId == supplier.CurrencyId )?.CurrencyCode;
	}

	/// <summary>The currency code is looked up, not entered: no unsaved change.</summary>
	protected override bool IsDisplayOnly( string? propertyName ) => propertyName == nameof( SupplierModel.Currency );

	private async Task LoadContactsAndFunctionsAsync()
	{
		var contactTypesTask = _contactTypeService.GetAllContactTypesAsync();
		var contactsTask = _contactService.GetAllContactsAsync();

		await Task.WhenAll( contactTypesTask, contactsTask );

		var types = await contactTypesTask;
		SupplierContactFunctions.Clear();
		foreach ( var t in types )
			SupplierContactFunctions.Add( t );

		var allContacts = await contactsTask;
		Contacts.Clear();
		foreach ( var c in allContacts )
			Contacts.Add( c );

		// Koppel ContactType lookup
		foreach ( var contact in Contacts )
		{
			contact.ContactTypeList = SupplierContactFunctions;
			contact.RefreshContactTypeName();
		}

		// Update filtered view
		UpdateFilteredContacts();
	}
	#endregion

	#region SelectedSupplier + Filter
	//public SupplierModel? SelectedSupplier => SelectedItem;

	private void UpdateFilteredContacts()
	{
		// Clearing the list makes the grid drop its selection; that is not the user leaving a contact.
		var previous = _suppressContactQuestion;
		_suppressContactQuestion = true;
		try
		{
			FillFilteredContacts();
		}
		finally
		{
			_suppressContactQuestion = previous;
		}
	}

	private void FillFilteredContacts()
	{
		FilteredContacts.Clear();

		if ( SelectedItem == null )
		{
			SelectContactWithoutQuestion( null );
			RaiseContactCounters();
			return;
		}

		foreach ( var c in Contacts.Where( c => c.SupplierId == SelectedItem.Id ) )
			FilteredContacts.Add( c );

		// The selected contact always belongs to the shown supplier, so Delete never hits another supplier's contact (KAN-299).
		if ( SelectedContact == null || !FilteredContacts.Contains( SelectedContact ) )
			SelectContactWithoutQuestion( FilteredContacts.FirstOrDefault() );

		RaiseContactCounters();
	}

	/// <summary>Changes the selected contact without asking about unsaved changes (already asked, or nothing to ask).</summary>
	private void SelectContactWithoutQuestion( SupplierContactModel? contact )
	{
		var previous = _suppressContactQuestion;
		_suppressContactQuestion = true;
		try
		{
			SelectedContact = contact;
		}
		finally
		{
			_suppressContactQuestion = previous;
		}
	}

	private void RaiseContactCounters()
	{
		OnPropertyChanged( nameof( TotalContactCount ) );
	}

	public int TotalContactCount => FilteredContacts.Count;
	#endregion

	#region CRUD Contacts
	private IRelayCommand? _addContactCommand;
	public IRelayCommand AddContactCommand => _addContactCommand ??= new RelayCommand( AddContact, () => !IsSavingContact );

	private IAsyncRelayCommand? _deleteContactCommand;
	public IAsyncRelayCommand DeleteContactCommand => _deleteContactCommand ??= new AsyncRelayCommand( DeleteContactAsync, () => SelectedContact != null && !IsSavingContact );

	private IAsyncRelayCommand? _saveContactCommand;
	public IAsyncRelayCommand SaveContactCommand => _saveContactCommand ??= new AsyncRelayCommand( SaveContactAsync, () => SelectedContact != null && HasUnsavedContactChanges && !IsSavingContact );

	private readonly IEntityValidator<SupplierContactModel>? _contactValidator;

	private bool IsSavingContact
	{
		get;
		set
		{
			field = value;
			NotifyContactCommandsCanExecuteChanged();
		}
	}

	/// <summary>Asks to delete a contact; true means yes. Replaced in tests.</summary>
	internal Func<string, bool> ConfirmDeleteContact { get; set; } = name => AppMessageBox.Show(
		$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{name}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
		Lang.toolbarButtonActionDeleteMessageButtonText,
		MessageBoxButton.YesNo,
		MessageBoxImage.Warning ) == MessageBoxResult.Yes;

	/// <summary>Shows a validation or delete message. Replaced in tests.</summary>
	internal Action<string> ShowContactMessage { get; set; } = message => AppMessageBox.Show(
		message, Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Warning );

	private void NotifyContactCommandsCanExecuteChanged()
	{
		_addContactCommand?.NotifyCanExecuteChanged();
		_deleteContactCommand?.NotifyCanExecuteChanged();
		_saveContactCommand?.NotifyCanExecuteChanged();
	}

	#region Relay command for going to the supplier website
	[RelayCommand( CanExecute = nameof( CanOpenWebsite ) )]
	private void OpenWebsite()
	{
		if ( string.IsNullOrWhiteSpace( SelectedItem?.Url ) )
			return;

		ProcessStartInfo startInfo = new()
		{
			FileName = SelectedItem.Url,
			UseShellExecute = true
		};

		Process.Start( startInfo );
	}

	private bool CanOpenWebsite()
	{
		return !string.IsNullOrWhiteSpace( SelectedItem?.Url );
	}
	#endregion


	private void AddContact()
	{
		// A contact belongs to a saved supplier: the database needs the supplier's id (KAN-299).
		if ( SelectedItem is not { Id: > 0 } )
			return;

		// The contact on screen has unsaved changes: ask first; after a save the add continues.
		if ( !_suppressContactQuestion && !ConfirmLeaveContact( AddContact ) )
			return;

		var newContact = new SupplierContactModel
		{
			SupplierContactId = 0,
			SupplierId = SelectedItem.Id,
			Name = string.Empty,
			ContactTypeId = SupplierContactFunctions.FirstOrDefault()?.ContactTypeId ?? 0,
			ContactTypeList = SupplierContactFunctions
		};
		Contacts.Add( newContact );
		FilteredContacts.Add( newContact );

		SelectContactWithoutQuestion( newContact );

		RaiseContactCounters();
	}

	/// <summary>
	/// Deletes the selected contact from the database after confirmation (KAN-299). A new contact that was never
	/// saved only leaves the list.
	/// </summary>
	private async Task DeleteContactAsync( CancellationToken cancellationToken )
	{
		var contact = SelectedContact;
		if ( contact == null )
			return;

		if ( contact.SupplierContactId > 0 )
		{
			if ( !ConfirmDeleteContact( contact.Name ?? string.Empty ) )
				return;

			IsSavingContact = true;
			try
			{
				await _contactService.DeleteContactAsync( contact.SupplierContactId, cancellationToken );
			}
			catch ( EntityInUseException ex )
			{
				ShowContactMessage( ex.Message );
				return;
			}
			finally
			{
				IsSavingContact = false;
			}
		}

		RemoveContactFromLists( contact );
	}

	/// <summary>Validates and saves the selected contact: insert for a new one, update for an existing one (KAN-299).</summary>
	private async Task SaveContactAsync( CancellationToken cancellationToken )
	{
		if ( SelectedContact is { } contact )
			await SaveContactCoreAsync( contact, cancellationToken );
	}

	/// <summary>Saves a contact; false when validation stopped it (the errors are shown).</summary>
	private async Task<bool> SaveContactCoreAsync( SupplierContactModel contact, CancellationToken cancellationToken )
	{
		IsSavingContact = true;
		try
		{
			if ( _contactValidator != null )
			{
				var validation = await _contactValidator.ValidateAsync( contact, cancellationToken );
				if ( !validation.IsValid )
				{
					ShowContactMessage( string.Join( "\n", validation.Errors ) );
					return false;
				}
			}

			// The values that go to the database. The fields stay editable while the save runs, so afterwards the
			// contact only counts as saved when it still has these values (CodeRabbit, PR #65).
			var sent = (contact.Name, contact.Mail, contact.Phone, contact.ContactTypeId);
			var parameters = CreateContactParameters( contact );
			if ( IsNew( contact ) )
				contact.SupplierContactId = await _contactService.InsertNewContactAsync( parameters, cancellationToken );
			else
				await _contactService.UpdateContactAsync( parameters, cancellationToken );

			contact.RefreshContactTypeName();
			_contactSnapshots [ contact ] = sent;
			if ( (contact.Name, contact.Mail, contact.Phone, contact.ContactTypeId) == sent )
				_editedContacts.Remove( contact );
			else
				_editedContacts.Add( contact );

			RaiseContactState();
			return true;
		}
		finally
		{
			IsSavingContact = false;
		}
	}

	internal static Dictionary<string, object?> CreateContactParameters( SupplierContactModel contact ) => new()
	{
		{ $"@{DBNames.SupplierContactFieldNameId}", contact.SupplierContactId },
		{ $"@{DBNames.SupplierContactFieldNameSupplierId}", contact.SupplierId },
		{ $"@{DBNames.SupplierContactFieldNameTypeId}", contact.ContactTypeId == 0 ? null : contact.ContactTypeId },
		{ $"@{DBNames.SupplierContactFieldNameName}", contact.Name?.Trim() },
		{ $"@{DBNames.SupplierContactFieldNameMail}", string.IsNullOrWhiteSpace( contact.Mail ) ? null : contact.Mail.Trim() },
		{ $"@{DBNames.SupplierContactFieldNamePhone}", string.IsNullOrWhiteSpace( contact.Phone ) ? null : contact.Phone.Trim() }
	};
	#endregion


	// Commands
	public IRelayCommand AddSupplierCommand => AddCommand;
	public IAsyncRelayCommand SaveSupplierCommand => SaveCommand;
	public IRelayCommand DeleteSupplierCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );


	private IRelayCommand? _clearSearchCommand;


	// Override SelectedItem changed om DefaultSupplier te zetten
	protected override void OnSelectedItemChanged( SupplierModel? oldValue, SupplierModel? newValue )
	{
		// Switching supplier while a contact of the old one has unsaved changes: ask first (KAN-299). The grid has
		// already moved, so "stay" (or "save", which continues after the save) goes back to the old supplier below.
		var pendingContact = _selectedContact;
		var stay = !_suppressContactQuestion && oldValue != null && pendingContact?.SupplierId == oldValue.Id &&
			!ConfirmLeaveContact( () => SelectedItem = newValue );

		base.OnSelectedItemChanged( oldValue, newValue );

		SelectedCurrency = SupplierCurrency.FirstOrDefault( c => c.CurrencyId == newValue?.CurrencyId );

		SelectedCountry = SupplierCountry.FirstOrDefault( c => c.CountryId == newValue?.CountryId );

		UpdateFilteredContacts();
		ObserveBackgroundTask( LoadOrderHistoryAsync( newValue ) );

		OpenWebsiteCommand.NotifyCanExecuteChanged();

		if ( stay )
		{
			RunOnUi( () =>
			{
				SelectedItem = oldValue;
				SelectContactWithoutQuestion( pendingContact );
			} );
		}
	}

	#region Order history tab (KAN-81)
	private int _orderHistoryVersion;
	private int _orderLinesVersion;

	/// <summary>Orders of the selected supplier, newest first.</summary>
	public ObservableCollection<StockOrderModel> SupplierOrders { get; } = [ ];
	public ObservableCollection<StockOrderLineModel> SupplierOrderLines { get; } = [ ];
	[ObservableProperty] private StockOrderModel? _selectedSupplierOrder;
	[ObservableProperty] private bool _hasSupplierOrders;
	[ObservableProperty] private int _supplierOrderCount;
	[ObservableProperty] private double _supplierOrdersTotal;

	partial void OnSelectedSupplierOrderChanged( StockOrderModel? value ) => ObserveBackgroundTask( LoadOrderLinesAsync( value ) );

	private async Task LoadOrderHistoryAsync( SupplierModel? supplier )
	{
		int version = ++_orderHistoryVersion;

		// The previous supplier's orders must not be shown as this supplier's while they load.
		SupplierOrders.Clear();
		SelectedSupplierOrder = null;
		HasSupplierOrders = false;
		SupplierOrderCount = 0;
		SupplierOrdersTotal = 0d;

		if ( supplier == null || supplier.Id <= 0 )
			return;

		var orders = await _stockOrderService.GetAllOrdersAsync();
		if ( version != _orderHistoryVersion )
			return;

		// The order list already comes newest first.
		foreach ( var order in orders.Where( order => order.SupplierId == supplier.Id ) )
			SupplierOrders.Add( order );

		HasSupplierOrders = SupplierOrders.Count > 0;
		SupplierOrderCount = SupplierOrders.Count;
		SupplierOrdersTotal = Math.Round( SupplierOrders.Sum( order => order.GrandTotal ), 2, MidpointRounding.AwayFromZero );
		SelectedSupplierOrder = SupplierOrders.FirstOrDefault();
	}

	private async Task LoadOrderLinesAsync( StockOrderModel? order )
	{
		int version = ++_orderLinesVersion;
		SupplierOrderLines.Clear();
		if ( order == null )
			return;

		var lines = await _stockOrderService.GetOrderLinesAsync( order.Id );
		if ( version != _orderLinesVersion )
			return;

		foreach ( var line in lines )
			SupplierOrderLines.Add( line );
	}
	#endregion


	// Properties voor UI binding
	public ObservableCollection<SupplierModel> Suppliers => Items;
	public int TotalSupplierCount => TotalItemCount;
	public int VisibleSupplierCount
	{
		get => base.VisibleItemCount;
		set => base.VisibleItemCount = value;
	}

	// Filtering
	public bool FilterSupplier( object obj )
	{
		if ( obj is not SupplierModel Supplier )
			return false;

		if ( string.IsNullOrWhiteSpace( SearchText ) )
			return true;

		return Supplier.Name?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<SupplierModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllSuppliersAsync( cancellationToken );
	protected override Task<int> InsertAsync( SupplierModel item, CancellationToken cancellationToken ) => _dataService.InsertNewSupplierAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( SupplierModel item, CancellationToken cancellationToken )
	{
		if ( SelectedItem == null )
			return Task.CompletedTask;

		_lastSelectedSupplierId = SelectedItem.Id;

		return _dataService.UpdateSupplierAsync( CreateParameters( SelectedItem ), cancellationToken );
	}
	protected override async Task DeleteAsync( SupplierModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		var result = AppMessageBox.Show(
			$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.Name}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
			$"{Lang.toolbarButtonActionDeleteMessageButtonText}",
			MessageBoxButton.YesNo,
			MessageBoxImage.Warning
		);

		if ( result != MessageBoxResult.Yes )
			return;
		try
		{
			await _dataService.DeleteSupplierAsync( item.Id, cancellationToken );
		}
		catch ( EntityInUseException ex )
		{
			AppMessageBox.Show(
				ex.Message,
				Lang.generalMessageboxWarningTitle,
				MessageBoxButton.OK,
				MessageBoxImage.Information
			);
		}
	}

	protected override int GetId( SupplierModel item ) => item.Id;

	protected override MasterDataKind? NavigationKind => MasterDataKind.Supplier;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( SupplierModel item ) => item.Name ?? string.Empty;
	protected override void SetId( SupplierModel item, int id ) => item.Id = id;

	protected override SupplierModel CreateNewItem() => new()
	{
		Id = 0,
		Name = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();
		FillCurrencies();

		foreach ( var supplier in Suppliers )
		{
			supplier.CountryList = SupplierCountry;
		}

		OnPropertyChanged( nameof( TotalSupplierCount ) );
		OnPropertyChanged( nameof( TotalContactCount ) );

		if ( _lastSelectedSupplierId.HasValue )
		{
			var match = Suppliers.FirstOrDefault( p => p.Id == _lastSelectedSupplierId.Value );

			if ( match != null )
			{
				SelectedItem = match;
				return;
			}

			_lastSelectedSupplierId = null;
		}

		// Default Supplier selection (Highest Id)
		SelectSupplierWithHighestId();
	}

	private void SelectSupplierWithHighestId()
	{
		if ( Suppliers.Count == 0 )
		{
			SelectedItem = null;
			return;
		}

		SelectedItem = Suppliers
			.OrderByDescending( p => p.Id )
			.First();
	}

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( SupplierModel c ) => new()
	{
		{ $"@{DBNames.SupplierFieldNameId}", c.Id },
		{ $"@{DBNames.SupplierFieldNameCode}", c.Code },
		{ $"@{DBNames.SupplierFieldNameName}", c.Name?.Trim() },
		{ $"@{DBNames.SupplierFieldNameAddress1}", c.Address1 },
		{ $"@{DBNames.SupplierFieldNameAddress2}", c.Address2 },
		{ $"@{DBNames.SupplierFieldNameZip}", c.Zip },
		{ $"@{DBNames.SupplierFieldNameCity}", c.City },
		{ $"@{DBNames.SupplierFieldNameUrl}", c.Url },
		{ $"@{DBNames.SupplierFieldNameShippingCosts}", c.ShippingCosts },
		{ $"@{DBNames.SupplierFieldNameMinShippingCosts}", c.MinShippingCosts },
		{ $"@{DBNames.SupplierFieldNameOrderCosts}", c.OrderCosts },
		{ $"@{DBNames.SupplierFieldNameMinOrderCosts}", c.MinOrderCosts },
		{ $"@{DBNames.SupplierFieldNameCurrencyId}", c.CurrencyId == 0 ? null : c.CurrencyId },
		{ $"@{DBNames.SupplierFieldNameCountryId}", c.CountryId == 0 ? null : c.CountryId },
		{ $"@{DBNames.SupplierFieldNameGeneralEmail}", c.Mail },
		{ $"@{DBNames.SupplierFieldNameGeneralPhone}", c.Phone },
		{ $"@{DBNames.SupplierFieldNameMemo}", c.Memo }
	};

	// Contact management methods


}