using Modelbouwer.Mobile.Services;

namespace Modelbouwer.Mobile.Views;

public sealed class ConnectionPage : ContentPage
{
	private readonly Entry user = new() { Placeholder = "Tabletaccount (mbtab_…)", IsTextPredictionEnabled = false, IsSpellCheckEnabled = false };
	private readonly Entry passwordEntry = new() { IsPassword = true, Placeholder = "Wachtwoord" };
	private readonly Label status = new();
	private readonly VerticalStackLayout form = new() { Padding = 24, Spacing = 14 };

	public ConnectionPage()
	{
		Title = "Verbinding";
		var provision = new Button { Text = "Openbare tabletsleutel maken of kopiëren" };
		provision.Clicked += Provision;
		var save = new Button { Text = "Verbinding testen en opslaan" };
		var forget = new Button { Text = "Toegang op deze tablet wissen" };
		save.Clicked += Save;
		forget.Clicked += Forget;
		form.Add( new Label { Text = "Registreer je openbare sleutel bij de beheerder. Daarna verbindt de tablet zelf via SSH. Gebruik je een externe tunnel op poort 43353? Sla de sleutelstap dan over." } );
		form.Add( provision );
		form.Add( user );
		form.Add( passwordEntry );
		form.Add( save );
		form.Add( forget );
		form.Add( status );
		Content = new ScrollView { Content = form };
	}

	protected override void OnDisappearing()
	{
		passwordEntry.Text = string.Empty;
		base.OnDisappearing();
	}

	private async void Provision( object? sender, EventArgs args )
	{
		form.IsEnabled = false;
		try
		{
			var settings = MauiProgram.Services!.GetRequiredService<MobileDbConnectionSettings>();
			var publicKey = await settings.PublicKeyAsync();
			await Clipboard.Default.SetTextAsync( publicKey );
#if DEBUG
			await File.WriteAllTextAsync( Path.Combine( FileSystem.AppDataDirectory, "tablet.pub" ), publicKey );
#endif
			status.Text = "Openbare sleutel gekopieerd. Laat hem registreren voor deze tablet.";
		}
		catch ( Exception ) { status.Text = "Sleutel aanmaken of kopiëren is mislukt."; }
		finally { form.IsEnabled = true; }
	}

	private async void Save( object? sender, EventArgs args )
	{
		form.IsEnabled = false;
		try
		{
			var settings = MauiProgram.Services!.GetRequiredService<MobileDbConnectionSettings>();
			await settings.ConfigureAsync( user.Text?.Trim() ?? "", passwordEntry.Text ?? "" );
			status.Text = "Verbinding gecontroleerd en opgeslagen. Laad de database opnieuw.";
		}
		catch ( Exception )
		{
			status.Text = "Opslaan mislukt. Controleer tunnel, certificaat en tabletaccount.";
		}
		finally
		{
			passwordEntry.Text = string.Empty;
			form.IsEnabled = true;
		}
	}

	private async void Forget( object? sender, EventArgs args )
	{
		passwordEntry.Text = user.Text = string.Empty;
		try
		{
			await MauiProgram.Services!.GetRequiredService<MobileDbConnectionSettings>().ForgetAsync();
			status.Text = "Lokale toegang en sleutel gewist. Sluit de app. Laat bij verlies ook de servertoegang intrekken.";
		}
		catch ( Exception )
		{
			status.Text = "Wissen mislukt. Laat de servertoegang intrekken.";
		}
	}
}
