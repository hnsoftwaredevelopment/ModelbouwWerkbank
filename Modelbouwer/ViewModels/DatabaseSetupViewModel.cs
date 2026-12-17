using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

/// <summary>A language in the setup window, named in its own language.</summary>
public sealed record SetupLanguageOption( string Code, string Name );

/// <summary>
/// The texts of the setup window. Read again after a change of language, because the window must switch language
/// before the app has a database (and so before the language setting exists).
/// </summary>
public sealed class DatabaseSetupTexts
{
	public string Title { get; } = Lang.SetupTitle;
	public string Intro { get; } = Lang.SetupIntro;
	public string LanguageLabel { get; } = Lang.SetupLanguageLabel;
	public string LanguageHint { get; } = Lang.SetupLanguageHint;
	public string ServerLabel { get; } = Lang.SetupServerLabel;
	public string PortLabel { get; } = Lang.SetupPortLabel;
	public string UserLabel { get; } = Lang.SetupUserLabel;
	public string PasswordLabel { get; } = Lang.SetupPasswordLabel;
	public string TestButton { get; } = Lang.SetupTestButton;
	public string StartButton { get; } = Lang.SetupStartButton;
	public string CancelButton { get; } = Lang.DialogButtonCancel;
}

/// <summary>
/// KAN-422: the setup window at the first start. Asks where the database server is, checks the connection, creates
/// the database when it is not there yet (with start data in the chosen language) and saves the settings for this
/// computer. Cancel saves nothing.
/// </summary>
public partial class DatabaseSetupViewModel : ObservableObject
{
	private readonly bool _development;
	private ServerCheckResult? _checked;

	/// <summary>Checks the server: connection string without database, database name.</summary>
	internal Func<string, string, CancellationToken, Task<ServerCheckResult>> CheckServer { get; set; } = DatabaseCreator.CheckServerAsync;

	/// <summary>Creates the database: connection string without database, database name, language.</summary>
	internal Func<string, string, string, CancellationToken, Task<DatabaseCreateResult>> CreateDatabase { get; set; } = DatabaseCreator.CreateAsync;

	internal Action<StoredDatabaseConnection> SaveSettings { get; set; } = DatabaseCredentialStore.Save;

	/// <summary>Switches the language of the app (and of this window): language code, culture.</summary>
	internal Action<string, string> ApplyLanguage { get; set; } = ( language, culture ) => App.ApplyCulture( culture, language );

	public DatabaseSetupViewModel( string? startupProblem, bool development, string? language = null, StoredDatabaseConnection? current = null )
	{
		_development = development;
		_unreachableServer = string.IsNullOrWhiteSpace( startupProblem ) ? null : startupProblem.Trim();
		startupProblemText = DescribeStartupProblem();

		if ( current != null )
		{
			server = current.Server;
			port = current.Port.ToString( CultureInfo.InvariantCulture );
			user = current.User;
			_secret = current.Password;
		}

		selectedLanguage = Languages.FirstOrDefault( l => l.Code == DatabaseSeed.For( language ?? WindowsLanguage() ).Language ) ?? Languages [ 0 ];
		texts = new DatabaseSetupTexts();
	}

	public IReadOnlyList<SetupLanguageOption> Languages { get; } =
		[new( "NL", "Nederlands" ), new( "EN", "English" ), new( "DE", "Deutsch" )];

	private readonly string? _unreachableServer;

