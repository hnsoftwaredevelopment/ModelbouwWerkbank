using System.Collections.ObjectModel;
using System.Windows.Input;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Modelbouwer.Models;

/// <summary>
/// One entry of the navigation menu: a screen, or a group of screens that opens and closes (KAN-315).
/// </summary>
public partial class NavigationModel : ObservableObject
{
	/// <summary>Stable name, used to remember which groups are open.</summary>
	public string Key { get; init; } = "";

	public string NavigationItem { get; set; } = "";

	public string NavigationTooltip { get; set; } = "";

	/// <summary>Resource key of the line icon (a Geometry in NavigationLineIcons.xaml).</summary>
	public string IconKey { get; init; } = "";

	public ICommand? Command { get; set; }

	/// <summary>The screen this entry opens; the entry is shown as active while that screen is on display.</summary>
	public Type? ViewType { get; init; }

	public ObservableCollection<NavigationModel>? SubItems { get; set; }

	public bool IsGroup => SubItems is { Count: > 0 };

	[ObservableProperty] private bool isExpanded;
	[ObservableProperty] private bool isSelected;

	/// <summary>A closed group whose screen is on display is marked too, so the user still sees where he is.</summary>
	[ObservableProperty] private bool containsSelection;
}
