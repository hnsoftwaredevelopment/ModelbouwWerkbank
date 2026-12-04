using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

using Microsoft.Extensions.DependencyInjection;

namespace Modelbouwer.ViewModels;

/// <summary>
/// The navigation menu on the left (KAN-315): groups that open and close, the active screen marked, and a narrow
/// mode with icons only. Which groups are open and whether the menu is narrow is kept in the settings.
/// </summary>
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
						CurrentView = value;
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

		_ = SaveSettingAsync( key, value );
	}

	private async Task SaveSettingAsync( string key, string value )
	{
		try
		{
			await _settingsService!.SaveSettingAsync( key, value );
		}
		catch ( Exception ex )
		{
			// Only the menu layout is lost after a restart; not worth interrupting the user for
			Debug.WriteLine( $"Error saving {key}: {ex.Message}" );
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

	internal void BuildNavigationItems()
	{
		var expanded = ParseExpandedGroups( _settingsService?.Settings.NavigationExpandedGroups );

		NavigationItems.Clear();
		FooterItems.Clear();

		NavigationItems.Add( Group( TimeGroup, Language.navigation_Time_MainItem_Label, Language.navigation_Time_MainItem_Label, "NavIcon.Clock", expanded,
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

		NavigationItems.Add( Screen<ProjectView>( "Projects", Language.navigation_Projects_MainItem_Label, Language.navigation_Projects_MainItem_Tooltip, "NavIcon.Folder" ) );

		NavigationItems.Add( Group( InventoryGroup, Language.navigation_Inventory_MainItem_Label, Language.navigation_Inventory_MainItem_Tooltip, "NavIcon.Warehouse", expanded,
			Screen<StockManagementView>( "StockManagement", Language.navigation_Inventory_SubItem_Report_Label, Language.navigation_Inventory_SubItem_Report_Tooltip, "NavIcon.Clipboard" ),
			Screen<StockOrderView>( "StockOrder", Language.navigation_Inventory_SubItem_Order_Label, Language.navigation_Inventory_SubItem_Order_Tooltip, "NavIcon.Cart" ),
			Screen<StockReceiptView>( "StockReceipt", Language.navigation_Inventory_SubItem_Receipt_Label, Language.navigation_Inventory_SubItem_Receipt_Tooltip, "NavIcon.Check" ) ) );

		NavigationItems.Add( Group( MasterDataGroup, Language.navigation_Resources_MainItem_Label, Language.navigation_Resources_MainItem_Tooltip, "NavIcon.Database", expanded,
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

		FooterItems.Add( Screen<SettingsView>( "Settings", Language.navigation_Settings_MainItem_Label, Language.navigation_Settings_MainItem_Tooltip, "NavIcon.Settings" ) );
		FooterItems.Add( Screen<AboutView>( "About",
			Lang.ResourceManager.GetString( "AboutNavigationLabel", Lang.Culture ) ?? "Over Modelbouwer",
			Lang.ResourceManager.GetString( "AboutNavigationTooltip", Lang.Culture ) ?? "Informatie over Modelbouwer en de release historie",
			"NavIcon.Info" ) );

		UpdateSelection( _currentView?.GetType() );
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
