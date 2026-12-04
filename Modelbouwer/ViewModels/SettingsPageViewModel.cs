using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

public partial class SettingsPageViewModel : AsyncObservableObject
{
	private readonly ISettingsService _settingsService;
	private bool _isLoading;

	public ObservableCollection<SettingsOption> RegionOptions { get; } = [ ];
	public ObservableCollection<SettingsOption> LanguageOptions { get; } = [ ];
	public ObservableCollection<SettingsOption> ThemeOptions { get; } = [ ];

	/// <summary>Applies a theme; replaced in tests, where there is no running application (KAN-309).</summary>
	internal Action<AppTheme> ApplyTheme { get; set; } = ThemeService.Apply;

	// Theme saves run one after another and always write the latest choice (KAN-309 review)
	private readonly SemaphoreSlim _themeSaveLock = new( 1, 1 );
	private AppTheme _latestTheme = AppTheme.Light;
	private AppTheme? _savedTheme;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( IsThemeChoiceEnabled ) )]
	private bool isLoadingSettings = true;

	/// <summary>The theme list is off while the settings load, so a choice cannot be overwritten by the load.</summary>
	public bool IsThemeChoiceEnabled => !IsLoadingSettings;

	[ObservableProperty] private string selectedTheme = nameof( AppTheme.Light );
	[ObservableProperty] private string selectedRegion = "nl-NL";
	[ObservableProperty] private string selectedLanguage = "NL";
	[ObservableProperty] private double hourRate = 15.00;
	[ObservableProperty] private string hourRateText = "15,00";
	[ObservableProperty] private bool hasUnsavedChanges;
	[ObservableProperty] private bool isSaving;
	[ObservableProperty] private string statusMessage = string.Empty;

	public IAsyncRelayCommand SaveSettingsCommand { get; }
	public IAsyncRelayCommand ReloadSettingsCommand { get; }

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

		SaveSettingsCommand = new AsyncRelayCommand( SaveSettingsAsync, CanSaveSettings );
		// A manual reload also shows the stored theme, so the list and the screen never differ
		ReloadSettingsCommand = new AsyncRelayCommand( () => LoadSettingsAsync( applyTheme: true ) );

		ObserveBackgroundTask( LoadSettingsAsync( applyTheme: false ) );
	}

	private async Task LoadSettingsAsync( bool applyTheme )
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
			_latestTheme = theme;
			_savedTheme = theme;
			if ( applyTheme )
				ApplyTheme( theme );
			HourRate = _settingsService.Settings.HourRate;
			HourRateText = SettingsService.FormatSettingsDouble( HourRate );
			StatusMessage = string.Empty;
			HasUnsavedChanges = false;
		}
		finally
		{
			_isLoading = false;
			IsLoadingSettings = false;
		}
	}

	private async Task SaveSettingsAsync()
	{
		if ( IsSaving )
			return;

		IsSaving = true;
		try
		{
			var normalizedRegion = NormalizeRegion( SelectedRegion );
			var normalizedLanguage = NormalizeLanguage( SelectedLanguage );
			if ( SettingsService.TryParseSettingsDouble( HourRateText, out var parsedHourRate ) )
				HourRate = parsedHourRate;

			var normalizedHourRate = SettingsService.FormatSettingsDouble( HourRate );
			HourRateText = normalizedHourRate;

			await _settingsService.SaveSettingAsync( "Culture", normalizedRegion );
			await _settingsService.SaveSettingAsync( "Language", normalizedLanguage );
			await _settingsService.SaveSettingAsync( "HourRate", normalizedHourRate );

			_settingsService.Settings.Culture = normalizedRegion;
			_settingsService.Settings.Language = normalizedLanguage;
			_settingsService.Settings.HourRate = HourRate;

			App.ApplyCulture( normalizedRegion, normalizedLanguage );
			HasUnsavedChanges = false;
			StatusMessage = Lang.SettingsSavedMessage;
			_settingsService.NotifySettingsChanged();
		}
		catch ( Exception ex )
		{
			StatusMessage = $"{Lang.SettingsSaveFailedMessage}: {ex.Message}";
		}
		finally
		{
			IsSaving = false;
		}
	}

	/// <summary>A theme is applied and saved as soon as it is chosen, without the save button (KAN-309).</summary>
	partial void OnSelectedThemeChanged( string value )
	{
		if ( _isLoading )
			return;

		var theme = ThemeService.Parse( value );
		ApplyTheme( theme );
		_settingsService.Settings.Theme = theme.ToString();
		_latestTheme = theme;
		ObserveBackgroundTask( SaveLatestThemeAsync() );
	}

	/// <summary>
	/// Saves the most recent choice. Saves wait for each other, so quick switches (Dark, then Sepia) can never end
	/// with an older choice in the database.
	/// </summary>
	private async Task SaveLatestThemeAsync()
	{
		await _themeSaveLock.WaitAsync();
		try
		{
			var theme = _latestTheme;
			if ( theme == _savedTheme )
				return;

			await _settingsService.SaveSettingAsync( ThemeService.SettingKey, theme.ToString() );
			_savedTheme = theme;
		}
		catch ( Exception ex )
		{
			// The theme is already shown; tell the user it will not be there after a restart
			StatusMessage = $"{Lang.SettingsSaveFailedMessage}: {ex.Message}";
		}
		finally
		{
			_themeSaveLock.Release();
		}
	}

	partial void OnSelectedRegionChanged( string value ) => MarkDirty();
	partial void OnSelectedLanguageChanged( string value ) => MarkDirty();
	partial void OnHourRateChanged( double value ) => MarkDirty();
	partial void OnHourRateTextChanged( string value ) => MarkDirty();
	partial void OnIsSavingChanged( bool value ) => SaveSettingsCommand.NotifyCanExecuteChanged();
	partial void OnHasUnsavedChangesChanged( bool value ) => SaveSettingsCommand.NotifyCanExecuteChanged();

	private bool CanSaveSettings() => HasUnsavedChanges && !IsSaving;

	private void MarkDirty()
	{
		if ( _isLoading )
			return;

		HasUnsavedChanges = true;
		StatusMessage = string.Empty;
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