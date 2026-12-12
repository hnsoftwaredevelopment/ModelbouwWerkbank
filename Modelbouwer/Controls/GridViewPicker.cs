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

	/// <summary>
	/// The names to show: "Standaard" first, then the saved views. When the list differs from the standard layout or the
	/// chosen view, "Aangepast" comes on top and is shown, so Standaard or the view can be chosen again (PR #85 review).
	/// </summary>
	internal static List<string> Names( GridLayoutSettings settings, bool modified = false ) =>
		modified
			? [ Lang.GridViewModified, Lang.GridViewStandard, .. settings.Views.Select( v => v.Name ) ]
			: [ Lang.GridViewStandard, .. settings.Views.Select( v => v.Name ) ];

	/// <summary>Index of the item to show; <paramref name="activeIndex"/> is -1 for the standard layout.</summary>
	internal static int SelectedIndexFor( bool modified, int activeIndex ) => modified ? 0 : activeIndex + 1;

	/// <summary>The view an item stands for: null for Standaard, nothing to do for Aangepast.</summary>
	internal static (bool Choose, string? View) ChoiceAt( bool modified, int index, IReadOnlyList<string> names )
	{
		var offset = modified ? 1 : 0;
		if ( index < offset )
			return (false, null);
		return (true, index == offset ? null : names [ index ]);
	}

	private bool _modified;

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

			_modified = _controller.IsModified;
			var names = Names( _controller.Settings, _modified );
			if ( _box.ItemsSource is not List<string> shown || !shown.SequenceEqual( names, StringComparer.Ordinal ) )
				_box.ItemsSource = names;

			var active = _controller.Settings.FindView( _controller.Settings.ActiveView );
			_box.SelectedIndex = SelectedIndexFor( _modified, active == null ? -1 : _controller.Settings.Views.IndexOf( active ) );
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

		var (choose, view) = ChoiceAt( _modified, _box.SelectedIndex, (IReadOnlyList<string>)_box.ItemsSource );
		if ( choose )
			_ = _controller.SelectViewAsync( view );
	}
}
