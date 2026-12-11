namespace Modelbouwer.UnitTests.ViewModels;

[TestClass]
public class SettingsPageViewModelTests
{
	[TestMethod]
	public async Task Constructor_WhenLoadSettingsFails_StoresAsyncError()
	{
		var expected = new InvalidOperationException( "Unable to load settings." );
		var settingsService = new Mock<ISettingsService>();
		settingsService
			.Setup( service => service.LoadSettingsAsync() )
			.Returns( Task.FromException( expected ) );

		var viewModel = new SettingsPageViewModel( settingsService.Object );

		await WaitUntilAsync( () => ReferenceEquals( expected, viewModel.LastAsyncError ) );
		Assert.AreSame( expected, viewModel.LastAsyncError );
	}

	[TestMethod]
	public async Task Constructor_WhenLoadSettingsSucceeds_AppliesSettings()
	{
		var settings = new AppSettings
		{
			Culture = "en-US",
			Language = "EN",
			HourRate = 17.5
		};
		var settingsService = new Mock<ISettingsService>();
		settingsService.Setup( service => service.Settings ).Returns( settings );
		settingsService.Setup( service => service.LoadSettingsAsync() ).Returns( Task.CompletedTask );

		var viewModel = new SettingsPageViewModel( settingsService.Object );

		await WaitUntilAsync( () => viewModel.SelectedRegion == "en-US" );
		Assert.AreEqual( "en-US", viewModel.SelectedRegion );
		Assert.AreEqual( "EN", viewModel.SelectedLanguage );
		Assert.AreEqual( 17.5, viewModel.HourRate );
		Assert.AreEqual( "17,50", viewModel.HourRateText );
		Assert.AreEqual( string.Empty, viewModel.HourRateError );
	}

	// ---- KAN-349: settings are saved without a save button ----

