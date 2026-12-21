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

	public DatabaseSetupViewModel( string? startupProblem, bool development, string? language = null, StoredDatabaseConnection? current = null, bool databaseIncomplete = false )
	{
		_development = development;
		_databaseIncomplete = databaseIncomplete;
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

	/// <summary>KAN-433: the start found the database on <see cref="_unreachableServer"/> incomplete.</summary>
	private readonly bool _databaseIncomplete;

	/// <summary>Why the app could not start with the saved settings; null at a first start.</summary>
	public string? StartupProblem => StartupProblemText;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( StartupProblem ) )]
	private string? startupProblemText;

	private string? DescribeStartupProblem() =>
		_unreachableServer == null ? null
		: _databaseIncomplete ? string.Format( CultureInfo.CurrentCulture, Lang.SetupStartupIncomplete, DBNames.Database, _unreachableServer )
		: string.Format( CultureInfo.CurrentCulture, Lang.SetupStartupProblem, _unreachableServer );

	[ObservableProperty] private DatabaseSetupTexts texts;
	[ObservableProperty] private SetupLanguageOption selectedLanguage;
	[ObservableProperty] private string server = DatabaseSelector.LocalServer;
	[ObservableProperty] private string port = DBConnect.DefaultPort.ToString( CultureInfo.InvariantCulture );
	[ObservableProperty] private string user = DBConnect.DefaultUser;
	[ObservableProperty] private string? statusMessage;
	[ObservableProperty] private bool statusIsError;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( TestConnectionCommand ), nameof( StartCommand ) )]
	[NotifyPropertyChangedFor( nameof( IsEditable ) )]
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

	/// <summary>False while a check or the creation runs: the fields stay as they were checked (PR #96 review).</summary>
	public bool IsEditable => !IsBusy;

	/// <summary>The entered settings at one moment; check, creation, saving and result all use the same one.</summary>
	private sealed record SetupInput( string Server, uint Port, string User, string Secret, string ConnectionString );

	private SetupInput? _checkedInput;

	[RelayCommand( CanExecute = nameof( CanAct ) )]
	private async Task TestConnectionAsync()
	{
		if ( ReadInput() is { } input )
			await CheckAsync( input );
	}

	[RelayCommand( CanExecute = nameof( CanAct ) )]
	private async Task StartAsync()
	{
		if ( ReadInput() is not { } input )
			return;

		// An incomplete result is checked again: the database may have been repaired in the meantime (PR #105 review)
		var check = _checked is { DatabaseComplete: true } && _checkedInput == input ? _checked : await CheckAsync( input );
		if ( check is not { Problem: ServerCheckProblem.None, DatabaseComplete: true } )
			return;

		IsBusy = true;
		try
		{
			if ( !check.DatabaseExists )
			{
				ShowStatus( Lang.SetupCreating, error: false );
				await CreateDatabase( input.ConnectionString, DBNames.Database, SelectedLanguage.Code, CancellationToken.None );

				// Only a complete database counts, also when another window made it in the meantime (PR #96 review)
				var made = await CheckServer( input.ConnectionString, DBNames.Database, CancellationToken.None );
				if ( made is not { Problem: ServerCheckProblem.None, DatabaseExists: true, DatabaseComplete: true } )
				{
					if ( made.Problem == ServerCheckProblem.None )
						ShowStatus( string.Format( CultureInfo.CurrentCulture, Lang.SetupDatabaseIncomplete, DBNames.Database ), error: true );
					else
						ShowCheck( made );
					return;
				}
			}
		}
		catch ( Exception ex ) when ( ex is MySqlException or InvalidOperationException or IOException )
		{
			ShowStatus( string.Format( CultureInfo.CurrentCulture, Lang.SetupCreateFailed, ex.Message ), error: true );
			return;
		}
		finally
		{
			IsBusy = false;
		}

		try
		{
			SaveSettings( new StoredDatabaseConnection( input.Server, input.Port, input.User, input.Secret ) );
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException )
		{
			ShowStatus( string.Format( CultureInfo.CurrentCulture, Lang.SetupSaveFailed, ex.Message ), error: true );
			return;
		}

		Result = new DatabaseConnection( _development ? DatabaseTarget.Test : DatabaseTarget.Production, input.Server, input.ConnectionString );
		CloseRequested?.Invoke( this, true );
	}

	private async Task<ServerCheckResult> CheckAsync( SetupInput input )
	{
		IsBusy = true;
		ShowStatus( Lang.SetupTesting, error: false );
		try
		{
			var result = await CheckServer( input.ConnectionString, DBNames.Database, CancellationToken.None );
			_checked = result.Problem == ServerCheckProblem.None ? result : null;
			_checkedInput = _checked == null ? null : input;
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
			case ServerCheckProblem.None when result.DatabaseExists && !result.DatabaseComplete:
				ShowStatus( string.Format( CultureInfo.CurrentCulture, Lang.SetupDatabaseIncomplete, DBNames.Database ), error: true );
				break;
			case ServerCheckProblem.None:
				ShowStatus( result.DatabaseExists ? Lang.SetupDatabaseExists : Lang.SetupDatabaseMissing, error: false );
				break;
			case ServerCheckProblem.AccessDenied:
				ShowStatus( Lang.SetupAccessDenied, error: true );
				break;
			case ServerCheckProblem.Unreachable:
				ShowStatus( string.Format( CultureInfo.CurrentCulture, Lang.SetupServerUnreachable, Server.Trim() ), error: true );
				break;
			default:
				ShowStatus( string.Format( CultureInfo.CurrentCulture, Lang.SetupConnectionFailed, result.Detail ), error: true );
				break;
		}
	}

	/// <summary>The entered settings, or null with the reason shown.</summary>
	private SetupInput? ReadInput()
	{
		if ( string.IsNullOrWhiteSpace( Server ) )
			return Refuse( Lang.SetupServerRequired );
		if ( ParsePort() is not { } portNumber )
			return Refuse( Lang.SetupPortInvalid );
		if ( string.IsNullOrEmpty( Password ) )
			return Refuse( Lang.SetupPasswordRequired );

		var server = Server.Trim();
		var user = string.IsNullOrWhiteSpace( User ) ? DBConnect.DefaultUser : User.Trim();
		var secret = Password;
		var connectionString = new MySqlConnectionStringBuilder
		{
			Server = server,
			Port = portNumber,
			Database = DBNames.Database,
			UserID = user,
			Password = secret
		}.ConnectionString;

		return new SetupInput( server, portNumber, user, secret, connectionString );
	}

	private SetupInput? Refuse( string message )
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
		_checkedInput = null;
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
