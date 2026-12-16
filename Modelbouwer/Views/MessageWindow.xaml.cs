using System.Windows.Controls;
using System.Windows.Shapes;

namespace Modelbouwer.Views;

/// <summary>
/// A message in the dialog style and the chosen theme (KAN-370); shown through <see cref="AppMessageBox"/>.
/// The buttons follow <see cref="MessageBoxButton"/> and the language of the settings; the result is the same
/// <see cref="MessageBoxResult"/> the Windows message box gives.
/// </summary>
public partial class MessageWindow : Window
{
	public MessageBoxResult Result { get; private set; }

	public MessageWindow( string message, string caption, MessageBoxButton button, MessageBoxImage icon )
		: this( message, caption, Buttons( button ), CloseResult( button ), icon )
	{
	}

	/// <summary>
	/// A message with buttons of its own (KAN-402), for a choice that Yes, No and Cancel do not name well.
	/// <paramref name="closeResult"/> is the answer when the window is closed without a button.
	/// </summary>
	internal MessageWindow( string message, string caption, IReadOnlyList<ButtonSpec> buttons, MessageBoxResult closeResult,
		MessageBoxImage icon )
	{
		InitializeComponent();
		Title = caption;
		CaptionText.Text = caption;
		CaptionText.Visibility = string.IsNullOrWhiteSpace( caption ) ? Visibility.Collapsed : Visibility.Visible;
		MessageText.Text = message;

		// Closing the window (title bar or Esc) gives the answer that does nothing
		Result = closeResult;
		ShowIcon( icon );
		foreach ( var spec in buttons )
			AddButton( spec );
	}

	/// <summary>A button of the message: its text, its result and whether Enter or Esc presses it.</summary>
	internal sealed record ButtonSpec( string Text, MessageBoxResult Result, bool IsPrimary, bool IsDefault, bool IsCancel );

	/// <summary>The buttons per kind, in the Windows order: the answer that acts first.</summary>
	internal static IReadOnlyList<ButtonSpec> Buttons( MessageBoxButton button ) => button switch
	{
		MessageBoxButton.OKCancel =>
		[
			new( Lang.DialogButtonOk, MessageBoxResult.OK, true, true, false ),
			new( Lang.DialogButtonCancel, MessageBoxResult.Cancel, false, false, true )
		],
		MessageBoxButton.YesNo =>
		[
			new( Lang.DialogButtonYes, MessageBoxResult.Yes, true, true, false ),
			new( Lang.DialogButtonNo, MessageBoxResult.No, false, false, true )
		],
		MessageBoxButton.YesNoCancel =>
		[
			new( Lang.DialogButtonYes, MessageBoxResult.Yes, true, true, false ),
			new( Lang.DialogButtonNo, MessageBoxResult.No, false, false, false ),
			new( Lang.DialogButtonCancel, MessageBoxResult.Cancel, false, false, true )
		],
		_ => [ new( Lang.DialogButtonOk, MessageBoxResult.OK, true, true, true ) ]
	};

	/// <summary>The result when the window is closed without a button: never Yes or OK where there is a choice.</summary>
	internal static MessageBoxResult CloseResult( MessageBoxButton button ) => button switch
	{
		MessageBoxButton.OK => MessageBoxResult.OK,
		MessageBoxButton.YesNo => MessageBoxResult.No,
		_ => MessageBoxResult.Cancel
	};

	/// <summary>Glyph and resource keys (background, glyph colour) per kind of message.</summary>
	internal static (string Glyph, string Background, string Foreground)? IconStyle( MessageBoxImage icon ) => icon switch
	{
		MessageBoxImage.Error => ("", "App.Danger", "App.Danger"),
		MessageBoxImage.Warning => ("", "App.Warning.Background", "App.Warning.Text"),
		MessageBoxImage.Question => ("", "App.AccentSoft", "App.Accent"),
		MessageBoxImage.Information => ("", "App.AccentSoft", "App.Accent"),
		_ => null
	};

	private void ShowIcon( MessageBoxImage icon )
	{
		if ( IconStyle( icon ) is not { } style )
		{
			IconHost.Visibility = Visibility.Collapsed;
			return;
		}

		IconGlyph.Text = style.Glyph;
		IconGlyph.SetResourceReference( TextBlock.ForegroundProperty, style.Foreground );
		IconBackground.SetResourceReference( Shape.FillProperty, style.Background );
		// An error has no soft background colour of its own: a light tint of the danger colour
		if ( icon == MessageBoxImage.Error )
			IconBackground.Opacity = 0.15;
	}

	private void AddButton( ButtonSpec spec )
	{
		var button = new Button
		{
			Content = spec.Text,
			IsDefault = spec.IsDefault,
			IsCancel = spec.IsCancel
		};
		button.SetResourceReference( StyleProperty, spec.IsPrimary ? "App.DialogPrimaryButton" : "App.DialogButton" );
		button.Click += ( _, _ ) =>
		{
			Result = spec.Result;
			DialogResult = true;
		};
		ButtonPanel.Children.Add( button );
		if ( spec.IsDefault )
			Loaded += ( _, _ ) => button.Focus();
	}
}
