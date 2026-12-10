using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

using Syncfusion.UI.Xaml.Charts;

namespace Modelbouwer.Helpers;

/// <summary>One bar segment of a report chart; the tooltip shows <see cref="DisplayValue"/>.</summary>
public sealed record ReportChartPoint( string Category, double Value, string DisplayValue );

/// <summary>One series of a column chart. Stacked series of one chart are drawn on top of each other.</summary>
/// <remarks>KAN-343: ColorKey is the theme resource for the colour; Color is the fallback without a running application.</remarks>
public sealed record ReportChartSeries( string Label, Color Color, IReadOnlyList<ReportChartPoint> Points, bool Stacked = false, string? ColorKey = null );

/// <summary>
/// The column charts of the project reports, shared by Overzichten and the Grafieken tab of the project screen (KAN-151).
/// The data methods are plain code (testable without WPF); <see cref="ToChartSeries"/> turns them into Syncfusion series.
/// </summary>
public static class ProjectReportCharts
{
	internal static readonly Color MaterialColor = Color.FromRgb( 47, 128, 237 );
	/// <summary>Reserved for hours: not in <see cref="Palette"/>, so the hours series never shares a colour with a product series.</summary>
	internal static readonly Color HoursColor = Color.FromRgb( 30, 110, 60 );
	private static readonly Color OtherColor = Color.FromRgb( 111, 125, 142 );

	// Theme resources for the fixed colours (KAN-343)
	internal const string MaterialKey = "App.Chart.Material";
	internal const string HoursKey = "App.Chart.Hours";
	internal const string OtherKey = "App.Chart.Other";

	/// <summary>Number of products the declarations chart shows by name; the rest is grouped as "other".</summary>
	internal const int DeclarationTopProducts = 8;

	public static IReadOnlyList<ReportChartSeries> MonthYear( IEnumerable<TimeReportItemModel> monthYearHours )
	{
		var rows = monthYearHours
			.Where( item => item.Hours > 0 && item.SortOrder > 0 )
			.Select( item => new
			{
				Year = item.SortOrder / 100,
				Month = item.SortOrder % 100,
				item.Name,
				item.Hours
			} )
			.OrderBy( item => item.Year )
			.ThenBy( item => item.Month )
			.ToList();

		var years = rows.Select( item => item.Year ).Distinct().OrderBy( year => year ).ToArray();
		var monthNames = rows
			.GroupBy( item => item.Month )
			.ToDictionary( group => group.Key, group => group.First().Name.Split( ' ' ) [ 0 ] );

		var colors = Palette;
		var series = new List<ReportChartSeries>();
		foreach ( var (month, index) in Enumerable.Range( 1, 12 ).Where( month => rows.Any( item => item.Month == month ) ).Select( ( month, index ) => (month, index) ) )
		{
			var label = monthNames.TryGetValue( month, out var monthName ) ? monthName : month.ToString( CultureInfo.CurrentCulture );
			var points = years
				.Select( year => HoursPoint( year.ToString( CultureInfo.CurrentCulture ), rows.Where( item => item.Year == year && item.Month == month ).Sum( item => item.Hours ) ) )
				.ToList();
			series.Add( new ReportChartSeries( label, colors [ index % colors.Length ], points, ColorKey: ThemeChartPalette.Key( index ) ) );
		}

		return series;
	}

	public static IReadOnlyList<ReportChartSeries> Worktype( IEnumerable<TimeReportItemModel> worktypeHours )
	{
		var rows = worktypeHours.Where( item => item.Hours > 0 ).ToList();

		var groups = rows.Select( GroupOf ).Distinct().OrderBy( group => group ).ToArray();
		var worktypes = rows.Select( item => item.Name ).Distinct().OrderBy( name => name ).ToArray();

		var colors = Palette;
		return worktypes
			.Select( ( worktype, index ) => new ReportChartSeries(
				worktype,
				colors [ index % colors.Length ],
				groups.Select( group => HoursPoint( group, rows.Where( item => item.Name == worktype && GroupOf( item ) == group ).Sum( item => item.Hours ) ) ).ToList(),
				ColorKey: ThemeChartPalette.Key( index ) ) )
			.ToList();
	}

