using System.Windows;
using System.Windows.Markup;
using System.Windows.Media;

namespace Modelbouwer.UnitTests.Services;

/// <summary>KAN-309: theme choice, the theme dictionaries and saving the theme in the settings.</summary>
[TestClass]
public class ThemeServiceTests
{
	[TestMethod]
	[DataRow( "Dark", AppTheme.Dark )]
	[DataRow( "darkred", AppTheme.DarkRed )]
	[DataRow( " Sepia ", AppTheme.Sepia )]
	[DataRow( "", AppTheme.Light )]
	[DataRow( null, AppTheme.Light )]
	[DataRow( "Purple", AppTheme.Light )]
	[DataRow( "42", AppTheme.Light )]
	public void Parse_GivesLightForUnknownValues( string? value, AppTheme expected )
	{
		Assert.AreEqual( expected, ThemeService.Parse( value ) );
	}

	[TestMethod]
	public void OnlyTheDarkThemeUsesFluentDark()
	{
		foreach ( var theme in Enum.GetValues<AppTheme>() )
			Assert.AreEqual( theme == AppTheme.Dark ? "FluentDark" : "FluentLight", ThemeService.GetSyncfusionTheme( theme ), theme.ToString() );
	}

	[TestMethod]
	public void DictionaryUri_PointsToTheThemeFile()
	{
		Assert.AreEqual( "pack://application:,,,/Modelbouwer;component/Resources/Theme/Themes/DarkGreen.xaml",
			ThemeService.GetDictionaryUri( AppTheme.DarkGreen ).OriginalString );
	}

	[TestMethod]
	public void ReplaceThemeDictionary_ReplacesTheThemeAndKeepsTheRest()
	{
		var resources = new ResourceDictionary();
		var styles = new ResourceDictionary();
		var oldTheme = new ResourceDictionary();
		SetSource( oldTheme, "Resources/Theme/Themes/Light.xaml" );
		resources.MergedDictionaries.Add( styles );
		resources.MergedDictionaries.Add( oldTheme );
		var newTheme = new ResourceDictionary();
		SetSource( newTheme, "Resources/Theme/Themes/Dark.xaml" );

		ThemeService.ReplaceThemeDictionary( resources, newTheme );

		Assert.AreEqual( 2, resources.MergedDictionaries.Count );
		Assert.AreSame( styles, resources.MergedDictionaries [ 0 ] );
		Assert.AreSame( newTheme, resources.MergedDictionaries [ 1 ] );
	}

	[TestMethod]
	public void EveryThemeHasTheSameKeysAsLight()
	{
		var light = LoadTheme( AppTheme.Light );
		var lightKeys = light.Keys.Cast<object>().Select( k => k.ToString() ).ToHashSet();

		foreach ( var theme in Enum.GetValues<AppTheme>() )
		{
			var dictionary = LoadTheme( theme );
			var keys = dictionary.Keys.Cast<object>().Select( k => k.ToString() ).ToHashSet();
			CollectionAssert.AreEquivalent( lightKeys.ToList(), keys.ToList(), theme.ToString() );
			Assert.AreEqual( theme.ToString(), dictionary [ "App.ThemeName" ] );
			Assert.AreEqual( ThemeService.GetSyncfusionTheme( theme ), dictionary [ "App.SyncfusionTheme" ] );
		}
	}

	/// <summary>Text on the accent colour (buttons) and normal text on the page must stay readable: WCAG contrast 4.5:1.</summary>
	[TestMethod]
	public void EveryThemeHasReadableText()
	{
		foreach ( var theme in Enum.GetValues<AppTheme>() )
		{
			var d = LoadTheme( theme );
			AssertContrast( d, "App.Text", "App.Background", theme );
			AssertContrast( d, "App.Text", "App.Surface", theme );
			AssertContrast( d, "App.TextMuted", "App.Surface", theme );
			AssertContrast( d, "App.OnAccent", "App.Accent", theme );
			AssertContrast( d, "Nav.Text", "Nav.Background", theme );
			AssertContrast( d, "Nav.GroupText", "Nav.Background", theme );
			AssertContrast( d, "Nav.ActiveText", "Nav.ActiveBackground", theme );
			AssertContrast( d, "App.Warning.Text", "App.Warning.Background", theme );
		}
	}

	[TestMethod]
	public async Task ChoosingATheme_AppliesAndSavesItWithoutTheSaveButton()
	{
		var (vm, service, settings, applied) = await CreateSettingsAsync();

		vm.SelectedTheme = "Sepia";
		await WaitUntilAsync( () => service.Invocations.Any( i => i.Method.Name == nameof( ISettingsService.SaveSettingAsync ) ) );

		service.Verify( s => s.SaveSettingAsync( ThemeService.SettingKey, "Sepia" ), Times.Once );
		Assert.AreEqual( "Sepia", settings.Theme );
		CollectionAssert.AreEqual( new [ ] { AppTheme.Sepia }, applied );
		Assert.IsFalse( vm.HasUnsavedChanges, "Nothing is left to save." );
		Assert.IsFalse( vm.SaveSettingsCommand.CanExecute( null ) );
	}

	[TestMethod]
	public async Task ChoosingATheme_WhenSavingFails_ShowsWhy()
	{
		var (vm, service, _, applied) = await CreateSettingsAsync();
		service.Setup( s => s.SaveSettingAsync( ThemeService.SettingKey, It.IsAny<string>() ) ).ThrowsAsync( new InvalidOperationException( "database weg" ) );

		vm.SelectedTheme = "Dark";
		await WaitUntilAsync( () => vm.StatusMessage.Contains( "database weg" ) );

		CollectionAssert.AreEqual( new [ ] { AppTheme.Dark }, applied, "The theme is shown even when it could not be saved." );
	}

