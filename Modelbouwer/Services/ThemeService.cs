using System.Windows.Media;

using Syncfusion.SfSkinManager;
using Syncfusion.Themes.FluentDark.WPF;
using Syncfusion.Themes.FluentLight.WPF;

namespace Modelbouwer.Services;

/// <summary>The colour themes the user can choose in the settings (KAN-309).</summary>
public enum AppTheme
{
	Light,
	Dark,
	Blue,
	DarkRed,
	DarkGreen,
	Sepia
}

/// <summary>
/// Applies a theme: swaps the app's colour dictionary (Resources\Theme\Themes\*.xaml) and sets the Syncfusion Fluent
/// theme with the theme's accent colour. Screens use the colour keys with DynamicResource, so a switch shows at once.
/// </summary>
public static class ThemeService
{
	public const string SettingKey = "Theme";
	internal const string ThemeFolder = "Resources/Theme/Themes/";
	internal const string FluentLight = "FluentLight";
	internal const string FluentDark = "FluentDark";

	public static AppTheme Current { get; private set; } = AppTheme.Light;

	/// <summary>An unknown or empty value gives the light theme, so an old or damaged setting never blocks the start.</summary>
	public static AppTheme Parse( string? value ) =>
		Enum.TryParse<AppTheme>( value?.Trim(), ignoreCase: true, out var theme ) && Enum.IsDefined( theme ) ? theme : AppTheme.Light;

	public static Uri GetDictionaryUri( AppTheme theme ) =>
		new( $"pack://application:,,,/Modelbouwer;component/{ThemeFolder}{theme}.xaml", UriKind.Absolute );

	/// <summary>The Syncfusion theme a colour theme is built on: only the dark theme uses Fluent Dark.</summary>
	public static string GetSyncfusionTheme( AppTheme theme ) => theme == AppTheme.Dark ? FluentDark : FluentLight;

	internal static bool IsThemeDictionary( ResourceDictionary dictionary ) =>
		dictionary.Source?.OriginalString.Contains( ThemeFolder, StringComparison.OrdinalIgnoreCase ) == true;

	/// <summary>Replaces the theme dictionary in <paramref name="resources"/>, or adds it when there is none yet.</summary>
	internal static void ReplaceThemeDictionary( ResourceDictionary resources, ResourceDictionary theme )
	{
		var dictionaries = resources.MergedDictionaries;
		for ( var i = 0; i < dictionaries.Count; i++ )
		{
			if ( IsThemeDictionary( dictionaries [ i ] ) )
			{
				dictionaries [ i ] = theme;
				return;
			}
		}

		dictionaries.Add( theme );
	}

	public static void Apply( AppTheme theme )
	{
		if ( Application.Current is not { } app )
			return;

		var dictionary = new ResourceDictionary { Source = GetDictionaryUri( theme ) };
		ReplaceThemeDictionary( app.Resources, dictionary );
		ApplySyncfusionTheme( GetSyncfusionTheme( theme ), dictionary );
		Current = theme;
		ThemeChanged?.Invoke( null, EventArgs.Empty );
	}

	/// <summary>
	/// Raised after a theme is applied. For colours that are not a DynamicResource, such as the palette of the
	/// doughnut charts (KAN-343).
	/// </summary>
	public static event EventHandler? ThemeChanged;

	private static void ApplySyncfusionTheme( string name, ResourceDictionary colours )
	{
		var accent = colours [ "App.Accent" ] as Brush;
		var onAccent = colours [ "App.OnAccent" ] as Brush;
		var font = new FontFamily( "Segoe UI Variable Text, Segoe UI" );

		if ( name == FluentDark )
			SfSkinManager.RegisterThemeSettings( name, new FluentDarkThemeSettings { PrimaryBackground = accent, PrimaryForeground = onAccent, FontFamily = font, BodyFontSize = 14 } );
		else
			SfSkinManager.RegisterThemeSettings( name, new FluentLightThemeSettings { PrimaryBackground = accent, PrimaryForeground = onAccent, FontFamily = font, BodyFontSize = 14 } );

		SfSkinManager.ApplyThemeAsDefaultStyle = true;
		SfSkinManager.ApplicationTheme = new Theme( name );
	}
}
