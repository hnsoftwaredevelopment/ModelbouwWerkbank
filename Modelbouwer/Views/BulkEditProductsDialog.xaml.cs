namespace Modelbouwer.Views;

/// <summary>Changes several products at once (KAN-373); the changes come from <see cref="BulkEditProductsViewModel.BuildChanges"/>.</summary>
public partial class BulkEditProductsDialog : Window
{
	public BulkEditProductsDialog( BulkEditProductsViewModel viewModel )
	{
		InitializeComponent();
		DataContext = viewModel;
	}

	private void ApplyClick( object sender, RoutedEventArgs e )
	{
		if ( DataContext is BulkEditProductsViewModel { CanApply: true } )
			DialogResult = true;
	}
}
