using System.Windows.Markup;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

using Modelbouwer.Validators;

namespace Modelbouwer;

[System.Diagnostics.CodeAnalysis.SuppressMessage( "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The lifetime token lives as long as the application; OnExit cancels it and the process ends (KAN-438)." )]
public partial class App : Application
{
	private readonly IHost _host;

	/// <summary>Cancelled when the application exits, so start-up work still running stops (KAN-92).</summary>
	private readonly CancellationTokenSource _appLifetime = new();

	/// <summary>How long the host may take to stop its services when the application exits.</summary>
	private static readonly TimeSpan HostStopTimeout = TimeSpan.FromSeconds( 5 );

	public App()
	{
		SetCurrentCulture( "nl-NL" );

		_host = Host.CreateDefaultBuilder()
		   .ConfigureServices( ConfigureServices )
		   .Build();
	}

	private void ConfigureServices( IServiceCollection services )
	{
		// Syncfusion 34.2+ sends usage data while developing; switch it off before any Syncfusion control is used (KAN-87)
		Syncfusion.Telemetry.Telemetry.Disable();

		// Register Syncfusion license (key is kept outside the repository, see SyncfusionLicenseKeyResolver)
		var syncfusionLicenseKey = SyncfusionLicenseKeyResolver.ResolveFromEnvironmentAndLocalFiles();
		if ( !string.IsNullOrWhiteSpace( syncfusionLicenseKey ) )
			Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense( syncfusionLicenseKey );

		// Register services
		services.AddSingleton<BrandService>();
		services.AddSingleton<CategoryService>();
		services.AddSingleton<ContactService>();
		services.AddSingleton<ContactTypeService>();
		services.AddSingleton<CountryService>();
		services.AddSingleton<CurrencyService>();
		services.AddSingleton<GenericDataService>();
		services.AddSingleton<GitHubReleaseHistoryService>();
		services.AddSingleton<ProductService>();
		services.AddSingleton<ProjectService>();
		services.AddSingleton<SettingsService>();
		services.AddSingleton<StockService>();
		services.AddSingleton<StockOrderService>();
		services.AddSingleton<StorageLocationService>();
		services.AddSingleton<SupplierService>();
		services.AddSingleton<TimeRegistrationService>();
		services.AddSingleton<UnitService>();
		services.AddSingleton<WorkTypeService>();

		// Register ViewModels
		services.AddTransient<BrandPageViewModel>();
		services.AddTransient<AboutPageViewModel>();
		services.AddTransient<CategoryPageViewModel>();
		services.AddTransient<ContactTypePageViewModel>();
		services.AddTransient<CountryPageViewModel>();
		services.AddTransient<CurrencyPageViewModel>();
		services.AddTransient<ProductPageViewModel>();
		services.AddTransient<ProjectPageViewModel>();
		services.AddTransient<ProjectReportsViewModel>();
		services.AddTransient<SettingsPageViewModel>();
		services.AddTransient<StockManagementPageViewModel>();
		services.AddTransient<StockOrderViewModel>();
		services.AddTransient<StockReceiptViewModel>();
		services.AddTransient<StorageLocationPageViewModel>();
		services.AddTransient<SupplierPageViewModel>();
		services.AddTransient<TimeRegistrationViewModel>();
		services.AddTransient<UnitPageViewModel>();
		services.AddTransient<WorkTypePageViewModel>();

		// Register NavigationViewModel
		services.AddSingleton<NavigationViewModel>();

		// Register Views
		services.AddTransient<BrandView>();
		services.AddTransient<AboutView>();
		services.AddTransient<CategoryView>();
		services.AddTransient<ContactTypeView>();
		services.AddTransient<CountryView>();
		services.AddTransient<CurrencyView>();
		services.AddTransient<ProductView>();
		services.AddTransient<ProjectView>();
		services.AddTransient<ProjectReportsView>();
		services.AddTransient<SettingsView>();
		services.AddTransient<StockManagementView>();
		services.AddTransient<StockOrderView>();
		services.AddTransient<StockReceiptView>();
		services.AddTransient<StorageLocationView>();
		services.AddTransient<SupplierView>();
		services.AddTransient<TimeRegistrationView>();
		services.AddTransient<UnitView>();
		services.AddTransient<WorkTypeView>();

		// Register MainWindow
		services.AddSingleton<MainWindow>();

		// Export services
		services.AddSingleton<ILanguageProvider, ResourceLanguageProvider>();
		services.AddSingleton<IExportService, CsvExportService>();
		services.AddSingleton<IExportService, ExcelExportService>();
		services.AddSingleton<CsvExportService>();
		services.AddSingleton<ExcelExportService>();
		services.AddSingleton<IExportService>( provider => provider.GetRequiredService<CsvExportService>() );

		services.AddScoped<IBrandService, BrandService>();
		services.AddScoped<ICategoryService, CategoryService>();
		services.AddScoped<IContactService, ContactService>();
		services.AddScoped<IContactTypeService, ContactTypeService>();
		services.AddScoped<ICountryService, CountryService>();
		services.AddScoped<ICurrencyService, CurrencyService>();
		services.AddSingleton<IGitHubReleaseHistoryService>( provider => provider.GetRequiredService<GitHubReleaseHistoryService>() );
		services.AddScoped<IProductService, ProductService>();
		services.AddScoped<IProjectService, ProjectService>();
		services.AddScoped<IStockService, StockService>();
		services.AddScoped<IStockOrderService, StockOrderService>();
		services.AddScoped<IStorageLocationService, StorageLocationService>();
		services.AddScoped<ISupplierService, SupplierService>();
		services.AddSingleton<ISettingsService>( provider => provider.GetRequiredService<SettingsService>() );
		services.AddScoped<ITimeRegistrationService, TimeRegistrationService>();
		services.AddScoped<IUnitService, UnitService>();
		services.AddScoped<IWorkTypeService, WorkTypeService>();
		services.AddScoped<IWhereUsedService, WhereUsedService>();
		services.AddSingleton<IWebPageClient, WebPageClient>();
		services.AddSingleton<IBrowserPageLoader, WebView2PageLoader>();

		services.AddScoped<IEntityValidator<BrandModel>, BrandValidator>();
		services.AddScoped<IEntityValidator<CategoryModel>, CategoryValidator>();
		services.AddScoped<IEntityValidator<ContactTypeModel>, ContactTypeValidator>();
		services.AddScoped<IEntityValidator<CountryModel>, CountryValidator>();
		services.AddScoped<IEntityValidator<CurrencyModel>, CurrencyValidator>();
		services.AddScoped<IEntityValidator<ProductModel>, ProductValidator>();
		services.AddScoped<IEntityValidator<ProjectModel>, ProjectValidator>();
		services.AddScoped<IEntityValidator<StockManagementModel>, StockManagementValidator>();
		services.AddScoped<IEntityValidator<StorageLocationModel>, StorageLocationValidator>();
		services.AddScoped<IEntityValidator<SupplierModel>, SupplierValidator>();
		services.AddScoped<IEntityValidator<SupplierContactModel>, ContactValidator>();
		services.AddScoped<IEntityValidator<UnitModel>, UnitValidator>();
		services.AddScoped<IEntityValidator<WorkTypeModel>, WorkTypeValidator>();
	}

