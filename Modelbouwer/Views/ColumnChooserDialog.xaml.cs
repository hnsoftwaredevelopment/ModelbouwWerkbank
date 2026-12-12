namespace Modelbouwer.Views;

/// <summary>Shows, hides and moves the columns of a list (KAN-307); the outcome comes from <see cref="ColumnChooserViewModel.BuildLayout"/>.</summary>
public partial class ColumnChooserDialog : Window
{
	public ColumnChooserDialog( ColumnChooserViewModel viewModel )
	{
		InitializeComponent();
		DataContext = viewModel;
	}

	private void ApplyClick( object sender, RoutedEventArgs e )
	{
		if ( DataContext is ColumnChooserViewModel { CanApply: true } )
			DialogResult = true;
	}
}
