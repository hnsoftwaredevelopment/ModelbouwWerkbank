using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Modelbouwer.Controls;

/// <summary>
/// Page layout of the master data screens in the new style (KAN-321): a header with breadcrumb, title and search;
/// the list in a card on the left (the content) under the standard icon toolbar (new, delete, import, CSV and Excel
/// export) and the details of the selected item in a card on the right, with Save. The buttons use the generic commands of EntityPageViewModel
/// (AddCommand, DeleteCommand, SaveCommand, SearchText, ClearSearchCommand), so every screen gets the same behaviour.
/// </summary>
public class MasterDataPage : ContentControl
{
	// The look is the implicit style in Resources\Styles\MasterDataPageStyle.xaml

	#region Texts
	public static readonly DependencyProperty BreadcrumbProperty = DependencyProperty.Register( nameof( Breadcrumb ), typeof( string ), typeof( MasterDataPage ) );
	public string? Breadcrumb { get => (string?)GetValue( BreadcrumbProperty ); set => SetValue( BreadcrumbProperty, value ); }

	public static readonly DependencyProperty PageTitleProperty = DependencyProperty.Register( nameof( PageTitle ), typeof( string ), typeof( MasterDataPage ) );
	public string? PageTitle { get => (string?)GetValue( PageTitleProperty ); set => SetValue( PageTitleProperty, value ); }

	public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register( nameof( Subtitle ), typeof( string ), typeof( MasterDataPage ) );
	public string? Subtitle { get => (string?)GetValue( SubtitleProperty ); set => SetValue( SubtitleProperty, value ); }

	/// <summary>Name of the items for the counter under the list, such as "Merken".</summary>
	public static readonly DependencyProperty CountLabelProperty = DependencyProperty.Register( nameof( CountLabel ), typeof( string ), typeof( MasterDataPage ) );
	public string? CountLabel { get => (string?)GetValue( CountLabelProperty ); set => SetValue( CountLabelProperty, value ); }

	/// <summary>Heading of the detail card, usually the name of the selected item.</summary>
	public static readonly DependencyProperty DetailTitleProperty = DependencyProperty.Register( nameof( DetailTitle ), typeof( string ), typeof( MasterDataPage ) );
	public string? DetailTitle { get => (string?)GetValue( DetailTitleProperty ); set => SetValue( DetailTitleProperty, value ); }

	/// <summary>Tooltip of the "new" button in the toolbar.</summary>
	public static readonly DependencyProperty NewButtonToolTipProperty = DependencyProperty.Register( nameof( NewButtonToolTip ), typeof( string ), typeof( MasterDataPage ) );
	public string? NewButtonToolTip { get => (string?)GetValue( NewButtonToolTipProperty ); set => SetValue( NewButtonToolTipProperty, value ); }

	/// <summary>Icon of the "new" button; the tree screens use the "new on the same level" icon.</summary>
	public static readonly DependencyProperty NewIconStyleProperty = DependencyProperty.Register( nameof( NewIconStyle ), typeof( Style ), typeof( MasterDataPage ) );
	public Style? NewIconStyle { get => (Style?)GetValue( NewIconStyleProperty ); set => SetValue( NewIconStyleProperty, value ); }
	#endregion

	#region List
	/// <summary>Shows "12 of 61" under the list; off for the tree screens, where the grid counts no visible rows.</summary>
	public static readonly DependencyProperty ShowCountProperty = DependencyProperty.Register( nameof( ShowCount ), typeof( bool ), typeof( MasterDataPage ), new PropertyMetadata( true ) );
	public bool ShowCount { get => (bool)GetValue( ShowCountProperty ); set => SetValue( ShowCountProperty, value ); }

	/// <summary>
	/// A wide detail card for screens with tabs, such as Product and Supplier (KAN-330): list 40%, detail 60%. The detail
	/// does not scroll as a whole then; each tab scrolls its own content.
	/// </summary>
	public static readonly DependencyProperty WideDetailProperty = DependencyProperty.Register( nameof( WideDetail ), typeof( bool ), typeof( MasterDataPage ), new PropertyMetadata( false ) );
	public bool WideDetail { get => (bool)GetValue( WideDetailProperty ); set => SetValue( WideDetailProperty, value ); }

	/// <summary>
	/// KAN-384: items of this screen only have a name; they are added and renamed in the list itself (see
	/// <see cref="Helpers.InlineEdit"/>). Hides the detail card and shows a Rename button before Delete.
	/// </summary>
	public static readonly DependencyProperty InlineEditingProperty = DependencyProperty.Register( nameof( InlineEditing ), typeof( bool ), typeof( MasterDataPage ), new PropertyMetadata( false ) );
	public bool InlineEditing { get => (bool)GetValue( InlineEditingProperty ); set => SetValue( InlineEditingProperty, value ); }