	/// <summary>
	/// Costs per work type group as a stack: material at the bottom, hours on top (KAN-151), so each bar shows the
	/// total and which part comes from hours and which from material. Without hours only the material series is shown.
	/// </summary>
	public static IReadOnlyList<ReportChartSeries> CostAllocation( IEnumerable<CostAllocationReportItemModel> lines, bool includeHoursInCosts )
	{
		var rows = lines.ToList();
		var groups = rows.Select( GroupOf ).Distinct().OrderBy( group => group ).ToArray();

		var series = new List<ReportChartSeries>
		{
			new( Lang.ProjectReportsMaterialCostsHeader, MaterialColor,
				groups.Select( group => CurrencyPoint( group, rows.Where( item => GroupOf( item ) == group ).Sum( item => item.MaterialCosts ) ) ).ToList(),
				Stacked: true, ColorKey: MaterialKey )
		};

		if ( includeHoursInCosts )
		{
			series.Add( new ReportChartSeries( Lang.ProjectReportsTimeCostsHeader, HoursColor,
				groups.Select( group => CurrencyPoint( group, rows.Where( item => GroupOf( item ) == group ).Sum( item => item.TimeCosts ) ) ).ToList(),
				Stacked: true, ColorKey: HoursKey ) );
		}

		return series;
	}

	/// <summary>
	/// Material costs per category, with the largest products by name and the rest as "other". When hours count,
	/// an extra bar shows the hour costs, so the chart total equals the total of the declarations (KAN-151).
	/// </summary>
	public static IReadOnlyList<ReportChartSeries> CostDeclarations( IEnumerable<CostDeclarationReportItemModel> lines, double hoursCosts )
	{
		var rows = lines.Where( item => item.TotalCosts > 0 ).ToList();
		var categories = rows.Select( item => item.CategoryName ).Distinct().OrderBy( category => category ).ToList();

		var hoursCategory = Lang.ProjectReportsHoursCategory;
		var showHours = hoursCosts > 0;
		List<string> allCategories = showHours ? [ .. categories, hoursCategory ] : categories;

		var topProducts = rows
			.GroupBy( item => item.ProductName )
			.Select( group => new { ProductName = group.Key, TotalCosts = group.Sum( item => item.TotalCosts ) } )
			.OrderByDescending( item => item.TotalCosts )
			.Take( DeclarationTopProducts )
			.Select( item => item.ProductName )
			.ToArray();

		var colors = Palette;
		var series = topProducts
			.Select( ( product, index ) => new ReportChartSeries(
				product,
				colors [ index % colors.Length ],
				allCategories.Select( category => CurrencyPoint( category, rows.Where( item => item.CategoryName == category && item.ProductName == product ).Sum( item => item.TotalCosts ) ) ).ToList(),
				ColorKey: ThemeChartPalette.Key( index ) ) )
			.ToList();

		var otherValues = allCategories
			.Select( category => rows.Where( item => item.CategoryName == category && !topProducts.Contains( item.ProductName ) ).Sum( item => item.TotalCosts ) )
			.ToArray();

		if ( otherValues.Any( value => value > 0 ) )
			series.Add( new ReportChartSeries( Lang.ProjectReportsOtherProducts, OtherColor, allCategories.Select( ( category, index ) => CurrencyPoint( category, otherValues [ index ] ) ).ToList(), ColorKey: OtherKey ) );

		if ( showHours )
			series.Add( new ReportChartSeries( Lang.ProjectReportsTimeCostsHeader, HoursColor, allCategories.Select( category => CurrencyPoint( category, category == hoursCategory ? hoursCosts : 0 ) ).ToList(), ColorKey: HoursKey ) );

		return series;
	}

