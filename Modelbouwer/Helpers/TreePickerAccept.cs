using System.Windows.Input;

using Syncfusion.UI.Xaml.TreeGrid;

namespace Modelbouwer.Helpers;

/// <summary>
/// Lets a picker take a row from its tree directly: a double-click on a row, or Enter on the selected row, selects that
/// row and closes the picker, without the extra click on the select button.
/// </summary>
public static class TreePickerAccept
{
	/// <param name="tree">The tree of the picker.</param>
	/// <param name="accept">Selects the given item in the view model and closes the picker.</param>
	public static void Attach( SfTreeGrid tree, Action<object> accept )
	{
		tree.CellDoubleTapped += ( _, e ) =>
		{
			if ( e.Node?.Item is { } item )
				accept( item );
		};

		tree.PreviewKeyDown += ( _, e ) =>
		{
			if ( e.Key != Key.Enter || tree.SelectedItem is not { } item )
				return;

			e.Handled = true;
			accept( item );
		};
	}
}
