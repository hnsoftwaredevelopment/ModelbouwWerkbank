using System.Windows.Controls;

namespace Modelbouwer.Controls;

/// <summary>
/// KAN-377: picks a named view of a list straight from the toolbar. Shows "Standaard" (the standard layout) and the
/// saved views of the grid in <see cref="Target"/>; only visible for a list with views (Products, Stock).
/// </summary>
public class GridViewPicker : ContentControl
{
	public static readonly DependencyProperty TargetProperty = DependencyProperty.Register(
		nameof( Target ), typeof( DependencyObject ), typeof( GridViewPicker ),
		new PropertyMetadata( null, ( d, _ ) => ( (GridViewPicker)d ).Attach() ) );

	/// <summary>The grid with <see cref="GridColumns.KeyProperty"/> whose views are picked.</summary>
	public DependencyObject? Target
	{
		get => (DependencyObject?)GetValue( TargetProperty );
		set => SetValue( TargetProperty, value );
	}

	// A plain ComboBox inside, so it gets the theme of the app like every other ComboBox
	private readonly ComboBox _box = new()
	{
		MinWidth = 130,
		MaxWidth = 220,
		Height = 30,
		VerticalContentAlignment = VerticalAlignment.Center
	};

	private GridLayoutController? _controller;
	private bool _updating;

	public GridViewPicker()
	{
		Content = _box;
		Margin = new Thickness( 8, 0, 0, 0 );
		VerticalAlignment = VerticalAlignment.Center;
		Focusable = false;
		_box.ToolTip = Lang.GridViewPickerTooltip;
		_box.SelectionChanged += OnSelectionChanged;
		Visibility = Visibility.Collapsed;

		Loaded += ( _, _ ) =>
		{
			GridColumns.ControllerCreated += OnControllerCreated;
			Attach();
		};
		Unloaded += ( _, _ ) => GridColumns.ControllerCreated -= OnControllerCreated;
	}

	private void Attach() => Use( GridColumns.GetController( Target ) );

	private void OnControllerCreated( object? sender, GridLayoutController controller )
	{
		if ( ReferenceEquals( sender, Target ) )
			Use( controller );
	}

	private void Use( GridLayoutController? controller )
	{
		if ( ReferenceEquals( _controller, controller ) )
			return;

		if ( _controller != null )
			_controller.Changed -= OnLayoutChanged;
		_controller = controller;
		if ( _controller != null )
			_controller.Changed += OnLayoutChanged;

		Refresh();
	}

	private void OnLayoutChanged( object? sender, EventArgs e ) => Refresh();

	/// <summary>The names to show: "Standaard" first, then the saved views.</summary>
	internal static List<string> Names( GridLayoutSettings settings ) =>
		[ Lang.GridViewStandard, .. settings.Views.Select( v => v.Name ) ];

	private void Refresh()
	{
		_updating = true;
		try
		{
			Visibility = _controller?.AllowViews == true ? Visibility.Visible : Visibility.Collapsed;
			if ( _controller == null )
			{
				_box.ItemsSource = null;
				return;
			}

			var names = Names( _controller.Settings );
			if ( _box.ItemsSource is not List<string> shown || !shown.SequenceEqual( names, StringComparer.Ordinal ) )
				_box.ItemsSource = names;

			var active = _controller.Settings.FindView( _controller.Settings.ActiveView );
			_box.SelectedIndex = active == null ? 0 : _controller.Settings.Views.IndexOf( active ) + 1;
		}
		finally
		{
			_updating = false;
		}
	}

	private void OnSelectionChanged( object sender, SelectionChangedEventArgs e )
	{
		if ( _updating || _controller == null || _box.SelectedIndex < 0 )
			return;

		var name = _box.SelectedIndex == 0 ? null : _box.SelectedItem as string;
		_ = _controller.SelectViewAsync( name );
	}
}
