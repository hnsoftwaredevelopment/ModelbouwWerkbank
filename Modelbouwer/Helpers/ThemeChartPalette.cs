using Syncfusion.UI.Xaml.Charts;

namespace Modelbouwer.Helpers;

/// <summary>
/// Chart colours of the active theme (KAN-343): App.Chart.1 to App.Chart.10 in every theme dictionary.
/// <see cref="IsEnabledProperty"/> gives a series (the doughnut charts) these colours and applies them again when
/// the theme changes. The column charts of <see cref="ProjectReportCharts"/> use the same keys as DynamicResource.
/// </summary>
public static class ThemeChartPalette
{
	public const int Count = 10;

	/// <summary>Resource key of series colour <paramref name="index"/> (0-based); after the last one it starts again.</summary>
	public static string Key( int index ) => $"App.Chart.{index % Count + 1}";

	public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
		"IsEnabled", typeof( bool ), typeof( ThemeChartPalette ), new PropertyMetadata( false, OnIsEnabledChanged ) );

	public static bool GetIsEnabled( DependencyObject element ) => (bool)element.GetValue( IsEnabledProperty );
	public static void SetIsEnabled( DependencyObject element, bool value ) => element.SetValue( IsEnabledProperty, value );

	/// <summary>The series colours of the active theme, as brushes; empty without a running application (tests).</summary>
	public static List<Brush> Brushes()
	{
		var brushes = new List<Brush>();
		if ( Application.Current is not { } app )
			return brushes;

		for ( int i = 0; i < Count; i++ )
		{
			if ( app.TryFindResource( Key( i ) ) is Brush brush )
				brushes.Add( brush );
		}
		return brushes;
	}

	private static void OnIsEnabledChanged( DependencyObject d, DependencyPropertyChangedEventArgs e )
	{
		if ( d is not ChartSeriesBase series || e.NewValue is not true )
			return;

		// A 3D series is not part of the visual tree, so it never raises Loaded: apply the colours right away
		// and follow theme switches through a weak reference, so the subscription does not keep the chart alive.
		Apply( series );

		var target = new WeakReference<ChartSeriesBase>( series );
		EventHandler? handler = null;
		handler = ( _, _ ) =>
		{
			if ( target.TryGetTarget( out var alive ) && GetIsEnabled( alive ) )
				alive.Dispatcher.Invoke( () => Apply( alive ) );
			else
				ThemeService.ThemeChanged -= handler;
		};
		ThemeService.ThemeChanged += handler;
	}

	private static void Apply( ChartSeriesBase series )
	{
		var brushes = Brushes();
		if ( brushes.Count == 0 )
			return;

		// The model needs its own Custom palette: a new ChartColorModel starts as Metro and then ignores CustomBrushes
		series.ColorModel = new ChartColorModel( ChartColorPalette.Custom ) { CustomBrushes = brushes };
		series.Palette = ChartColorPalette.Custom;
	}
}