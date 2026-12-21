namespace Modelbouwer.ViewModels;

/// <summary>
/// The settings screen. Every setting is saved as soon as it is chosen (KAN-349): theme, region and language when they
/// change, the hour rate when the field is left and holds a valid amount. There is no save or reload button.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage( "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "A view model made by the DI container: IDisposable would make the container keep every instance until the app closes. The SemaphoreSlim uses no wait handle or timer, so it holds nothing that needs releasing (KAN-438)." )]
public partial class SettingsPageViewModel : AsyncObservableObject
{
	private readonly ISettingsService _settingsService;
	private bool _isLoading;

	public ObservableCollection<SettingsOption> RegionOptions { get; } = [ ];
	public ObservableCollection<SettingsOption> LanguageOptions { get; } = [ ];
	public ObservableCollection<SettingsOption> ThemeOptions { get; } = [ ];

	/// <summary>Applies a theme; replaced in tests, where there is no running application (KAN-309).</summary>
	internal Action<AppTheme> ApplyTheme { get; set; } = ThemeService.Apply;

	/// <summary>Applies region and language to the running application; replaced in tests.</summary>
	internal Action<string, string> ApplyCulture { get; set; } = ( region, language ) => App.ApplyCulture( region, language );

	// Saves run one after another and always write the latest value of a setting, so quick changes
	// (Dark, then Sepia) can never end with an older value in the database (KAN-309 review)
	private readonly SemaphoreSlim _saveLock = new( 1, 1 );
	private readonly Dictionary<string, string> _latest = [ ];
	private readonly Dictionary<string, string> _saved = [ ];

