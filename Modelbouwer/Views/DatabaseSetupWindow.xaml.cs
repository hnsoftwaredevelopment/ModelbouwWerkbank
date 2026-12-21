namespace Modelbouwer.Views;

/// <summary>KAN-422: the setup window at the first start, or when the saved database cannot be reached.</summary>
public partial class DatabaseSetupWindow : Window
{
	private readonly DatabaseSetupViewModel _viewModel;

	public DatabaseSetupWindow( DatabaseSetupViewModel viewModel )
	{
		InitializeComponent();
		_viewModel = viewModel;
		DataContext = viewModel;
		viewModel.CloseRequested += ( _, start ) => DialogResult = start;
		Loaded += WindowLoaded;

		// While the database is being made the window stays open, so the app never starts halfway through
		Closing += ( _, e ) => e.Cancel = viewModel.IsBusy;
	}

	/// <summary>
	/// Shows the window and gives the database to start with, or null when the user stopped. Nothing is saved when
	/// the user stops. <paramref name="unreachableServer"/> is the saved server that could not be reached at start-up;
	/// the window then fills in the saved settings and checks them at once, so the reason shows.
	/// </summary>
	/// <param name="databaseIncomplete">KAN-433: the server was reached but its database is incomplete.</param>
	public static DatabaseConnection? Ask( string? unreachableServer, bool development, bool databaseIncomplete = false )
	{
		var saved = unreachableServer == null ? null : DatabaseCredentialStore.Load();
		var viewModel = new DatabaseSetupViewModel( unreachableServer, development, current: saved, databaseIncomplete: databaseIncomplete );
		viewModel.ApplySelectedLanguage();
		return new DatabaseSetupWindow( viewModel ).ShowDialog() == true ? viewModel.Result : null;
	}

	private void WindowLoaded( object sender, RoutedEventArgs e )
	{
		ServerBox.Focus();
		if ( _viewModel.StartupProblem != null && _viewModel.TestConnectionCommand.CanExecute( null ) )
			_viewModel.TestConnectionCommand.Execute( null );
	}

	// The saved password is not put back in the box; it stays in use until the user types another one.
	private void PasswordChanged( object sender, RoutedEventArgs e ) => _viewModel.UseSecret( PasswordBox.Password );
}