	private static Task<DatabaseSelection> SelectDatabaseAsync() =>
		DatabaseSelector.SelectAsync( DatabaseChoiceStore.Load(), DatabaseSelector.IsDevelopmentBuild, DBConnect.SettingsSnapshot(),
			IpHelper.GetExternalIP, () => IpHelper.GetIP(), DatabaseSelector.CanConnectAsync );

	/// <summary>KAN-400: can a development version on the test database reach the NAS right now?</summary>
	public static Task<bool> CanReachNasAsync() =>
		DatabaseSelector.CanReachProductionAsync( DBConnect.SettingsSnapshot(), IpHelper.GetExternalIP, () => IpHelper.GetIP(),
			DatabaseSelector.CanConnectAsync );

	/// <summary>
	/// Development version (KAN-382): keeps the database choice and starts the app again, so every screen and service
	/// works with the other database from the start.
	/// </summary>
	public static void RestartWithDatabase( DatabaseChoice choice )
	{
		DatabaseChoiceStore.Save( choice );
		if ( Environment.ProcessPath is { } exe )
			Process.Start( new ProcessStartInfo( exe ) { UseShellExecute = true, WorkingDirectory = AppContext.BaseDirectory } );
		Current.Shutdown();
	}

	/// <summary>KAN-402: start automatically, start with the other database, or close.</summary>
	private static DatabaseFallbackAnswer AskDatabaseFallback( DatabaseSelection selection )
	{
		var alternative = DatabaseSelector.DisplayName( selection.Alternative! );
		var useAlternative = string.Format( CultureInfo.CurrentCulture, Lang.DatabaseFallbackUseAlternative, alternative );
		var hint = $"{Lang.DialogButtonYes}: {Lang.DatabaseFallbackAutomatic}\n{Lang.DialogButtonNo}: {useAlternative}\n{Lang.DialogButtonCancel}: {Lang.DatabaseFallbackClose}";

		return AppMessageBox.ShowChoice( DatabaseSelector.FallbackQuestion( selection ), Lang.DatabaseFallbackTitle,
			MessageBoxImage.Warning, Lang.DatabaseFallbackAutomatic, useAlternative, Lang.DatabaseFallbackClose, hint ) switch
		{
			MessageBoxResult.Yes => DatabaseFallbackAnswer.Automatic,
			MessageBoxResult.No => DatabaseFallbackAnswer.UseAlternative,
			_ => DatabaseFallbackAnswer.Close
		};
	}