	internal const string CultureKey = "Culture";
	internal const string LanguageKey = "Language";
	internal const string HourRateKey = "HourRate";

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( IsThemeChoiceEnabled ) )]
	private bool isLoadingSettings = true;

	/// <summary>The lists are off while the settings load, so a choice cannot be overwritten by the load.</summary>
	public bool IsThemeChoiceEnabled => !IsLoadingSettings;

	[ObservableProperty] private string selectedTheme = nameof( AppTheme.Light );
	[ObservableProperty] private string selectedRegion = "nl-NL";
	[ObservableProperty] private string selectedLanguage = "NL";
	[ObservableProperty] private double hourRate = 15.00;
	[ObservableProperty] private string hourRateText = "15,00";

	/// <summary>Why the hour rate in the field was not saved; empty when it is valid.</summary>
	[ObservableProperty] private string hourRateError = string.Empty;

	[ObservableProperty] private string statusMessage = string.Empty;

	/// <summary>The database choice of a development version (KAN-382); hidden in an installed version.</summary>
	public DatabaseChoiceViewModel Database { get; } = new();

	public SettingsPageViewModel( ISettingsService settingsService )
	{
		_settingsService = settingsService;

		RegionOptions.Add( new SettingsOption { DisplayName = Lang.SettingsRegionEurope, Value = "nl-NL" } );
		RegionOptions.Add( new SettingsOption { DisplayName = Lang.SettingsRegionUnitedStates, Value = "en-US" } );
		RegionOptions.Add( new SettingsOption { DisplayName = Lang.SettingsRegionEngland, Value = "en-GB" } );

		LanguageOptions.Add( new SettingsOption { DisplayName = Lang.SettingsLanguageDutch, Value = "NL" } );
		LanguageOptions.Add( new SettingsOption { DisplayName = Lang.SettingsLanguageEnglish, Value = "EN" } );
		LanguageOptions.Add( new SettingsOption { DisplayName = Lang.SettingsLanguageGerman, Value = "DE" } );

		ThemeOptions.Add( new SettingsOption { DisplayName = Lang.SettingsThemeLight, Value = nameof( AppTheme.Light ) } );
		ThemeOptions.Add( new SettingsOption { DisplayName = Lang.SettingsThemeDark, Value = nameof( AppTheme.Dark ) } );
		ThemeOptions.Add( new SettingsOption { DisplayName = Lang.SettingsThemeBlue, Value = nameof( AppTheme.Blue ) } );
		ThemeOptions.Add( new SettingsOption { DisplayName = Lang.SettingsThemeDarkRed, Value = nameof( AppTheme.DarkRed ) } );
		ThemeOptions.Add( new SettingsOption { DisplayName = Lang.SettingsThemeDarkGreen, Value = nameof( AppTheme.DarkGreen ) } );
		ThemeOptions.Add( new SettingsOption { DisplayName = Lang.SettingsThemeSepia, Value = nameof( AppTheme.Sepia ) } );

		ObserveBackgroundTask( LoadSettingsAsync() );
	}

	private async Task LoadSettingsAsync()
	{
		_isLoading = true;
		IsLoadingSettings = true;
		try
		{
			await _settingsService.LoadSettingsAsync();

			SelectedRegion = NormalizeRegion( _settingsService.Settings.Culture );
			SelectedLanguage = NormalizeLanguage( _settingsService.Settings.Language );
			var theme = ThemeService.Parse( _settingsService.Settings.Theme );
			SelectedTheme = theme.ToString();
			HourRate = _settingsService.Settings.HourRate;
			HourRateText = SettingsService.FormatSettingsDouble( HourRate );
			HourRateError = string.Empty;
			StatusMessage = string.Empty;

			// What is in the database now: choosing the same value again saves nothing
			_saved [ ThemeService.SettingKey ] = theme.ToString();
			_saved [ CultureKey ] = SelectedRegion;
			_saved [ LanguageKey ] = SelectedLanguage;
			_saved [ HourRateKey ] = HourRateText;
		}
		finally
		{
			_isLoading = false;
			IsLoadingSettings = false;
		}
	}

	/// <summary>A theme is applied and saved as soon as it is chosen (KAN-309).</summary>
	partial void OnSelectedThemeChanged( string value )
	{
		if ( _isLoading )
			return;

		var theme = ThemeService.Parse( value );
		ApplyTheme( theme );
		_settingsService.Settings.Theme = theme.ToString();
		Persist( ThemeService.SettingKey, theme.ToString(), notify: false );
	}

	/// <summary>Region: applied to number and date formats and saved at once (KAN-350).</summary>
	partial void OnSelectedRegionChanged( string value )
	{
		if ( _isLoading )
			return;

		var region = NormalizeRegion( value );
		_settingsService.Settings.Culture = region;
		ApplyCulture( region, NormalizeLanguage( SelectedLanguage ) );
		Persist( CultureKey, region, notify: false );
	}

	/// <summary>Language: saved at once (KAN-350); the menu and this page are then rebuilt in the new language.</summary>
	partial void OnSelectedLanguageChanged( string value )
	{
		if ( _isLoading )
			return;

		var language = NormalizeLanguage( value );
		_settingsService.Settings.Language = language;
		ApplyCulture( NormalizeRegion( SelectedRegion ), language );
		Persist( LanguageKey, language, notify: true );
	}

	/// <summary>
	/// The hour rate field updates when it is left. A valid amount (zero or more) is shown in the standard notation and
	/// saved; anything else stays in the field with a message and is not saved (KAN-351).
	/// </summary>
	partial void OnHourRateTextChanged( string value )
	{
		if ( _isLoading )
			return;

		if ( !TryParseHourRate( value, out var rate ) )
		{
			HourRateError = Lang.SettingsHourRateInvalid;
			return;
		}

		HourRateError = string.Empty;
		HourRate = rate;
		_settingsService.Settings.HourRate = rate;

		var normalized = SettingsService.FormatSettingsDouble( rate );
		if ( normalized != value )
			HourRateText = normalized; // runs this method once more with the same amount
		else
			Persist( HourRateKey, normalized, notify: false );
	}

	/// <summary>An hour rate is a number of zero or more.</summary>
	internal static bool TryParseHourRate( string? text, out double rate ) =>
		SettingsService.TryParseSettingsDouble( text, out rate ) && rate >= 0 && !double.IsInfinity( rate );

	/// <summary>
	/// Queues the save of a setting. <paramref name="notify"/> tells the rest of the application after the save; only a
	/// language change needs that, because the menu is rebuilt and this page reopened in the new language. For the other
	/// settings that rebuild would throw away a click or the focus on this page (PR #82 review).
	/// </summary>
	private void Persist( string key, string value, bool notify )
	{
		_latest [ key ] = value;
		Interlocked.Increment( ref _pendingSaves );
		ObserveBackgroundTask( SaveLatestAsync( key, notify ) );
	}

	// Saves that are queued or running, and whether a language save asked for the rebuild once they are all done
	private int _pendingSaves;
	private bool _notifyWhenIdle;

	/// <summary>Saves the latest value of <paramref name="key"/>, after any save that is still running.</summary>
	private async Task SaveLatestAsync( string key, bool notify )
	{
		await _saveLock.WaitAsync();
		try
		{
			var value = _latest [ key ];
			if ( _saved.TryGetValue( key, out var saved ) && saved == value )
				return;

			try
			{
				await _settingsService.SaveSettingAsync( key, value );
				_saved [ key ] = value;
				StatusMessage = Lang.SettingsSavedMessage;
				if ( notify )
					_notifyWhenIdle = true;
			}
			catch ( Exception ex )
			{
				StatusMessage = $"{Lang.SettingsSaveFailedMessage}: {ex.Message}";
				RevertAfterFailedSave( key, value );
			}
		}
		finally
		{
			_saveLock.Release();

			// The rebuild reloads the settings from the database; it waits until every queued save is done, so it
			// cannot read an older value than the one just chosen (PR #82 review)
			if ( Interlocked.Decrement( ref _pendingSaves ) == 0 && _notifyWhenIdle )
			{
				_notifyWhenIdle = false;
				_settingsService.NotifySettingsChanged();
			}
		}
	}

	/// <summary>
	/// After a failed save of region or language, the choice and the applied culture go back to the value in the
	/// database, so what the page shows always matches what is stored (PR #82 review). A theme stays shown: the
	/// message says it is not saved. Nothing changes when a newer choice is already queued.
	/// </summary>
	private void RevertAfterFailedSave( string key, string failedValue )
	{
		if ( key is not (CultureKey or LanguageKey) || _latest [ key ] != failedValue || !_saved.TryGetValue( key, out var stored ) )
			return;

		_latest [ key ] = stored;
		_isLoading = true; // apply the stored value without saving it again
		try
		{
			if ( key == CultureKey )
			{
				SelectedRegion = stored;
				_settingsService.Settings.Culture = stored;
			}
			else
			{
				SelectedLanguage = stored;
				_settingsService.Settings.Language = stored;
			}
			ApplyCulture( NormalizeRegion( SelectedRegion ), NormalizeLanguage( SelectedLanguage ) );
		}
		finally
		{
			_isLoading = false;
		}
	}

	private static string NormalizeRegion( string? culture ) =>
		culture switch
		{
			"en-US" => "en-US",
			"en-GB" => "en-GB",
			_ => "nl-NL"
		};

	private static string NormalizeLanguage( string? language ) =>
		language?.ToUpperInvariant() switch
		{
			"EN" => "EN",
			"DE" => "DE",
			_ => "NL"
		};
}