	/// <summary>Command of the "new" button; the style sets it to the screen's AddCommand.</summary>
	public static readonly DependencyProperty NewCommandProperty = DependencyProperty.Register( nameof( NewCommand ), typeof( ICommand ), typeof( MasterDataPage ) );
	public ICommand? NewCommand { get => (ICommand?)GetValue( NewCommandProperty ); set => SetValue( NewCommandProperty, value ); }

	/// <summary>Buttons in front of the toolbar, followed by a separator, such as open and close all for the tree screens (KAN-385).</summary>
	public static readonly DependencyProperty LeadingToolbarProperty = DependencyProperty.Register( nameof( LeadingToolbar ), typeof( object ), typeof( MasterDataPage ) );
	public object? LeadingToolbar { get => GetValue( LeadingToolbarProperty ); set => SetValue( LeadingToolbarProperty, value ); }

	/// <summary>Buttons right after "new" and before "delete", such as "new sub item" for the tree screens (KAN-385).</summary>
	public static readonly DependencyProperty NewToolbarProperty = DependencyProperty.Register( nameof( NewToolbar ), typeof( object ), typeof( MasterDataPage ) );
	public object? NewToolbar { get => GetValue( NewToolbarProperty ); set => SetValue( NewToolbarProperty, value ); }

	/// <summary>Extra buttons at the end of the toolbar, after a separator, such as the web import of the products.</summary>
	public static readonly DependencyProperty ListToolbarProperty = DependencyProperty.Register( nameof( ListToolbar ), typeof( object ), typeof( MasterDataPage ) );
	public object? ListToolbar { get => GetValue( ListToolbarProperty ); set => SetValue( ListToolbarProperty, value ); }

	/// <summary>Placeholder of the search field; tree screens explain that only opened branches are searched.</summary>
	public static readonly DependencyProperty SearchPlaceholderProperty = DependencyProperty.Register( nameof( SearchPlaceholder ), typeof( string ), typeof( MasterDataPage ) );
	public string? SearchPlaceholder { get => (string?)GetValue( SearchPlaceholderProperty ); set => SetValue( SearchPlaceholderProperty, value ); }
	#endregion

	#region Detail
	/// <summary>The fields of the selected item, shown in the card on the right.</summary>
	public static readonly DependencyProperty DetailProperty = DependencyProperty.Register( nameof( Detail ), typeof( object ), typeof( MasterDataPage ) );
	public object? Detail { get => GetValue( DetailProperty ); set => SetValue( DetailProperty, value ); }

	#endregion

	#region Import and export
	public static readonly RoutedEvent ImportClickEvent = EventManager.RegisterRoutedEvent( nameof( ImportClick ), RoutingStrategy.Bubble, typeof( RoutedEventHandler ), typeof( MasterDataPage ) );
	public event RoutedEventHandler ImportClick { add => AddHandler( ImportClickEvent, value ); remove => RemoveHandler( ImportClickEvent, value ); }

	public static readonly RoutedEvent CsvExportClickEvent = EventManager.RegisterRoutedEvent( nameof( CsvExportClick ), RoutingStrategy.Bubble, typeof( RoutedEventHandler ), typeof( MasterDataPage ) );
	public event RoutedEventHandler CsvExportClick { add => AddHandler( CsvExportClickEvent, value ); remove => RemoveHandler( CsvExportClickEvent, value ); }

	public static readonly RoutedEvent ExcelExportClickEvent = EventManager.RegisterRoutedEvent( nameof( ExcelExportClick ), RoutingStrategy.Bubble, typeof( RoutedEventHandler ), typeof( MasterDataPage ) );
	public event RoutedEventHandler ExcelExportClick { add => AddHandler( ExcelExportClickEvent, value ); remove => RemoveHandler( ExcelExportClickEvent, value ); }

	private ButtonBase? _import, _csv, _excel, _columns;
	private GridViewPicker? _viewPicker;

	protected override void OnContentChanged( object oldContent, object newContent )
	{
		base.OnContentChanged( oldContent, newContent );
		if ( _viewPicker != null ) _viewPicker.Target = newContent as DependencyObject;
	}

