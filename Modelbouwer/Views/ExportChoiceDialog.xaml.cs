namespace Modelbouwer.Views;

/// <summary>Asks whether an export holds the visible columns of the list or all data of the items (KAN-378).</summary>
public partial class ExportChoiceDialog : Window
{
	/// <summary>The choice of the last export; the next export starts with it.</summary>
	internal static ExportColumns LastChoice { get; set; } = ExportColumns.Visible;

	/// <summary>Replaces the window in tests: returns the choice, or null for cancel.</summary>
	internal static Func<ExportColumns?>? AskOverride { get; set; }

	public ExportChoiceDialog()
	{
		InitializeComponent();
		VisibleOption.IsChecked = LastChoice == ExportColumns.Visible;
		AllOption.IsChecked = LastChoice == ExportColumns.All;
	}

	public ExportColumns Choice => AllOption.IsChecked == true ? ExportColumns.All : ExportColumns.Visible;

	/// <summary>The choice of the user, or null when the export was cancelled.</summary>
	public static ExportColumns? Ask( DependencyObject? owner )
	{
		if ( AskOverride != null )
			return AskOverride();

		var dialog = new ExportChoiceDialog { Owner = owner == null ? null : Window.GetWindow( owner ) };
		if ( dialog.ShowDialog() != true )
			return null;

		LastChoice = dialog.Choice;
		return dialog.Choice;
	}

	private void ExportClick( object sender, RoutedEventArgs e ) => DialogResult = true;
}
