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

	/// <summary>A click on a tick also selects its row, so the arrows move that column (PR #85 review).</summary>
	private void SelectRow( object sender, MouseButtonEventArgs e )
	{
		if ( sender is FrameworkElement { DataContext: ColumnChoice choice } && DataContext is ColumnChooserViewModel viewModel )
			viewModel.SelectedItem = choice;
	}

	/// <summary>
	/// On a low screen the list gets shorter, so the buttons below stay in sight; the window stays within the screen
	/// (PR #85 review).
	/// </summary>
	private void FitOnScreen( object sender, RoutedEventArgs e )
	{
		var area = SystemParameters.WorkArea;
		var overflow = ActualHeight - area.Height;
		if ( overflow > 0 )
		{
			ColumnList.MaxHeight = Math.Max( 120, ColumnList.ActualHeight - overflow - 8 );
			UpdateLayout();
		}

		if ( Top + ActualHeight > area.Bottom )
			Top = Math.Max( area.Top, area.Bottom - ActualHeight );
		if ( Top < area.Top )
			Top = area.Top;
	}
}
