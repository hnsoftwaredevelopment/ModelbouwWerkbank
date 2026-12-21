using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.DependencyInjection;

namespace Modelbouwer.ViewModels;

/// <summary>
/// The navigation menu on the left (KAN-315): groups that open and close, the active screen marked, and a narrow
/// mode with icons only. Which groups are open and whether the menu is narrow is kept in the settings.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage( "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "A view model made by the DI container: IDisposable would make the container keep every instance until the app closes. The SemaphoreSlim uses no wait handle or timer, so it holds nothing that needs releasing (KAN-438)." )]
public class NavigationViewModel : INotifyPropertyChanged
{
	internal const string ExpandedGroupsSetting = "NavigationExpandedGroups";
	internal const string CompactSetting = "NavigationCompact";

	internal const string TimeGroup = "Time";
	internal const string InventoryGroup = "Inventory";
	internal const string MasterDataGroup = "MasterData";

	private readonly IServiceProvider _serviceProvider;
	private readonly ISettingsService? _settingsService;

	/// <summary>The menu entries above the line: screens and groups of screens.</summary>
	public ObservableCollection<NavigationModel> NavigationItems { get; set; }

	/// <summary>The entries at the bottom of the menu (settings, about).</summary>
	public ObservableCollection<NavigationModel> FooterItems { get; } = [ ];

	private object? _currentView;
	private int _navigationAttempt;
	public object? CurrentView
	{
		get => _currentView;
		set
		{
			if ( ReferenceEquals( _currentView, value ) )
				return;

			// The screen on display may hold unsaved changes: it asks first (KAN-299). After a save it opens the new
			// screen itself, but only when the user did not navigate again in the meantime (CodeRabbit, PR #65).
			var attempt = ++_navigationAttempt;
			if ( _currentView is FrameworkElement { DataContext: ILeaveGuard guard } && !guard.ConfirmLeave( () =>
				{
					if ( attempt == _navigationAttempt )
#pragma warning disable CA2011 // Runs later, after a save; not a recursion
						CurrentView = value;
#pragma warning restore CA2011
				} ) )
				return;

			_currentView = value;
			OnPropertyChanged();
			UpdateSelection( value?.GetType() );
		}
	}

	private bool _isNavigationLoaded;
	public bool IsNavigationLoaded
	{
		get => _isNavigationLoaded;
		set
		{
			if ( _isNavigationLoaded != value )
			{
				_isNavigationLoaded = value;
				OnPropertyChanged();
			}
		}
	}

	private bool _isCompact;
	/// <summary>Narrow menu with icons only, for smaller screens.</summary>
	public bool IsCompact
	{
		get => _isCompact;
		set
		{
			if ( _isCompact == value )
				return;

			_isCompact = value;
			OnPropertyChanged();
			SaveSetting( CompactSetting, value ? "1" : "0" );
		}
	}

	public ICommand ToggleCompactCommand { get; }
	public ICommand ToggleGroupCommand { get; }
	public ICommand OpenItemCommand { get; }

	public event PropertyChangedEventHandler? PropertyChanged;

	protected void OnPropertyChanged( [CallerMemberName] string? propertyName = null ) =>
		PropertyChanged?.Invoke( this, new PropertyChangedEventArgs( propertyName ) );

	public NavigationViewModel( IServiceProvider serviceProvider, ISettingsService? settingsService = null )
	{
		_serviceProvider = serviceProvider ?? throw new ArgumentNullException( nameof( serviceProvider ) );
		_settingsService = settingsService;
		NavigationItems = [ ];

		ToggleCompactCommand = new SimpleCommand( _ => IsCompact = !IsCompact );
		ToggleGroupCommand = new SimpleCommand( p => ToggleGroup( p as NavigationModel ) );
		OpenItemCommand = new SimpleCommand( p => ( p as NavigationModel )?.Command?.Execute( null ) );

		if ( settingsService != null )
		{
			settingsService.SettingsChanged += OnSettingsChanged;
			_isCompact = settingsService.Settings.NavigationCompact;
		}

		ItemNavigator.Requested += OpenScreen;

		_ = LoadNavigationItemsAsync();
	}

	#region Groups and selection
	/// <summary>
	/// A click on a group opens or closes it. In the narrow menu the subitems have no room, so the click widens the
	/// menu and opens the group.
	/// </summary>
	internal void ToggleGroup( NavigationModel? group )
	{
		if ( group is not { IsGroup: true } )
		{
			group?.Command?.Execute( null );
			return;
		}

		if ( IsCompact )
		{
			IsCompact = false;
			group.IsExpanded = true;
		}
		else
		{
			group.IsExpanded = !group.IsExpanded;
		}

		SaveSetting( ExpandedGroupsSetting, string.Join( ",", NavigationItems.Where( i => i.IsGroup && i.IsExpanded ).Select( i => i.Key ) ) );
	}

