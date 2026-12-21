using System.Windows.Threading;

namespace Modelbouwer;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
	/// <summary>KAN-400: how often a test version on the local database checks whether the NAS can be reached.</summary>
	internal static readonly TimeSpan NasCheckInterval = TimeSpan.FromMinutes( 1 );

	private DispatcherTimer? _nasTimer;
	private bool _checkingNas;

	/// <summary>Can the NAS be reached now? Replaceable in tests.</summary>
	internal Func<Task<bool>> CanReachNas { get; set; } = App.CanReachNasAsync;

	/// <summary>Switches to the NAS: keeps the choice and restarts. Replaceable in tests.</summary>
	internal Action SwitchToNas { get; set; } = () => App.RestartWithDatabase( DatabaseChoice.Production );

	/// <summary>Tells why the switch did not happen. Replaceable in tests.</summary>
	internal Action<string> ShowMessage { get; set; } = text =>
		AppMessageBox.Show( text, Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Information );

	public MainWindow( NavigationViewModel navigationViewModel )
	{
		InitializeComponent();
		DataContext = navigationViewModel;
		ShowDatabase( DBConnect.Current, DatabaseSelector.IsDevelopmentBuild );
		Closed += ( _, _ ) => _nasTimer?.Stop();
	}

	/// <summary>
	/// KAN-381: a development version names its database in the title, and the local test database also gets an
	/// orange bar. KAN-400: the bar's button to switch to the NAS only shows while the NAS can be reached, so a click
	/// without a NAS can no longer leave the app closed and set to a database it cannot reach. An installed version
	/// shows nothing extra.
	/// </summary>
	internal void ShowDatabase( DatabaseConnection? database, bool development )
	{
		DatabaseBanner.Visibility = Visibility.Collapsed;
		DatabaseSwitchButton.Visibility = Visibility.Collapsed;
		if ( !development || database == null )
			return;

		Title = DatabaseTitle( Title, database );
		if ( database.Target != DatabaseTarget.Test )
			return;

		DatabaseBannerText.Text = string.Format( CultureInfo.CurrentCulture, Lang.DatabaseTestBanner, database.Server );
		DatabaseSwitchButton.Content = Lang.DatabaseSwitchToProduction;
		DatabaseBanner.Visibility = Visibility.Visible;

		_nasTimer = new DispatcherTimer( DispatcherPriority.Background, Dispatcher ) { Interval = NasCheckInterval };
		_nasTimer.Tick += async ( _, _ ) => await CheckNasAsync();
		_nasTimer.Start();
		_ = CheckNasAsync();
	}

	internal static string DatabaseTitle( string title, DatabaseConnection database ) => $"{title} - {DatabaseSelector.DisplayName( database )}";

	/// <summary>Shows the switch button only while the NAS can be reached; true when it can.</summary>
	internal async Task<bool> CheckNasAsync()
	{
		if ( _checkingNas )
			return DatabaseSwitchButton.Visibility == Visibility.Visible;

		_checkingNas = true;
		try
		{
			bool reachable;
			try
			{
				reachable = await CanReachNas();
			}
			catch ( Exception ex )
			{
				Trace.TraceWarning( $"NAS check failed: {ex.Message}" );
				reachable = false;
			}

			DatabaseSwitchButton.Visibility = reachable ? Visibility.Visible : Visibility.Collapsed;
			return reachable;
		}
		finally
		{
			_checkingNas = false;
		}
	}

	/// <summary>Checks once more before the switch: the NAS may have gone since the button appeared.</summary>
	internal async Task SwitchToNasAsync()
	{
		DatabaseSwitchButton.IsEnabled = false;
		try
		{
			if ( await CheckNasAsync() )
				SwitchToNas();
			else
				ShowMessage( Lang.DatabaseNasNotReachableNow );
		}
		finally
		{
			DatabaseSwitchButton.IsEnabled = true;
		}
	}

	private async void DatabaseSwitchClick( object sender, RoutedEventArgs e ) => await SwitchToNasAsync();
}