	/// <summary>Start argument that opens the database setup window (KAN-422).</summary>
	public const string SetupArgument = "--setup";

	protected override async void OnStartup( StartupEventArgs e )
	{
		// KAN-406: the installer sets up the database; no window, the exit code tells the installer what happened
		var provision = Array.FindIndex( e.Args, a => string.Equals( a, DatabaseProvisioner.Argument, StringComparison.OrdinalIgnoreCase ) );
		if ( provision >= 0 )
		{
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			var result = await DatabaseProvisioner.RunFromFileAsync( provision + 1 < e.Args.Length ? e.Args [ provision + 1 ] : null );
			Shutdown( ( int ) result );
			return;
		}

		// KAN-422: --setup opens the setup window in any version, so it can be tried next to an existing database
		var setupRequested = e.Args.Any( a => string.Equals( a, SetupArgument, StringComparison.OrdinalIgnoreCase ) );

		// KAN-379: the NAS for an installed version; a development version falls back to the local test server
		var selection = setupRequested ? new DatabaseSelection( null, null ) : await SelectDatabaseAsync();

		// KAN-422: an installed version without working settings of its own asks for them, instead of only stopping.
		// With the password variable set (the developer's machines) the old message stays: the variables win anyway.
		var useVariables = !string.IsNullOrWhiteSpace( DBConnect.ReadVariable( DBConnect.PasswordVariable ) );
		if ( setupRequested || ( !DatabaseSelector.IsDevelopmentBuild && selection.Connection == null && !useVariables ) )
		{
			var shutdownMode = ShutdownMode;
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			ThemeService.Apply( AppTheme.Light );

			var saved = setupRequested ? null : DatabaseCredentialStore.Load();
			var connection = DatabaseSetupWindow.Ask( saved?.Server, DatabaseSelector.IsDevelopmentBuild );
			if ( connection == null )
			{
				Shutdown( 0 );
				return;
			}

			selection = new DatabaseSelection( connection, null );
			ShutdownMode = shutdownMode;
		}

		// KAN-402: the chosen database is gone but the other one can be reached: ask, instead of only stopping
		if ( selection.Connection == null && selection.Alternative != null )
		{
			// The question is the only window: closing it must not end the application before the choice is handled
			var shutdownMode = ShutdownMode;
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			var connection = DatabaseSelector.ApplyFallback( selection, AskDatabaseFallback( selection ), DatabaseChoiceStore.Save );
			if ( connection == null )
			{
				Shutdown( -1 );
				return;
			}

			selection = new DatabaseSelection( connection, null );
			ShutdownMode = shutdownMode;
		}

		if ( selection.Connection == null )
		{
			// The message is the only window: closing it must not end the application with code 0 before
			// Shutdown( -1 ) below sets the error code (PR #83 review)
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			AppMessageBox.Show( selection.Problem ?? Lang.generalMessageboxWarningTitle,
				Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Error );
			Shutdown( -1 );
			return;
		}

		// KAN-433: an installed version does not start on an incomplete database
		var chosen = selection.Connection;
		var check = await DatabaseStartupCheck.CheckAsync( chosen, DatabaseSelector.IsDevelopmentBuild, useVariables );
		if ( check.Outcome == StartupDatabaseOutcome.WarnAndStart )
		{
			// The message is the only window: closing it must not end the application (PR #83 review)
			var shutdownMode = ShutdownMode;
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			AppMessageBox.Show(
				string.Format( CultureInfo.CurrentCulture, Lang.StartupDatabaseIncompleteWarning, DatabaseStartupCheck.DatabaseName( chosen ),
					chosen.Server, string.Join( ", ", check.Missing ) ),
				Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Warning );
			ShutdownMode = shutdownMode;
		}
		else if ( check.Outcome == StartupDatabaseOutcome.AskSetup )
		{
			var shutdownMode = ShutdownMode;
			ShutdownMode = ShutdownMode.OnExplicitShutdown;
			ThemeService.Apply( AppTheme.Light );
			var connection = DatabaseSetupWindow.Ask( chosen.Server, DatabaseSelector.IsDevelopmentBuild, databaseIncomplete: true );
			if ( connection == null )
			{
				Shutdown( 0 );
				return;
			}

			chosen = connection;
			ShutdownMode = shutdownMode;
		}

		DBConnect.Use( chosen );

		try
		{
			await _host.StartAsync( _appLifetime.Token );

			var settingsService = _host.Services.GetRequiredService<SettingsService>();
			await settingsService.LoadSettingsAsync( _appLifetime.Token );
			ApplyCulture( settingsService.Settings.Culture, settingsService.Settings.Language );

			// Before the first window is made, so Syncfusion styles every control with the chosen theme (KAN-309)
			ThemeService.Apply( ThemeService.Parse( settingsService.Settings.Theme ) );

			// The column layouts of the lists live in the same settings table (KAN-307)
			SettingsGridLayoutStore.Current = new SettingsGridLayoutStore( settingsService );

			_ = _host.Services.GetRequiredService<NavigationViewModel>();
			var mainWindow = _host.Services.GetRequiredService<MainWindow>();
			mainWindow.Show();

			base.OnStartup( e );
		}
		catch ( Exception ex )
		{
			ShutdownMode = ShutdownMode.OnExplicitShutdown; // keep the error code, as above
			AppMessageBox.Show( ex.Message, Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Error );
			Shutdown( -1 );
		}
	}

