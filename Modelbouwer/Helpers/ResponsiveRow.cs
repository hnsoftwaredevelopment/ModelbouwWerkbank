using System.Windows.Controls;

namespace Modelbouwer.Helpers;

/// <summary>
/// A row of fields in a <see cref="Grid"/> whose last field (a comment, in the last, star-sized column) moves to a
/// line of its own over the full width when that column gets narrower than <see cref="LastChildMinWidthProperty"/>,
/// and moves back when there is room again (found by CodeRabbit in PR #80: at 1024 wide the comment kept 14 px).
/// The decision uses the width of the last column, which is the same whether the field is in it or not.
/// </summary>
public static class ResponsiveRow
{
	private const double LineGap = 12;

	public static readonly DependencyProperty LastChildMinWidthProperty = DependencyProperty.RegisterAttached(
		"LastChildMinWidth", typeof( double ), typeof( ResponsiveRow ), new PropertyMetadata( 0d, OnLastChildMinWidthChanged ) );

	public static double GetLastChildMinWidth( DependencyObject element ) => (double)element.GetValue( LastChildMinWidthProperty );
	public static void SetLastChildMinWidth( DependencyObject element, double value ) => element.SetValue( LastChildMinWidthProperty, value );

	// The state of a wrapped row, so the original place of the field can be restored
	private sealed record WrapState( int Column, Thickness Margin, int AddedRows );

	private static readonly DependencyProperty StateProperty = DependencyProperty.RegisterAttached(
		"State", typeof( WrapState ), typeof( ResponsiveRow ) );

	/// <summary>True when the last field is on its own line.</summary>
	public static bool IsWrapped( Grid grid ) => grid.GetValue( StateProperty ) is WrapState;

	/// <summary>Whether a last column of <paramref name="lastColumnWidth"/> is too narrow for the field.</summary>
	internal static bool ShouldWrap( double lastColumnWidth, double minWidth ) => minWidth > 0 && lastColumnWidth < minWidth;

	private static void OnLastChildMinWidthChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is not Grid grid )
			return;

		grid.SizeChanged -= OnSizeChanged;
		grid.Loaded -= OnLoaded;
		if ( e.NewValue is double width && width > 0 )
		{
			grid.SizeChanged += OnSizeChanged;
			grid.Loaded += OnLoaded;
		}
	}

	private static void OnLoaded( object sender, RoutedEventArgs e ) => Update( (Grid)sender );

	private static void OnSizeChanged( object sender, SizeChangedEventArgs e ) => Update( (Grid)sender );

	/// <summary>Puts the last field on its own line, or back in its column, depending on the current column width.</summary>
	public static void Update( Grid grid )
	{
		if ( grid.ColumnDefinitions.Count == 0 || grid.Children.Count == 0 || grid.Children [ grid.Children.Count - 1 ] is not FrameworkElement field )
			return;

		var wrap = ShouldWrap( grid.ColumnDefinitions [ grid.ColumnDefinitions.Count - 1 ].ActualWidth, GetLastChildMinWidth( grid ) );
		var state = grid.GetValue( StateProperty ) as WrapState;
		if ( wrap == ( state != null ) )
			return;

		if ( wrap )
		{
			var added = 0;
			if ( grid.RowDefinitions.Count == 0 )
			{
				grid.RowDefinitions.Add( new RowDefinition { Height = GridLength.Auto } );
				added++;
			}
			grid.RowDefinitions.Add( new RowDefinition { Height = GridLength.Auto } );
			added++;

			grid.SetValue( StateProperty, new WrapState( Grid.GetColumn( field ), field.Margin, added ) );
			Grid.SetRow( field, grid.RowDefinitions.Count - 1 );
			Grid.SetColumn( field, 0 );
			Grid.SetColumnSpan( field, grid.ColumnDefinitions.Count );
			field.Margin = new Thickness( field.Margin.Left, field.Margin.Top + LineGap, field.Margin.Right, field.Margin.Bottom );
		}
		else
		{
			Grid.SetRow( field, 0 );
			Grid.SetColumn( field, state!.Column );
			Grid.SetColumnSpan( field, 1 );
			field.Margin = state.Margin;
			for ( int i = 0; i < state.AddedRows; i++ )
				grid.RowDefinitions.RemoveAt( grid.RowDefinitions.Count - 1 );
			grid.ClearValue( StateProperty );
		}
	}
}