	/// <summary>Turns chart data into Syncfusion column series (stacked where the data says so).</summary>
	public static ChartSeriesCollection ToChartSeries( IEnumerable<ReportChartSeries> series )
	{
		var collection = new ChartSeriesCollection();
		foreach ( var item in series )
		{
			XyDataSeries column = item.Stacked
				? new StackingColumnSeries { SegmentSpacing = 0.08 }
				: new ColumnSeries { SegmentSpacing = 0.08 };

			column.Label = item.Label;
			column.ItemsSource = item.Points;
			column.XBindingPath = nameof( ReportChartPoint.Category );
			column.YBindingPath = nameof( ReportChartPoint.Value );
			// The theme colour as DynamicResource, so the chart follows a theme switch (KAN-343)
			if ( item.ColorKey != null && Application.Current?.TryFindResource( item.ColorKey ) is Brush )
				column.SetResourceReference( ChartSeriesBase.InteriorProperty, item.ColorKey );
			else
				column.Interior = new SolidColorBrush( item.Color );
			column.EnableAnimation = true;
			column.AnimationDuration = TimeSpan.FromMilliseconds( 700 );
			column.ShowTooltip = true;
			column.TooltipTemplate = CreateBarTooltipTemplate();
			collection.Add( column );
		}

		return collection;
	}

	private static string GroupOf( TimeReportItemModel item ) =>
		string.IsNullOrWhiteSpace( item.WorktypeGroupName ) ? item.Name : item.WorktypeGroupName;

	private static string GroupOf( CostAllocationReportItemModel item ) =>
		string.IsNullOrWhiteSpace( item.WorktypeGroupName ) ? item.WorktypeName : item.WorktypeGroupName;

	private static ReportChartPoint HoursPoint( string category, double value ) =>
		new( category, value, value.ToString( "N2", CultureInfo.CurrentCulture ) );

	private static ReportChartPoint CurrencyPoint( string category, double value ) =>
		new( category, value, value.ToString( "C2", CultureInfo.CurrentCulture ) );

	internal static Color [] Palette =>
	[
		Color.FromRgb( 47, 128, 237 ),
		Color.FromRgb( 39, 174, 96 ),
		Color.FromRgb( 242, 153, 74 ),
		Color.FromRgb( 155, 81, 224 ),
		Color.FromRgb( 235, 87, 87 ),
		Color.FromRgb( 86, 204, 242 ),
		Color.FromRgb( 111, 207, 151 ),
		Color.FromRgb( 187, 107, 217 ),
		Color.FromRgb( 45, 156, 219 ),
		Color.FromRgb( 242, 201, 76 ),
		Color.FromRgb( 111, 125, 142 ),
		Color.FromRgb( 0, 150, 136 )
	];

	private static DataTemplate CreateBarTooltipTemplate()
	{
		var border = new FrameworkElementFactory( typeof( Border ) );
		border.SetValue( Border.PaddingProperty, new Thickness( 8, 6, 8, 6 ) );
		border.SetResourceReference( Border.BackgroundProperty, "App.Surface" );
		border.SetResourceReference( Border.BorderBrushProperty, "App.Border" );
		border.SetValue( Border.BorderThicknessProperty, new Thickness( 1 ) );
		border.SetValue( Border.CornerRadiusProperty, new CornerRadius( 3 ) );

		var stack = new FrameworkElementFactory( typeof( StackPanel ) );
		stack.SetValue( FrameworkElement.MinWidthProperty, 130d );

		var seriesLabel = new FrameworkElementFactory( typeof( TextBlock ) );
		seriesLabel.SetValue( TextBlock.FontWeightProperty, FontWeights.SemiBold );
		seriesLabel.SetResourceReference( TextBlock.ForegroundProperty, "App.Text" );
		seriesLabel.SetBinding( TextBlock.TextProperty, new Binding( "Series.Label" ) );
		stack.AppendChild( seriesLabel );

		var category = new FrameworkElementFactory( typeof( TextBlock ) );
		category.SetValue( FrameworkElement.MarginProperty, new Thickness( 0, 5, 0, 0 ) );
		category.SetResourceReference( TextBlock.ForegroundProperty, "App.TextMuted" );
		category.SetBinding( TextBlock.TextProperty, new Binding( "Item.Category" ) );
		stack.AppendChild( category );

		var value = new FrameworkElementFactory( typeof( TextBlock ) );
		value.SetValue( TextBlock.FontWeightProperty, FontWeights.SemiBold );
		value.SetResourceReference( TextBlock.ForegroundProperty, "App.Text" );
		value.SetBinding( TextBlock.TextProperty, new Binding( "Item.DisplayValue" ) );
		stack.AppendChild( value );

		border.AppendChild( stack );
		return new DataTemplate { VisualTree = border };
	}
}
