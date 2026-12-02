using System.Windows.Interop;
using System.Windows.Media.Imaging;

namespace Modelbouwer.Views;

/// <summary>Asks what to do with unsaved changes, with buttons in the language of the settings (KAN-299).</summary>
public partial class UnsavedChangesWindow : Window
{
	public UnsavedChoice Choice { get; private set; } = UnsavedChoice.Cancel;

	public UnsavedChangesWindow( string message )
	{
		InitializeComponent();
		MessageText.Text = message;
		WarningIcon.Source = Imaging.CreateBitmapSourceFromHIcon(
			System.Drawing.SystemIcons.Warning.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions() );
	}

	private void SaveClick( object sender, RoutedEventArgs e ) => Close( UnsavedChoice.Save );

	private void DiscardClick( object sender, RoutedEventArgs e ) => Close( UnsavedChoice.Discard );

	private void Close( UnsavedChoice choice )
	{
		Choice = choice;
		DialogResult = true;
	}
}