	/// <summary>Why the app could not start with the saved settings; null at a first start.</summary>
	public string? StartupProblem => StartupProblemText;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( StartupProblem ) )]
	private string? startupProblemText;

	private string? DescribeStartupProblem() =>
		_unreachableServer == null ? null : string.Format( Lang.SetupStartupProblem, _unreachableServer );

	[ObservableProperty] private DatabaseSetupTexts texts;
	[ObservableProperty] private SetupLanguageOption selectedLanguage;
	[ObservableProperty] private string server = DatabaseSelector.LocalServer;
	[ObservableProperty] private string port = DBConnect.DefaultPort.ToString( CultureInfo.InvariantCulture );
	[ObservableProperty] private string user = DBConnect.DefaultUser;
	[ObservableProperty] private string? statusMessage;
	[ObservableProperty] private bool statusIsError;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( TestConnectionCommand ), nameof( StartCommand ) )]
	private bool isBusy;

	private string _secret = string.Empty;

	/// <summary>
	/// The password, set by the window from its password box with <see cref="UseSecret"/>; never bound, never shown.
	/// With saved settings it holds the saved password while the box stays empty, until the user types a new one.
	/// </summary>
	public string Password
	{
		get { return _secret; }
	}

	public void UseSecret( string? value )
	{
		if ( string.Equals( _secret, value ?? string.Empty, StringComparison.Ordinal ) )
			return;
		_secret = value ?? string.Empty;
		ForgetCheck();
	}

	/// <summary>The database to start with, after a successful <see cref="StartCommand"/>.</summary>
	public DatabaseConnection? Result { get; private set; }

	/// <summary>Raised when the window can close: true to start, false to stop.</summary>
	public event EventHandler<bool>? CloseRequested;

	/// <summary>Shows the window in the language it starts with; called once before it opens.</summary>
	public void ApplySelectedLanguage() => OnSelectedLanguageChanged( SelectedLanguage );

	partial void OnSelectedLanguageChanged( SetupLanguageOption value )
	{
		ApplyLanguage( value.Code, DatabaseSeed.For( value.Code ).Culture );
		Texts = new DatabaseSetupTexts();
		StartupProblemText = DescribeStartupProblem();
		if ( _checked != null )
			ShowCheck( _checked );
	}

	partial void OnServerChanged( string value ) => ForgetCheck();
	partial void OnPortChanged( string value ) => ForgetCheck();
	partial void OnUserChanged( string value ) => ForgetCheck();

	private bool CanAct() => !IsBusy;

	[RelayCommand( CanExecute = nameof( CanAct ) )]
	private async Task TestConnectionAsync() => await CheckAsync();

	[RelayCommand( CanExecute = nameof( CanAct ) )]
	private async Task StartAsync()
	{
		var check = _checked ?? await CheckAsync();
		if ( check is not { Problem: ServerCheckProblem.None } || BuildConnectionString() is not { } connectionString )
			return;

		IsBusy = true;
		try
		{
			if ( !check.DatabaseExists )
			{
				ShowStatus( Lang.SetupCreating, error: false );
				await CreateDatabase( connectionString, DBNames.Database, SelectedLanguage.Code, CancellationToken.None );
			}
		}
		catch ( Exception ex ) when ( ex is MySqlException or InvalidOperationException or IOException )
		{
			ShowStatus( string.Format( Lang.SetupCreateFailed, ex.Message ), error: true );
			return;
		}
		finally
		{
			IsBusy = false;
		}

		try
		{
			SaveSettings( new StoredDatabaseConnection( Server.Trim(), ParsePort()!.Value, User.Trim(), Password ) );
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException )
		{
			ShowStatus( string.Format( Lang.SetupSaveFailed, ex.Message ), error: true );
			return;
		}

		Result = new DatabaseConnection( _development ? DatabaseTarget.Test : DatabaseTarget.Production, Server.Trim(), connectionString );
		CloseRequested?.Invoke( this, true );
	}

	private async Task<ServerCheckResult?> CheckAsync()
	{
		if ( BuildConnectionString() is not { } connectionString )
			return null;

		IsBusy = true;
		ShowStatus( Lang.SetupTesting, error: false );
		try
		{
			var result = await CheckServer( connectionString, DBNames.Database, CancellationToken.None );
			_checked = result.Problem == ServerCheckProblem.None ? result : null;
			ShowCheck( result );
			return result;
		}
		finally
		{
			IsBusy = false;
		}
	}

	private void ShowCheck( ServerCheckResult result )
	{
		switch ( result.Problem )
		{
			case ServerCheckProblem.None:
				ShowStatus( result.DatabaseExists ? Lang.SetupDatabaseExists : Lang.SetupDatabaseMissing, error: false );
				break;
			case ServerCheckProblem.AccessDenied:
				ShowStatus( Lang.SetupAccessDenied, error: true );
				break;
			case ServerCheckProblem.Unreachable:
				ShowStatus( string.Format( Lang.SetupServerUnreachable, Server.Trim() ), error: true );
				break;
			default:
				ShowStatus( string.Format( Lang.SetupConnectionFailed, result.Detail ), error: true );
				break;
		}
	}

	/// <summary>The connection string for the entered settings, or null with the reason shown.</summary>
	private string? BuildConnectionString()
	{
		if ( string.IsNullOrWhiteSpace( Server ) )
			return Refuse( Lang.SetupServerRequired );
		if ( ParsePort() is not { } portNumber )
			return Refuse( Lang.SetupPortInvalid );
		if ( string.IsNullOrEmpty( Password ) )
			return Refuse( Lang.SetupPasswordRequired );

		return new MySqlConnectionStringBuilder
		{
			Server = Server.Trim(),
			Port = portNumber,
			Database = DBNames.Database,
			UserID = string.IsNullOrWhiteSpace( User ) ? DBConnect.DefaultUser : User.Trim(),
			Password = Password
		}.ConnectionString;
	}

	private string? Refuse( string message )
	{
		ShowStatus( message, error: true );
		return null;
	}

	private uint? ParsePort() =>
		uint.TryParse( Port?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value ) && value is >= 1 and <= 65535 ? value : null;

	private void ForgetCheck()
	{
		if ( _checked == null )
			return;
		_checked = null;
		StatusMessage = null;
	}

	private void ShowStatus( string message, bool error )
	{
		StatusMessage = message;
		StatusIsError = error;
	}

	private static string WindowsLanguage() =>
		CultureInfo.InstalledUICulture.TwoLetterISOLanguageName switch
		{
			"nl" => "NL",
			"de" => "DE",
			_ => "EN"
		};
}
