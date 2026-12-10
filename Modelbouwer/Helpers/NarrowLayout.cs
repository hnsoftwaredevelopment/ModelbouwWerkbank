using System.Windows.Controls;

namespace Modelbouwer.Helpers;

/// <summary>
/// Fields with an image beside them (Product and Project, KAN-333). On a Grid with three columns (fields, gap,
/// image) and two rows, <see cref="ThresholdProperty"/> moves the elements marked <see cref="MoveBelowProperty"/>
/// from the image column to the second row under the fields once the grid is narrower than the threshold, so the
/// fields get the full width. Wider again, everything goes back.
/// </summary>
public static class NarrowLayout
{
	public static readonly DependencyProperty ThresholdProperty = DependencyProperty.RegisterAttached(
		"Threshold", typeof( double ), typeof( NarrowLayout ), new PropertyMetadata( 0d, OnThresholdChanged ) );

	public static double GetThreshold( DependencyObject element ) => (double)element.GetValue( ThresholdProperty );
	public static void SetThreshold( DependencyObject element, double value ) => element.SetValue( ThresholdProperty, value );

	public static readonly DependencyProperty MoveBelowProperty = DependencyProperty.RegisterAttached(
		"MoveBelow", typeof( bool ), typeof( NarrowLayout ), new PropertyMetadata( false ) );

	public static bool GetMoveBelow( DependencyObject element ) => (bool)element.GetValue( MoveBelowProperty );
	public static void SetMoveBelow( DependencyObject element, bool value ) => element.SetValue( MoveBelowProperty, value );

	// The wide widths of the gap and image columns, to restore them
	private static readonly DependencyProperty WideWidthsProperty = DependencyProperty.RegisterAttached(
		"WideWidths", typeof( GridLength[] ), typeof( NarrowLayout ) );

	/// <summary>True when the grid is too narrow for the image beside the fields; 0 or no width yet means wide.</summary>
	internal static bool IsNarrow( double width, double threshold ) => threshold > 0 && width > 0 && width < threshold;

	private static void OnThresholdChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is not Grid grid )
			return;

		grid.SizeChanged -= OnSizeChanged;
		if ( e.NewValue is double threshold && threshold > 0 )
			grid.SizeChanged += OnSizeChanged;
	}

	private static void OnSizeChanged( object sender, SizeChangedEventArgs e )
	{
		if ( !e.WidthChanged || sender is not Grid grid || grid.ColumnDefinitions.Count < 3 || grid.RowDefinitions.Count < 2 )
			return;

		if ( grid.GetValue( WideWidthsProperty ) is not GridLength[] wide )
		{
			wide = [ grid.ColumnDefinitions [ 1 ].Width, grid.ColumnDefinitions [ 2 ].Width ];
			grid.SetValue( WideWidthsProperty, wide );
		}

		var narrow = IsNarrow( e.NewSize.Width, GetThreshold( grid ) );
		grid.ColumnDefinitions [ 1 ].Width = narrow ? new GridLength( 0 ) : wide [ 0 ];
		grid.ColumnDefinitions [ 2 ].Width = narrow ? new GridLength( 0 ) : wide [ 1 ];

		foreach ( UIElement child in grid.Children )
		{
			if ( child is not FrameworkElement element || !GetMoveBelow( element ) )
				continue;

			Grid.SetRow( element, narrow ? 1 : 0 );
			Grid.SetColumn( element, narrow ? 0 : 2 );
			element.HorizontalAlignment = narrow ? HorizontalAlignment.Left : HorizontalAlignment.Stretch;
			element.Margin = narrow ? new Thickness( 0, 0, 0, 16 ) : new Thickness( 0 );
		}
	}
}