	[TestMethod]
	public async Task LoadingSettings_ShowsTheSavedThemeWithoutApplyingItAgain()
	{
		var (vm, service, _, applied) = await CreateSettingsAsync( "DarkGreen" );

		Assert.AreEqual( "DarkGreen", vm.SelectedTheme );
		Assert.AreEqual( 0, applied.Count );
		service.Verify( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ), Times.Never );
	}

	[TestMethod]
	public async Task QuickThemeSwitches_AlwaysEndWithTheLastChoiceSaved()
	{
		var (vm, service, _, _) = await CreateSettingsAsync();
		var saved = new List<string>();
		var firstSave = new TaskCompletionSource();
		service.Setup( s => s.SaveSettingAsync( ThemeService.SettingKey, It.IsAny<string>() ) )
			.Returns( async ( string _, string value ) =>
			{
				if ( saved.Count == 0 )
					await firstSave.Task; // the first save is slow
				saved.Add( value );
			} );

		vm.SelectedTheme = "Dark";
		vm.SelectedTheme = "Sepia";
		firstSave.SetResult();
		await WaitUntilAsync( () => saved.LastOrDefault() == "Sepia" );
		await Task.Delay( 50 );

		Assert.AreEqual( "Sepia", saved.Last(), string.Join( ",", saved ) );
	}

	[TestMethod]
	public async Task Reload_AppliesTheStoredThemeWithoutSavingIt()
	{
		var (vm, service, settings, applied) = await CreateSettingsAsync( "Blue" );

		await vm.ReloadSettingsCommand.ExecuteAsync( null );

		CollectionAssert.AreEqual( new [ ] { AppTheme.Blue }, applied );
		service.Verify( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ), Times.Never );
	}

	[TestMethod]
	public async Task ThemeList_IsOffWhileTheSettingsLoad()
	{
		var load = new TaskCompletionSource();
		var service = new Mock<ISettingsService>();
		service.Setup( s => s.Settings ).Returns( new AppSettings { Theme = "Dark" } );
		service.Setup( s => s.LoadSettingsAsync() ).Returns( load.Task );
		var vm = new SettingsPageViewModel( service.Object ) { ApplyTheme = _ => { } };

		Assert.IsFalse( vm.IsThemeChoiceEnabled );
		load.SetResult();
		await WaitUntilAsync( () => vm.IsThemeChoiceEnabled );
		Assert.AreEqual( "Dark", vm.SelectedTheme );
	}

	private static async Task<(SettingsPageViewModel Vm, Mock<ISettingsService> Service, AppSettings Settings, List<AppTheme> Applied)> CreateSettingsAsync( string theme = "Light" )
	{
		var settings = new AppSettings { Theme = theme };
		var service = new Mock<ISettingsService>();
		service.Setup( s => s.Settings ).Returns( settings );
		service.Setup( s => s.LoadSettingsAsync() ).Returns( Task.CompletedTask );
		service.Setup( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ) ).Returns( Task.CompletedTask );
		var applied = new List<AppTheme>();
		var vm = new SettingsPageViewModel( service.Object ) { ApplyTheme = applied.Add };
		await WaitUntilAsync( () => vm.SelectedTheme == theme && !vm.HasUnsavedChanges );
		await Task.Delay( 20 );
		return (vm, service, settings, applied);
	}

	private static void AssertContrast( ResourceDictionary d, string foreground, string background, AppTheme theme )
	{
		var ratio = Contrast( ( (SolidColorBrush)d [ foreground ] ).Color, ( (SolidColorBrush)d [ background ] ).Color );
		Assert.IsTrue( ratio >= 4.5, $"{theme}: {foreground} on {background} has contrast {ratio:0.00}, needs 4.5." );
	}

	private static double Contrast( Color a, Color b )
	{
		static double Channel( byte c ) { var s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow( ( s + 0.055 ) / 1.055, 2.4 ); }
		static double Luminance( Color c ) => 0.2126 * Channel( c.R ) + 0.7152 * Channel( c.G ) + 0.0722 * Channel( c.B );
		var (l1, l2) = (Luminance( a ), Luminance( b ));
		return ( Math.Max( l1, l2 ) + 0.05 ) / ( Math.Min( l1, l2 ) + 0.05 );
	}

	private static ResourceDictionary LoadTheme( AppTheme theme )
	{
		var path = Path.Combine( RepositoryRoot(), "Modelbouwer", "Resources", "Theme", "Themes", $"{theme}.xaml" );
		using var stream = File.OpenRead( path );
		return (ResourceDictionary)XamlReader.Load( stream );
	}

	private static string RepositoryRoot()
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
			directory = Directory.GetParent( directory )?.FullName;
		return directory ?? throw new DirectoryNotFoundException( "Could not locate repository root." );
	}

	/// <summary>Sets Source without loading it: tests run without a WPF application, so pack URIs cannot be resolved.</summary>
	private static void SetSource( ResourceDictionary dictionary, string relative ) =>
		typeof( ResourceDictionary ).GetField( "_source", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance )!
			.SetValue( dictionary, new Uri( relative, UriKind.Relative ) );

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 2 ) );
		while ( !condition() )
		{
			if ( timeout.IsCancellationRequested )
				Assert.Fail( "Condition was not met before timeout." );
			await Task.Delay( 10 );
		}
	}
}