	public override void OnApplyTemplate()
	{
		if ( _import != null ) _import.Click -= OnImport;
		if ( _csv != null ) _csv.Click -= OnCsv;
		if ( _excel != null ) _excel.Click -= OnExcel;
		if ( _columns != null ) _columns.Click -= OnColumns;

		base.OnApplyTemplate();

		_import = GetTemplateChild( "PART_Import" ) as ButtonBase;
		_csv = GetTemplateChild( "PART_ExportCsv" ) as ButtonBase;
		_excel = GetTemplateChild( "PART_ExportExcel" ) as ButtonBase;
		_columns = GetTemplateChild( "PART_Columns" ) as ButtonBase;

		if ( _import != null ) _import.Click += OnImport;
		if ( _csv != null ) _csv.Click += OnCsv;
		if ( _excel != null ) _excel.Click += OnExcel;
		if ( _columns != null ) _columns.Click += OnColumns;
		_viewPicker = GetTemplateChild( "PART_ViewPicker" ) as GridViewPicker;
		if ( _viewPicker != null ) _viewPicker.Target = Content as DependencyObject;

		if ( _toolbarButtons != null ) _toolbarButtons.SizeChanged -= OnToolbarSizeChanged;
		SizeChanged -= OnToolbarSizeChanged;
		_toolbar = GetTemplateChild( "PART_Toolbar" ) as Grid;
		_toolbarButtons = GetTemplateChild( "PART_ToolbarButtons" ) as FrameworkElement;
		_search = GetTemplateChild( "PART_Search" ) as FrameworkElement;
		_listColumn = GetTemplateChild( "ListColumn" ) as ColumnDefinition;
		if ( _toolbarButtons != null ) _toolbarButtons.SizeChanged += OnToolbarSizeChanged;
		SizeChanged += OnToolbarSizeChanged;
	}
	#endregion

	#region Search position (KAN-330)
	/// <summary>Smallest width of the search field next to the buttons, including its left margin.</summary>
	internal const double SearchMinWidth = 12 + 132;

	/// <summary>Card border (1 + 1) and toolbar padding (10 + 10) between the list column and the toolbar content.</summary>
	private const double ToolbarChrome = 22;

	private Grid? _toolbar;
	private FrameworkElement? _toolbarButtons, _search;
	private ColumnDefinition? _listColumn;

	/// <summary>True when the buttons and the search field do not fit next to each other in this width.</summary>
	internal static bool SearchNeedsOwnRow( double toolbarWidth, double buttonsWidth ) =>
		toolbarWidth > 0 && buttonsWidth + SearchMinWidth > toolbarWidth;

	/// <summary>
	/// The search field stands right of the buttons; when the list is too narrow for both it moves to a row of its own
	/// under the buttons, so it never falls outside the card.
	/// </summary>
	private void OnToolbarSizeChanged( object sender, SizeChangedEventArgs e )
	{
		if ( _toolbar == null || _toolbarButtons == null || _search == null || _listColumn == null || _toolbar.ColumnDefinitions.Count < 3 )
			return;

		// The list column, not the toolbar: a grid is never laid out narrower than its content, the column is
		var available = _listColumn.ActualWidth - ToolbarChrome;
		var ownRow = SearchNeedsOwnRow( available, _toolbarButtons.DesiredSize.Width );
		var searchColumn = _toolbar.ColumnDefinitions [ 2 ];
		if ( ownRow )
		{
			searchColumn.MinWidth = 0;
			Grid.SetRow( _search, 1 );
			Grid.SetColumn( _search, 0 );
			Grid.SetColumnSpan( _search, 3 );
			// Exactly the visible width: the buttons row (for example with the import status) can make the grid wider
			_search.Width = Math.Max( 0, available );
			_search.HorizontalAlignment = HorizontalAlignment.Left;
			_search.Margin = new Thickness( 0, 6, 0, 0 );
		}
		else if ( Grid.GetRow( _search ) != 0 )
		{
			searchColumn.MinWidth = SearchMinWidth - 12;
			Grid.SetRow( _search, 0 );
			Grid.SetColumn( _search, 2 );
			Grid.SetColumnSpan( _search, 1 );
			_search.ClearValue( WidthProperty );
			_search.HorizontalAlignment = HorizontalAlignment.Stretch;
			_search.Margin = new Thickness( 12, 0, 0, 0 );
		}
	}

	private void OnImport( object sender, RoutedEventArgs e ) => RaiseEvent( new RoutedEventArgs( ImportClickEvent, this ) );
	private void OnCsv( object sender, RoutedEventArgs e ) => RaiseEvent( new RoutedEventArgs( CsvExportClickEvent, this ) );
	private void OnExcel( object sender, RoutedEventArgs e ) => RaiseEvent( new RoutedEventArgs( ExcelExportClickEvent, this ) );

	/// <summary>The column window of the list in this page (KAN-307).</summary>
	private void OnColumns( object sender, RoutedEventArgs e ) => GridColumns.OpenChooser( Content as DependencyObject );
	#endregion
}
