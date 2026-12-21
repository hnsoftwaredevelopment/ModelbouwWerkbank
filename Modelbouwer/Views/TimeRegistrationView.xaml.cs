namespace Modelbouwer.Views;

public partial class TimeRegistrationView : UserControl
{
	public TimeRegistrationView( TimeRegistrationViewModel viewModel )
	{
		InitializeComponent();
		DataContext = viewModel;
	}

	private void WorktypeTree_SelectedItemChanged( object sender, RoutedPropertyChangedEventArgs<object> e )
	{
		if ( DataContext is TimeRegistrationViewModel viewModel && e.NewValue is WorkTypeModel worktype )
			viewModel.SelectWorktype( worktype );
	}

	private void ProductTree_SelectedItemChanged( object sender, RoutedPropertyChangedEventArgs<object> e )
	{
		if ( DataContext is TimeRegistrationViewModel viewModel && e.NewValue is ProductSelectionNodeModel node )
			viewModel.SelectProductNode( node );
	}

	/// <summary>Both save buttons (KAN-434): the field or grid cell being edited hands over its value first.</summary>
	private async void SaveButton_Click( object sender, RoutedEventArgs e )
	{
		try
		{
			Keyboard.ClearFocus();
			await Dispatcher.InvokeAsync( () => { }, System.Windows.Threading.DispatcherPriority.Background );

			if ( DataContext is TimeRegistrationViewModel viewModel )
				await viewModel.SaveFromViewAsync();
		}
		catch ( Exception ex )
		{
			AppMessageBox.Show( ex.Message, Lang.ExportGeneralFailedMessageboxTitle, MessageBoxButton.OK, MessageBoxImage.Error );
		}
	}
}