	/// <summary>Marks the entry of the screen on display, and its group.</summary>
	internal void UpdateSelection( Type? viewType )
	{
		foreach ( var item in AllEntries() )
		{
			item.IsSelected = viewType != null && item.ViewType == viewType;
			if ( item.IsGroup )
				item.ContainsSelection = item.SubItems!.Any( s => s.ViewType != null && s.ViewType == viewType );
		}
	}

	private IEnumerable<NavigationModel> AllEntries() =>
		NavigationItems.Concat( FooterItems ).SelectMany( i => i.IsGroup ? i.SubItems!.Prepend( i ) : [ i ] );

	/// <summary>The groups that are open; no stored value yet means all open.</summary>
	internal static HashSet<string>? ParseExpandedGroups( string? value ) =>
		value == null ? null : value.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ).ToHashSet( StringComparer.OrdinalIgnoreCase );

	private void SaveSetting( string key, string value )
	{
		if ( _settingsService == null )
			return;

		if ( key == ExpandedGroupsSetting )
			_settingsService.Settings.NavigationExpandedGroups = value;
		else if ( key == CompactSetting )
			_settingsService.Settings.NavigationCompact = value == "1";

		lock ( _pendingSettings )
			_pendingSettings [ key ] = value;

		_ = WritePendingSettingsAsync();
	}

	// Writes run one after another and always write the latest value per key, so quick clicks (narrow, wide,
	// narrow) never end with an older choice in the database (CodeRabbit, PR #74)
	private readonly SemaphoreSlim _settingsWriteLock = new( 1, 1 );
	private readonly Dictionary<string, string> _pendingSettings = [ ];

	private async Task WritePendingSettingsAsync()
	{
		await _settingsWriteLock.WaitAsync();
		try
		{
			while ( true )
			{
				KeyValuePair<string, string> next;
				lock ( _pendingSettings )
				{
					if ( _pendingSettings.Count == 0 )
						return;

					next = _pendingSettings.First();
					_pendingSettings.Remove( next.Key );
				}

				try
				{
					await _settingsService!.SaveSettingAsync( next.Key, next.Value );
				}
				catch ( Exception ex )
				{
					// Only the menu layout is lost after a restart; not worth interrupting the user for, and the
					// next write still runs
					Debug.WriteLine( $"Error saving {next.Key}: {ex.Message}" );
				}
			}
		}
		finally
		{
			_settingsWriteLock.Release();
		}
	}
	#endregion

	/// <summary>Opens the screen for a "go to item" request (KAN-149); the screen selects the item after loading.</summary>
	internal void OpenScreen( MasterDataKind kind )
	{
		switch ( kind )
		{
			case MasterDataKind.Brand: Show<BrandView>(); break;
			case MasterDataKind.Category: Show<CategoryView>(); break;
			case MasterDataKind.ContactType: Show<ContactTypeView>(); break;
			case MasterDataKind.Country: Show<CountryView>(); break;
			case MasterDataKind.Currency: Show<CurrencyView>(); break;
			case MasterDataKind.StorageLocation: Show<StorageLocationView>(); break;
			case MasterDataKind.Supplier: Show<SupplierView>(); break;
			case MasterDataKind.Unit: Show<UnitView>(); break;
			case MasterDataKind.WorkType: Show<WorkTypeView>(); break;
			case MasterDataKind.Product: Show<ProductView>(); break;
			case MasterDataKind.Project: Show<ProjectView>(); break;
			case MasterDataKind.Order: Show<StockOrderView>(); break;
		}
	}

	private void OnSettingsChanged( object? sender, EventArgs e )
	{
		if ( Application.Current == null )
			return;

		Application.Current.Dispatcher.Invoke( () =>
		{
			BuildNavigationItems();
			Show<SettingsView>();
		} );
	}

	private async Task LoadNavigationItemsAsync()
	{
		try
		{
			// Wait until the application has finished loading
			await Task.Delay( 100 );

			if ( Application.Current == null )
				return;

			await Application.Current.Dispatcher.InvokeAsync( () =>
			{
				try
				{
					BuildNavigationItems();
				}
				catch ( Exception ex )
				{
					Debug.WriteLine( $"Error loading navigation: {ex.Message}" );
				}
				IsNavigationLoaded = true;
			} );
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Unexpected error loading navigation: {ex}" );
			IsNavigationLoaded = true;
		}
	}

	#region Screens
	private void Show<TView>() where TView : class
	{
		try
		{
			CurrentView = _serviceProvider.GetRequiredService<TView>();
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Error loading {typeof( TView ).Name}: {ex.Message}" );
		}
	}

	private void ShowProjectReports( int selectedTabIndex )
	{
		try
		{
			var projectReportsView = _serviceProvider.GetRequiredService<ProjectReportsView>();
			if ( projectReportsView.DataContext is ProjectReportsViewModel viewModel )
				viewModel.SelectReportTab( selectedTabIndex );

			CurrentView = projectReportsView;
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Error loading ProjectReportsView: {ex.Message}" );
		}
	}
	#endregion

	#region Menu
	private NavigationModel Screen<TView>( string key, string label, string tooltip, string icon ) where TView : class =>
		new()
		{
			Key = key,
			NavigationItem = label,
			NavigationTooltip = tooltip,
			IconKey = icon,
			ViewType = typeof( TView ),
			Command = new SimpleCommand( _ => Show<TView>() )
		};

	private static NavigationModel Group( string key, string label, string tooltip, string icon, HashSet<string>? expanded, params NavigationModel [ ] items ) =>
		new()
		{
			Key = key,
			NavigationItem = label,
			NavigationTooltip = tooltip,
			IconKey = icon,
			SubItems = [ .. items ],
			IsExpanded = expanded == null || expanded.Contains( key )
		};

	/// <summary>
	/// Builds the whole menu first and only then shows it, so a failure never leaves a half menu. When building fails
	/// a plain list of the main screens is shown, so the user can always reach them (CodeRabbit, PR #74).
	/// </summary>
	internal void BuildNavigationItems()
	{
		List<NavigationModel> items, footer;
		try
		{
			(items, footer) = CreateMenu();
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Error building navigation, showing the main screens only: {ex}" );
			(items, footer) = CreateFallbackMenu();
		}

		NavigationItems.Clear();
		foreach ( var item in items )
			NavigationItems.Add( item );

		FooterItems.Clear();
		foreach ( var item in footer )
			FooterItems.Add( item );

		UpdateSelection( _currentView?.GetType() );
	}

	/// <summary>The main screens without groups; fixed names, so it does not depend on what made the menu fail.</summary>
	internal (List<NavigationModel> Items, List<NavigationModel> Footer) CreateFallbackMenu() =>
	(
		[
			Screen<TimeRegistrationView>( "TimeRegistration", "Urenregistratie", "Urenregistratie", "NavIcon.Timer" ),
			Screen<ProjectView>( "Projects", "Projecten", "Projecten", "NavIcon.Folder" ),
			Screen<StockManagementView>( "StockManagement", "Voorraad", "Voorraad", "NavIcon.Clipboard" ),
			Screen<ProductView>( "Product", "Producten", "Producten", "NavIcon.Package" ),
			Screen<SupplierView>( "Supplier", "Leveranciers", "Leveranciers", "NavIcon.Truck" )
		],
		[ Screen<SettingsView>( "Settings", "Instellingen", "Instellingen", "NavIcon.Settings" ) ]
	);

	/// <summary>Test hook: makes building the menu fail, to check the fallback.</summary>
	internal Func<(List<NavigationModel> Items, List<NavigationModel> Footer)>? CreateMenuOverride { get; set; }

	private (List<NavigationModel> Items, List<NavigationModel> Footer) CreateMenu() =>
		CreateMenuOverride?.Invoke() ?? CreateFullMenu();

	private (List<NavigationModel> Items, List<NavigationModel> Footer) CreateFullMenu()
	{
		var expanded = ParseExpandedGroups( _settingsService?.Settings.NavigationExpandedGroups );
		var items = new List<NavigationModel>();
		var footer = new List<NavigationModel>();


		items.Add( Group( TimeGroup, Language.navigation_Time_MainItem_Label, Language.navigation_Time_MainItem_Label, "NavIcon.Clock", expanded,
			Screen<TimeRegistrationView>( "TimeRegistration", Language.TimeRegistrationHeaderTitle, Language.TimeRegistrationHeaderSubtitle, "NavIcon.Timer" ),
			new NavigationModel
			{
				Key = "TimeReports",
				NavigationItem = Language.navigation_Time_SubItem_Report_Label,
				NavigationTooltip = Language.navigation_Time_SubItem_Report_Tooltip,
				IconKey = "NavIcon.Chart",
				ViewType = typeof( ProjectReportsView ),
				Command = new SimpleCommand( _ => ShowProjectReports( 0 ) )
			} ) );

		items.Add( Screen<ProjectView>( "Projects", Language.navigation_Projects_MainItem_Label, Language.navigation_Projects_MainItem_Tooltip, "NavIcon.Folder" ) );

		items.Add( Group( InventoryGroup, Language.navigation_Inventory_MainItem_Label, Language.navigation_Inventory_MainItem_Tooltip, "NavIcon.Warehouse", expanded,
			Screen<StockManagementView>( "StockManagement", Language.navigation_Inventory_SubItem_Report_Label, Language.navigation_Inventory_SubItem_Report_Tooltip, "NavIcon.Clipboard" ),
			Screen<StockOrderView>( "StockOrder", Language.navigation_Inventory_SubItem_Order_Label, Language.navigation_Inventory_SubItem_Order_Tooltip, "NavIcon.Cart" ),
			Screen<StockReceiptView>( "StockReceipt", Language.navigation_Inventory_SubItem_Receipt_Label, Language.navigation_Inventory_SubItem_Receipt_Tooltip, "NavIcon.Check" ) ) );

		items.Add( Group( MasterDataGroup, Language.navigation_Resources_MainItem_Label, Language.navigation_Resources_MainItem_Tooltip, "NavIcon.Database", expanded,
			Screen<ProductView>( "Product", Language.navigation_Resources_SubItem_Product_Label, Language.navigation_Resources_SubItem_Product_Tooltip, "NavIcon.Package" ),
			Screen<SupplierView>( "Supplier", Language.navigation_Resources_SubItem_Supplier_Label, Language.navigation_Resources_SubItem_Supplier_Tooltip, "NavIcon.Truck" ),
			Screen<CategoryView>( "Category", Lang.navigation_Resources_SubItem_Category_Label, Lang.navigation_Resources_SubItem_Category_Tooltip, "NavIcon.Layers" ),
			Screen<BrandView>( "Brand", Language.navigation_Resources_SubItem_Brand_Label, Language.navigation_Resources_SubItem_Brand_Tooltip, "NavIcon.Tag" ),
			Screen<StorageLocationView>( "StorageLocation", Language.navigation_Resources_SubItem_StorageLocation_Label, Language.navigation_Resources_SubItem_StorageLocation_Tooltip, "NavIcon.Drawer" ),
			Screen<WorkTypeView>( "WorkType", Language.navigation_Resources_SubItem_Worktype_Label, Language.navigation_Resources_SubItem_Worktype_Tooltip, "NavIcon.Tool" ),
			Screen<UnitView>( "Unit", Language.navigation_Resources_SubItem_Unit_Label, Language.navigation_Resources_SubItem_Unit_Tooltip, "NavIcon.Ruler" ),
			Screen<ContactTypeView>( "ContactType", Language.navigation_Resources_SubItem_ContactType_Label, Language.navigation_Resources_SubItem_ContactType_Tooltip, "NavIcon.User" ),
			Screen<CountryView>( "Country", Language.navigation_Resources_SubItem_Country_Label, Language.navigation_Resources_SubItem_Country_Tooltip, "NavIcon.Globe" ),
			Screen<CurrencyView>( "Currency", Language.navigation_Resources_SubItem_Currency_Label, Language.navigation_Resources_SubItem_Currency_Tooltip, "NavIcon.Euro" ) ) );

		footer.Add( Screen<SettingsView>( "Settings", Language.navigation_Settings_MainItem_Label, Language.navigation_Settings_MainItem_Tooltip, "NavIcon.Settings" ) );
		footer.Add( Screen<AboutView>( "About",
			Lang.ResourceManager.GetString( "AboutNavigationLabel", Lang.Culture ) ?? "Over Modelbouwer",
			Lang.ResourceManager.GetString( "AboutNavigationTooltip", Lang.Culture ) ?? "Informatie over Modelbouwer en de release historie",
			"NavIcon.Info" ) );

		return (items, footer);
	}
	#endregion

	private sealed class SimpleCommand( Action<object?> execute ) : ICommand
	{
#pragma warning disable CS0067
		public event EventHandler? CanExecuteChanged;
#pragma warning restore CS0067

		public bool CanExecute( object? parameter ) => true;

		public void Execute( object? parameter ) => execute( parameter );
	}

	// Get the Assembly File Version for display in the UI
	public static string AppVersion =>
	$"Modelbouwer v{Assembly
		.GetExecutingAssembly()
		.GetCustomAttribute<AssemblyFileVersionAttribute>()?
		.Version ?? Language.generalUnknownVersion}";
}
