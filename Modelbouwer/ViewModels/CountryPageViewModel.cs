using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public partial class CountryPageViewModel : EntityPageViewModel<CountryModel>
{
	private readonly ICountryService _countryService;
	private readonly ICurrencyService _currencyService;

	// Collections
	public ObservableCollection<CurrencyModel> Currencies { get; } = new();

	// SelectedCountry als type-safe alias
	public CountryModel? SelectedCountry
	{
		get => SelectedItem;
		set => SelectedItem = value;
	}

	// Commands
	public IRelayCommand AddCountryCommand => AddCommand;
	public IAsyncRelayCommand SaveCountryCommand => SaveCommand;
	public IRelayCommand DeleteCountryCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );

	private IRelayCommand? _clearSearchCommand;

	// Constructor
	public CountryPageViewModel(
		ICountryService countryService,
		ICurrencyService currencyService,
		IEntityValidator<CountryModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_countryService = countryService;
		_currencyService = currencyService;

		ObserveBackgroundTask( InitializeAsync() );
	}

	private async Task InitializeAsync()
	{
		await LoadCurrenciesAsync();
		await ReloadAsync();
	}

	// Override SelectedItem changed om DefaultCurrency te zetten
	protected override void OnSelectedItemChanged( CountryModel? oldValue, CountryModel? newValue )
	{
		// The stored currency is linked before the base class starts watching the country: that is not a change by
		// the user, so it must not show "changes not saved" when the screen opens (KAN-148).
		var storedCurrency = newValue == null ? null : Currencies.FirstOrDefault( c => c.CurrencyId == newValue.CountryCurrencyId );
		if ( storedCurrency != null )
			newValue!.DefaultCurrency = storedCurrency;

		base.OnSelectedItemChanged( oldValue, newValue );

		if ( newValue == null )
			return;

		// A country without a stored currency gets the first one as a proposal. That does change the record, so it
		// is set after the base class watches it and shows as an unsaved change.
		if ( storedCurrency == null && Currencies.Count > 0 )
			newValue.DefaultCurrency = Currencies.First();

		OnPropertyChanged( nameof( SelectedCountry ) );
		OnPropertyChanged( nameof( SelectedCountry.CountryCode ) );
		OnPropertyChanged( nameof( SelectedCountry.CountryName ) );
		OnPropertyChanged( nameof( SelectedCountry.CountryCurrencyId ) );
		OnPropertyChanged( nameof( SelectedCountry.CountryCurrencySymbol ) );
		OnPropertyChanged( nameof( SelectedCountry.DefaultCurrency ) );
	}

	// Async currencies laden
	private async Task LoadCurrenciesAsync()
	{
		var currencyList = await _currencyService.GetAllCurrenciesAsync();

		Currencies.Clear();
		foreach ( var c in currencyList )
			Currencies.Add( c );

		// DefaultCurrency voor geselecteerd item instellen
		if ( SelectedCountry != null )
		{
			SelectedCountry.DefaultCurrency = Currencies
				.FirstOrDefault( c => c.CurrencyId == SelectedCountry.CountryCurrencyId )
				?? Currencies.FirstOrDefault();
		}
	}

	// Properties voor UI binding
	public ObservableCollection<CountryModel> Countries => Items;
	public int TotalCountryCount => TotalItemCount;
	public int VisibleCountryCount
	{
		get => base.VisibleItemCount;
		set => base.VisibleItemCount = value;
	}

	// Filtering
	public bool FilterCountry( object obj )
	{
		if ( obj is not CountryModel country )
			return false;

		if ( string.IsNullOrWhiteSpace( SearchText ) )
			return true;

		return country.CountryCode?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true
			|| country.CountryName?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true
			|| country.CountryCurrencySymbol?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<CountryModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _countryService.GetAllCountriesAsync( cancellationToken );
	protected override Task<int> InsertAsync( CountryModel item, CancellationToken cancellationToken ) => _countryService.InsertNewCountryAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( CountryModel item, CancellationToken cancellationToken ) => _countryService.UpdateCountryAsync( CreateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( CountryModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		var result = AppMessageBox.Show(
			$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.CountryName}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
			$"{Lang.toolbarButtonActionDeleteMessageButtonText}",
			MessageBoxButton.YesNo,
			MessageBoxImage.Warning
		);

		if ( result != MessageBoxResult.Yes )
			return;

		try
		{
			await _countryService.DeleteCountryAsync( item.CountryId, cancellationToken );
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

	//return _countryService.DeleteCountryAsync( item.CountryId );
	//}

	protected override int GetId( CountryModel item ) => item.CountryId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.Country;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( CountryModel item ) => item.CountryName ?? string.Empty;
	protected override void SetId( CountryModel item, int id ) => item.CountryId = id;

	protected override CountryModel CreateNewItem() => new()
	{
		CountryId = 0,
		CountryCode = string.Empty,
		CountryName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();
		OnPropertyChanged( nameof( TotalCountryCount ) );
	}

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( CountryModel c ) => new()
	{
		{ $"@{DBNames.CountryFieldNameId}", c.CountryId },
		{ $"@{DBNames.CountryFieldNameCode}", c.CountryCode?.Trim().ToUpperInvariant() },
		{ $"@{DBNames.CountryFieldNameName}", c.CountryName?.Trim() },
		{ $"@{DBNames.CountryFieldNameCurrencyId}", c.CountryCurrencyId },
		{ $"@{DBNames.CountryFieldNameCurrencySymbol}", c.CountryCurrencySymbol }
	};
}