using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public partial class UnitPageViewModel : EntityPageViewModel<UnitModel>
{
	private readonly IUnitService _dataService;

	// SelectedUnit als type-safe alias
	public UnitModel? SelectedUnit
	{
		get => SelectedItem;
		set => SelectedItem = value;
	}

	// Commands
	public IRelayCommand AddUnitCommand => AddCommand;
	public IAsyncRelayCommand SaveUnitCommand => SaveCommand;
	public IRelayCommand DeleteUnitCommand => DeleteCommand;
	public new IRelayCommand ClearSearchCommand => _clearSearchCommand ??= new RelayCommand( () => SearchText = string.Empty );

	private IRelayCommand? _clearSearchCommand;

	// Constructor
	public UnitPageViewModel(
		IUnitService dataService,
		IEntityValidator<UnitModel> validator, IWhereUsedService? whereUsedService = null ) : base( validator, whereUsedService )
	{
		_dataService = dataService;

		ObserveBackgroundTask( ReloadAsync() );
	}

	// Override SelectedItem changed om DefaultUnit te zetten
	protected override void OnSelectedItemChanged( UnitModel? oldValue, UnitModel? newValue )
	{
		base.OnSelectedItemChanged( oldValue, newValue );

		if ( newValue == null )
			return;

		OnPropertyChanged( nameof( SelectedUnit ) );
		OnPropertyChanged( nameof( SelectedUnit.UnitName ) );
		OnPropertyChanged( nameof( SelectedUnit.UnitId ) );
	}

	// Properties voor UI binding
	public ObservableCollection<UnitModel> Units => Items;
	public int TotalUnitCount => TotalItemCount;
	public int VisibleUnitCount
	{
		get => base.VisibleItemCount;
		set => base.VisibleItemCount = value;
	}

	// Filtering
	public bool FilterUnit( object obj )
	{
		if ( obj is not UnitModel unit )
			return false;

		// A new unit being typed in the list stays visible, whatever the search (KAN-384)
		if ( string.IsNullOrWhiteSpace( SearchText ) || unit.UnitId == 0 )
			return true;

		return unit.UnitName?.Contains( SearchText, StringComparison.CurrentCultureIgnoreCase ) == true;
	}

	// Abstract overrides voor CRUD
	protected override Task<List<UnitModel>> LoadItemsAsync( CancellationToken cancellationToken ) => _dataService.GetAllUnitsAsync( cancellationToken );
	protected override Task<int> InsertAsync( UnitModel item, CancellationToken cancellationToken ) => _dataService.InsertNewUnitAsync( CreateParameters( item ), cancellationToken );
	protected override Task UpdateAsync( UnitModel item, CancellationToken cancellationToken ) => _dataService.UpdateUnitAsync( CreateParameters( item ), cancellationToken );
	protected override async Task DeleteAsync( UnitModel item, CancellationToken cancellationToken )
	{
		if ( item == null )
			return;

		var result = AppMessageBox.Show(
			$"{Lang.toolbarButtonActionDeleteMessageQuestionPrefix} '{item.UnitName}' {Lang.toolbarButtonActionDeleteMessageQuestionSuffix}",
			$"{Lang.toolbarButtonActionDeleteMessageButtonText}",
			MessageBoxButton.YesNo,
			MessageBoxImage.Warning
		);

		if ( result != MessageBoxResult.Yes )
			return;
		try
		{
			await _dataService.DeleteUnitAsync( item.UnitId, cancellationToken );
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

	protected override int GetId( UnitModel item ) => item.UnitId;

	protected override MasterDataKind? NavigationKind => MasterDataKind.Unit;

	protected override bool ShowsUsageCount => true;

	protected override string GetDisplayName( UnitModel item ) => item.UnitName ?? string.Empty;

	// KAN-384: a unit is only a name; added and renamed in the list
	protected override bool UsesInlineEdit => true;
	/// <summary>The duplicate found when adding is shown again when the search hides it (CodeRabbit, PR #93).</summary>
	protected override bool IsShownBySearch( UnitModel item ) => FilterUnit( item );
	protected override string? GetInlineName( UnitModel item ) => item.UnitName;
	protected override void SetInlineName( UnitModel item, string? name ) => item.UnitName = name ?? string.Empty;
	protected override void SetId( UnitModel item, int id ) => item.UnitId = id;

	protected override UnitModel CreateNewItem() => new()
	{
		UnitId = 0,
		UnitName = string.Empty
	};

	protected override void OnItemsLoaded()
	{
		base.OnItemsLoaded();
		OnPropertyChanged( nameof( TotalUnitCount ) );
	}

	// Parameter dictionary voor save
	private static Dictionary<string, object?> CreateParameters( UnitModel c ) => new()
	{
		{ $"@{DBNames.UnitFieldNameUnitId}", c.UnitId },
		{ $"@{DBNames.UnitFieldNameUnitName}", c.UnitName?.Trim() }
	};
}