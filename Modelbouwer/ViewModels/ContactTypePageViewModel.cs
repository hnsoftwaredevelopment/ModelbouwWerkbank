using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public partial class ContactTypePageViewModel : EntityPageViewModel<ContactTypeModel>
{
	private readonly IContactTypeService _dataService;

	// SelectedContactType als type-safe alias
	public ContactTypeModel? SelectedContactType
	{
		get => SelectedItem;
		set => SelectedItem = value;
	}

	// Commands
	public IRelayCommand AddContactTypeCommand => AddCommand;
	public IAsyncRelayCommand SaveContactTypeCommand => SaveCommand;
	public IRelayCommand DeleteContactTypeCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );

	private IRelayCommand? _clearSearchCommand;

	// Constructor
	public ContactTypePageViewModel(
		IContactTypeService dataService,
		IEntityValidator<ContactTypeModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_dataService = dataService;

		ObserveBackgroundTask( ReloadAsync() );
	}

	// Override SelectedItem changed om DefaultContactType te zetten
	protected override void OnSelectedItemChanged( ContactTypeModel? oldValue, ContactTypeModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		if ( newValue == null )
			return;

		OnPropertyChanged( nameof( SelectedContactType ) );
		OnPropertyChanged( nameof( SelectedContactType.ContactTypeName ) );
		OnPropertyChanged( nameof( SelectedContactType.ContactTypeId ) );
	}

	// Properties voor UI binding
	public ObservableCollection<ContactTypeModel> ContactTypes => Items;
	public int TotalContactTypeCount => TotalItemCount;
	public int VisibleContactTypeCount
	{
		get => base.VisibleItemCount;
		set => base.VisibleItemCount = value;
	}

	// Filtering
	public bool FilterContactType( object obj )
	{
		if ( obj is not ContactTypeModel contacttype )
			return false;

		// A new function being typed in the list stays visible, whatever the search (KAN-384)
		if ( string.IsNullOrWhiteSpace( SearchText ) || contacttype.ContactTypeId == 0 )
			return true;

		return contacttype.ContactTypeName?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<ContactTypeModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllContactTypesAsync( cancellationToken );
	protected override Task<int> InsertAsync( ContactTypeModel item, CancellationToken cancellationToken ) => _dataService.InsertNewContactTypeAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( ContactTypeModel item, CancellationToken cancellationToken ) => _dataService.UpdateContactTypeAsync( CreateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( ContactTypeModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		var result = AppMessageBox.Show(
			$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.ContactTypeName}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
			$"{Lang.toolbarButtonActionDeleteMessageButtonText}",
			MessageBoxButton.YesNo,
			MessageBoxImage.Warning
		);

		if ( result != MessageBoxResult.Yes )
			return;
		try
		{
			await _dataService.DeleteContactTypeAsync( item.ContactTypeId, cancellationToken );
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

	protected override int GetId( ContactTypeModel item ) => item.ContactTypeId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.ContactType;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( ContactTypeModel item ) => item.ContactTypeName ?? string.Empty;

	// KAN-384: a function (contact type) is only a name; added and renamed in the list
	protected override bool UsesInlineEdit => true;
	/// <summary>The duplicate found when adding is shown again when the search hides it (CodeRabbit, PR #93).</summary>
	protected override bool IsShownBySearch( ContactTypeModel item ) => FilterContactType( item );
	protected override string? GetInlineName( ContactTypeModel item ) => item.ContactTypeName;
	protected override void SetInlineName( ContactTypeModel item, string? name ) => item.ContactTypeName = name ?? string.Empty;
	protected override void SetId( ContactTypeModel item, int id ) => item.ContactTypeId = id;

	protected override ContactTypeModel CreateNewItem() => new()
	{
		ContactTypeId = 0,
		ContactTypeName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();
		OnPropertyChanged( nameof( TotalContactTypeCount ) );
	}

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( ContactTypeModel c ) => new()
	{
		{ $"@{DBNames.ContactTypeFieldNameId}", c.ContactTypeId },
		{ $"@{DBNames.ContactTypeFieldNameName}", c.ContactTypeName?.Trim() }
	};
}