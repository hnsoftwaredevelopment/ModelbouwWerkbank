namespace Modelbouwer;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
	public MainWindow( NavigationViewModel navigationViewModel )
	{
		InitializeComponent();
		DataContext = navigationViewModel;
		ShowDatabase( DBConnect.Current, DatabaseSelector.IsDevelopmentBuild );
	}

	/// <summary>
	/// KAN-381: a development version names its database in the title, and the local test database also gets an
	/// orange bar with a button to switch to the NAS. An installed version shows nothing extra.
	/// </summary>
	internal void ShowDatabase( DatabaseConnection? database, bool development )
	{
		DatabaseBanner.Visibility = Visibility.Collapsed;
		if ( !development || database == null )
			return;

		Title = DatabaseTitle( Title, database );
		if ( database.Target != DatabaseTarget.Test )
			return;

		DatabaseBannerText.Text = string.Format( Lang.DatabaseTestBanner, database.Server );
		DatabaseSwitchButton.Content = Lang.DatabaseSwitchToProduction;
		DatabaseBanner.Visibility = Visibility.Visible;
	}

	internal static string DatabaseTitle( string title, DatabaseConnection database ) => $"{title} - {DatabaseSelector.DisplayName( database )}";

	private void DatabaseSwitchClick( object sender, RoutedEventArgs e ) => App.RestartWithDatabase( DatabaseChoice.Production );
}
