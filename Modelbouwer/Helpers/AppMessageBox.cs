namespace Modelbouwer.Helpers;

/// <summary>
/// Shows a message in the chosen theme (KAN-369), with the same calls and results as <see cref="MessageBox"/>.
/// Without a running application with its styles (unit tests, or a failure while the application starts) the
/// Windows message box is used, so a message is never lost.
/// </summary>
public static class AppMessageBox
{
	public static MessageBoxResult Show( string messageBoxText ) =>
		Show( null, messageBoxText, string.Empty, MessageBoxButton.OK, MessageBoxImage.None );

	public static MessageBoxResult Show( string messageBoxText, string caption ) =>
		Show( null, messageBoxText, caption, MessageBoxButton.OK, MessageBoxImage.None );

	public static MessageBoxResult Show( string messageBoxText, string caption, MessageBoxButton button ) =>
		Show( null, messageBoxText, caption, button, MessageBoxImage.None );

	public static MessageBoxResult Show( string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon ) =>
		Show( null, messageBoxText, caption, button, icon );

	public static MessageBoxResult Show( Window? owner, string messageBoxText, string caption, MessageBoxButton button, MessageBoxImage icon )
	{
		var app = Application.Current;
		if ( app == null || app.TryFindResource( "App.Dialog" ) is not Style )
			return Native( owner, messageBoxText, caption, button, icon );

		if ( !app.Dispatcher.CheckAccess() )
			return app.Dispatcher.Invoke( () => Show( owner, messageBoxText, caption, button, icon ) );

		MessageWindow window;
		try
		{
			window = new MessageWindow( messageBoxText, caption, button, icon );
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Themed message could not be made: {ex}" );
			return Native( owner, messageBoxText, caption, button, icon );
		}

		var parent = owner ?? ActiveWindow( app );
		if ( parent != null )
			window.Owner = parent;
		else
			window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

		window.ShowDialog();
		return window.Result;
	}

	/// <summary>
	/// KAN-402: a message with three answers of its own, mapped on Yes, No and Cancel; Esc or closing gives Cancel.
	/// Without the themed dialog the Windows message box asks the same with Yes, No and Cancel, and the message names
	/// the answers in <paramref name="nativeHint"/>.
	/// </summary>
	public static MessageBoxResult ShowChoice( string messageBoxText, string caption, MessageBoxImage icon,
		string yesText, string noText, string cancelText, string nativeHint )
	{
		var app = Application.Current;
		if ( app == null || app.TryFindResource( "App.Dialog" ) is not Style )
			return Native( null, $"{messageBoxText}\n\n{nativeHint}", caption, MessageBoxButton.YesNoCancel, icon );

		if ( !app.Dispatcher.CheckAccess() )
			return app.Dispatcher.Invoke( () => ShowChoice( messageBoxText, caption, icon, yesText, noText, cancelText, nativeHint ) );

		MessageWindow window;
		try
		{
			window = new MessageWindow( messageBoxText, caption,
			[
				new( yesText, MessageBoxResult.Yes, true, true, false ),
				new( noText, MessageBoxResult.No, false, false, false ),
				new( cancelText, MessageBoxResult.Cancel, false, false, true )
			], MessageBoxResult.Cancel, icon );
		}
		catch ( Exception ex )
		{
			Debug.WriteLine( $"Themed message could not be made: {ex}" );
			return Native( null, $"{messageBoxText}\n\n{nativeHint}", caption, MessageBoxButton.YesNoCancel, icon );
		}

		var parent = ActiveWindow( app );
		if ( parent != null )
			window.Owner = parent;
		else
			window.WindowStartupLocation = WindowStartupLocation.CenterScreen;

		window.ShowDialog();
		return window.Result;
	}

	/// <summary>The window the message belongs to: the active one (a dialog), else the main window when it is shown.</summary>
	private static Window? ActiveWindow( Application app )
	{
		var active = app.Windows.OfType<Window>().FirstOrDefault( w => w.IsActive && w.IsVisible );
		if ( active != null )
			return active;

		return app.MainWindow is { IsVisible: true } main ? main : null;
	}

	private static MessageBoxResult Native( Window? owner, string text, string caption, MessageBoxButton button, MessageBoxImage icon ) =>
		owner != null
			? MessageBox.Show( owner, text, caption, button, icon )
			: MessageBox.Show( text, caption, button, icon );
}