	[TestMethod]
	public async Task Loading_SavesNothing()
	{
		var (_, service, _, _) = await CreateAsync();

		service.Verify( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ), Times.Never );
	}

	[TestMethod]
	public async Task ChoosingARegion_AppliesAndSavesIt()
	{
		var (vm, service, settings, cultures) = await CreateAsync();

		vm.SelectedRegion = "en-US";
		await WaitUntilAsync( () => vm.StatusMessage == Lang.SettingsSavedMessage );

		service.Verify( s => s.SaveSettingAsync( SettingsPageViewModel.CultureKey, "en-US" ), Times.Once );
		// PR #82 review: no rebuild of the menu and this page, which would throw away the next click
		service.Verify( s => s.NotifySettingsChanged(), Times.Never );
		Assert.AreEqual( "en-US", settings.Culture );
		CollectionAssert.AreEqual( new [ ] { "en-US/NL" }, cultures );
	}

	[TestMethod]
	public async Task ChoosingALanguage_SavesIt()
	{
		var (vm, service, settings, cultures) = await CreateAsync();

		vm.SelectedLanguage = "DE";
		await WaitUntilAsync( () => vm.StatusMessage == Lang.SettingsSavedMessage );

		service.Verify( s => s.SaveSettingAsync( SettingsPageViewModel.LanguageKey, "DE" ), Times.Once );
		service.Verify( s => s.NotifySettingsChanged(), Times.Once, "The menu is rebuilt in the new language." );
		Assert.AreEqual( "DE", settings.Language );
		CollectionAssert.AreEqual( new [ ] { "nl-NL/DE" }, cultures );
	}

	[TestMethod]
	public async Task QuickRegionChanges_EndWithTheLastChoiceSaved()
	{
		var (vm, service, _, _) = await CreateAsync();
		var saved = new List<string>();
		var firstSave = new TaskCompletionSource();
		service.Setup( s => s.SaveSettingAsync( SettingsPageViewModel.CultureKey, It.IsAny<string>() ) )
			.Returns( async ( string _, string value ) =>
			{
				if ( saved.Count == 0 )
					await firstSave.Task; // the first save is slow
				saved.Add( value );
			} );

		vm.SelectedRegion = "en-US";
		vm.SelectedRegion = "en-GB";
		firstSave.SetResult();
		await WaitUntilAsync( () => saved.LastOrDefault() == "en-GB" );
		await Task.Delay( 50 );

		Assert.AreEqual( "en-GB", saved.Last(), string.Join( ",", saved ) );
	}

	[TestMethod]
	public async Task ValidHourRate_IsShownInTheStandardNotationAndSaved()
	{
		var (vm, service, settings, _) = await CreateAsync();

		vm.HourRateText = "18,5";
		await WaitUntilAsync( () => vm.StatusMessage == Lang.SettingsSavedMessage );

		Assert.AreEqual( "18,50", vm.HourRateText );
		Assert.AreEqual( 18.5, vm.HourRate );
		Assert.AreEqual( 18.5, settings.HourRate );
		Assert.AreEqual( string.Empty, vm.HourRateError );
		service.Verify( s => s.SaveSettingAsync( SettingsPageViewModel.HourRateKey, "18,50" ), Times.Once );
		service.Verify( s => s.NotifySettingsChanged(), Times.Never, "Leaving the field must not rebuild the page (PR #82 review)." );
	}

	[TestMethod]
	public async Task InvalidHourRate_StaysInTheFieldWithAMessageAndIsNotSaved()
	{
		foreach ( var text in new [ ] { "abc", "-5", "" } )
		{
			var (vm, service, settings, _) = await CreateAsync();

			vm.HourRateText = text;
			await Task.Delay( 30 );

			Assert.AreEqual( text, vm.HourRateText, "The input stays, so it can be corrected." );
			Assert.AreEqual( Lang.SettingsHourRateInvalid, vm.HourRateError, text );
			Assert.AreEqual( 15d, settings.HourRate, text );
			service.Verify( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ), Times.Never, text );
		}
	}

	[TestMethod]
	public async Task CorrectedHourRate_ClearsTheMessage()
	{
		var (vm, _, _, _) = await CreateAsync();

		vm.HourRateText = "abc";
		vm.HourRateText = "20";
		await WaitUntilAsync( () => vm.StatusMessage == Lang.SettingsSavedMessage );

		Assert.AreEqual( string.Empty, vm.HourRateError );
		Assert.AreEqual( "20,00", vm.HourRateText );
	}

	[TestMethod]
	public async Task SameHourRateAgain_IsNotSavedAgain()
	{
		var (vm, service, _, _) = await CreateAsync();

		vm.HourRateText = "15";
		await Task.Delay( 50 );

		Assert.AreEqual( "15,00", vm.HourRateText );
		service.Verify( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ), Times.Never );
	}

	[TestMethod]
	public async Task SaveFailure_IsShown()
	{
		var (vm, service, _, _) = await CreateAsync();
		service.Setup( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ) ).ThrowsAsync( new InvalidOperationException( "database weg" ) );

		vm.SelectedLanguage = "EN";
		await WaitUntilAsync( () => vm.StatusMessage.Contains( "database weg" ) );

		StringAssert.StartsWith( vm.StatusMessage, Lang.SettingsSaveFailedMessage );
	}

	[TestMethod]
	public async Task FailedLanguageSave_PutsTheChoiceAndTheLanguageBack()
	{
		// PR #82 review: the page must not show Dutch while the application runs in English
		var (vm, service, settings, cultures) = await CreateAsync();
		service.Setup( s => s.SaveSettingAsync( SettingsPageViewModel.LanguageKey, It.IsAny<string>() ) ).ThrowsAsync( new InvalidOperationException( "database weg" ) );

		vm.SelectedLanguage = "EN";
		await WaitUntilAsync( () => vm.StatusMessage.Contains( "database weg" ) );

		Assert.AreEqual( "NL", vm.SelectedLanguage );
		Assert.AreEqual( "NL", settings.Language );
		CollectionAssert.AreEqual( new [ ] { "nl-NL/EN", "nl-NL/NL" }, cultures );
		service.Verify( s => s.NotifySettingsChanged(), Times.Never );
	}

	[TestMethod]
	public async Task FailedRegionSave_PutsTheChoiceAndTheFormatsBack()
	{
		var (vm, service, settings, cultures) = await CreateAsync();
		service.Setup( s => s.SaveSettingAsync( SettingsPageViewModel.CultureKey, It.IsAny<string>() ) ).ThrowsAsync( new InvalidOperationException( "database weg" ) );

		vm.SelectedRegion = "en-GB";
		await WaitUntilAsync( () => vm.StatusMessage.Contains( "database weg" ) );

		Assert.AreEqual( "nl-NL", vm.SelectedRegion );
		Assert.AreEqual( "nl-NL", settings.Culture );
		CollectionAssert.AreEqual( new [ ] { "en-GB/NL", "nl-NL/NL" }, cultures );
		service.Verify( s => s.SaveSettingAsync( SettingsPageViewModel.CultureKey, It.IsAny<string>() ), Times.Once, "The old value is not saved again." );
	}

	[TestMethod]
	public async Task LanguageChange_RebuildsOnlyAfterTheQueuedSavesAreDone()
	{
		// PR #82 review: a rebuild during a queued hour rate save could read the old rate back from the database
		var (vm, service, _, _) = await CreateAsync();
		var order = new List<string>();
		var slowLanguage = new TaskCompletionSource();
		service.Setup( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ) )
			.Returns( async ( string key, string _ ) =>
			{
				if ( key == SettingsPageViewModel.LanguageKey )
					await slowLanguage.Task;
				lock ( order ) order.Add( key );
			} );
		service.Setup( s => s.NotifySettingsChanged() ).Callback( () => { lock ( order ) order.Add( "rebuild" ); } );

		vm.SelectedLanguage = "EN";
		vm.HourRateText = "20";
		slowLanguage.SetResult();
		await WaitUntilAsync( () => { lock ( order ) return order.Contains( "rebuild" ); } );
		await Task.Delay( 50 );

		CollectionAssert.AreEqual( new [ ] { SettingsPageViewModel.LanguageKey, SettingsPageViewModel.HourRateKey, "rebuild" }, order );
	}

	[TestMethod]
	public void HourRate_ZeroOrMoreIsValid()
	{
		Assert.IsTrue( SettingsPageViewModel.TryParseHourRate( "0", out _ ) );
		Assert.IsTrue( SettingsPageViewModel.TryParseHourRate( "12,75", out var rate ) );
		Assert.AreEqual( 12.75, rate );
		Assert.IsFalse( SettingsPageViewModel.TryParseHourRate( "-0,01", out _ ) );
		Assert.IsFalse( SettingsPageViewModel.TryParseHourRate( null, out _ ) );
	}

	[TestMethod]
	public void SettingsView_HasNoSaveOrReloadButton()
	{
		var source = LoadSource( "Modelbouwer", "Views", "SettingsView.xaml" );

		Assert.IsFalse( source.Contains( "SaveSettingsCommand" ) );
		Assert.IsFalse( source.Contains( "ReloadSettingsCommand" ) );
	}

	private static async Task<(SettingsPageViewModel Vm, Mock<ISettingsService> Service, AppSettings Settings, List<string> Cultures)> CreateAsync()
	{
		var settings = new AppSettings { Culture = "nl-NL", Language = "NL", HourRate = 15, Theme = "Light" };
		var service = new Mock<ISettingsService>();
		service.Setup( s => s.Settings ).Returns( settings );
		service.Setup( s => s.LoadSettingsAsync() ).Returns( Task.CompletedTask );
		service.Setup( s => s.SaveSettingAsync( It.IsAny<string>(), It.IsAny<string>() ) ).Returns( Task.CompletedTask );
		var cultures = new List<string>();
		var vm = new SettingsPageViewModel( service.Object )
		{
			ApplyTheme = _ => { },
			ApplyCulture = ( region, language ) => cultures.Add( $"{region}/{language}" )
		};
		await WaitUntilAsync( () => vm.IsThemeChoiceEnabled );
		return (vm, service, settings, cultures);
	}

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

	private static string LoadSource( params string [ ] relativeSegments )
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
		{
			directory = Directory.GetParent( directory )?.FullName;
		}

		var repositoryRoot = directory ?? throw new DirectoryNotFoundException( "Could not locate repository root." );
		var path = Path.Combine( [ repositoryRoot, .. relativeSegments ] );

		return File.ReadAllText( path );
	}
}
