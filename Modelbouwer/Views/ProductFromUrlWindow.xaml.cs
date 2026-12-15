namespace Modelbouwer.Views;

/// <summary>Product from the URL of a web shop (KAN-303).</summary>
public partial class ProductFromUrlWindow : Window
{
	private readonly ProductFromUrlViewModel _viewModel;

	public ProductFromUrlResult? Result { get; private set; }

	public ProductFromUrlWindow( ProductFromUrlViewModel viewModel )
	{
		InitializeComponent();
		DataContext = _viewModel = viewModel;
		Loaded += ( _, _ ) => UrlBox.Focus();
	}

	private void AcceptClick( object sender, RoutedEventArgs e )
	{
		var (result, error) = _viewModel.CreateResult();
		if ( result == null )
		{
			// CreateResult always gives the reason when there is no result
			AppMessageBox.Show( this, error ?? string.Empty, Lang.generalMessageboxWarningTitle, MessageBoxButton.OK, MessageBoxImage.Warning );
			return;
		}

		Result = result;
		DialogResult = true;
	}
}
