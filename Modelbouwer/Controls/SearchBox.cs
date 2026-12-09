using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Modelbouwer.Controls;

/// <summary>
/// The search field of every screen (KAN-321): one rounded box with the magnifier on the left, the hint text (Tag) in
/// italics while empty, and the clear icon on the right once there is text. The clear icon empties the field itself,
/// so the binding on Text clears the screen's search; no command is needed.
/// </summary>
public class SearchBox : TextBox
{
	// The look is the implicit style in Resources\Styles\SearchBoxStyle.xaml

	private ButtonBase? _clear;

	public override void OnApplyTemplate()
	{
		if ( _clear != null )
			_clear.Click -= OnClear;

		base.OnApplyTemplate();

		_clear = GetTemplateChild( "PART_Clear" ) as ButtonBase;
		if ( _clear != null )
			_clear.Click += OnClear;
	}

	private void OnClear( object sender, RoutedEventArgs e )
	{
		Clear();
		Focus();
	}
}