	protected override async void OnExit( ExitEventArgs e )
	{
		try
		{
			_appLifetime.Cancel();
			using var stopTimeout = new CancellationTokenSource( HostStopTimeout );
			await _host.StopAsync( stopTimeout.Token );
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Error while stopping host: {ex}" );
		}
		finally
		{
			_host.Dispose();
			_appLifetime.Dispose();
			base.OnExit( e );
		}
	}

	public static T GetService<T>() where T : class
	{
		if ( ( Current as App )!._host.Services.GetService( typeof( T ) ) is not T service )
		{
			throw new ArgumentException( $"{typeof( T )} needs to be registered in ConfigureServices within App.xaml.cs." );
		}

		return service;
	}

	public static void ApplyCulture( string? cultureName, string? language = null )
	{
		SetCurrentCulture( cultureName, language );
		UseCultureForWpfFormatting( CultureInfo.CurrentCulture );
	}

	#region Number and date format in bindings (KAN-147)
	private static XmlLanguage _wpfLanguage = XmlLanguage.GetLanguage( "nl-NL" );
	private static bool _wpfLanguageHooked;

	/// <summary>
	/// Makes WPF format numbers and dates in bindings (StringFormat) with the culture of the settings. WPF does not
	/// use CurrentCulture for that but the Language of each element, which is en-US unless set, so totals showed
	/// 376.25 instead of 376,25. Every window gets the Language as its own value, so all its elements inherit it,
	/// including the Runs inside a TextBlock. Open windows are updated too, so a culture chosen in the settings
	/// applies at once.
	/// </summary>
	/// <remarks>
	/// Do not also change the default with LanguageProperty.OverrideMetadata: a TextBlock then already has the
	/// language by default, the window's value changes nothing for it, and the Runs inside it keep formatting with
	/// en-US (tried and seen in the app, KAN-147).
	/// </remarks>
	internal static void UseCultureForWpfFormatting( CultureInfo culture )
	{
		_wpfLanguage = XmlLanguage.GetLanguage( culture.IetfLanguageTag );

		if ( !_wpfLanguageHooked )
		{
			_wpfLanguageHooked = true;
			EventManager.RegisterClassHandler( typeof( Window ), FrameworkElement.LoadedEvent, new RoutedEventHandler( ( sender, _ ) =>
			{
				if ( sender is Window window )
					window.Language = _wpfLanguage;
			} ) );
		}

		if ( Current == null )
			return;

		foreach ( Window window in Current.Windows )
			window.Language = _wpfLanguage;
	}
	#endregion

	private static void SetCurrentCulture( string? cultureName, string? language = null )
	{
		CultureInfo culture;
		CultureInfo uiCulture;
		try
		{
			culture = new CultureInfo( string.IsNullOrWhiteSpace( cultureName ) ? "nl-NL" : cultureName );
		}
		catch ( CultureNotFoundException )
		{
			culture = new CultureInfo( "nl-NL" );
		}

		try
		{
			uiCulture = new CultureInfo( GetLanguageCulture( language ) );
		}
		catch ( CultureNotFoundException )
		{
			uiCulture = new CultureInfo( "nl-NL" );
		}

		CultureInfo.DefaultThreadCurrentCulture = culture;
		CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
		Thread.CurrentThread.CurrentCulture = culture;
		Thread.CurrentThread.CurrentUICulture = uiCulture;
		Lang.Culture = uiCulture;
	}

	private static string GetLanguageCulture( string? language ) =>
		language?.ToUpperInvariant() switch
		{
			"EN" => "en-US",
			"DE" => "de",
			_ => "nl-NL"
		};

}