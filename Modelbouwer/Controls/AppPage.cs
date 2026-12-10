using System.Windows.Controls;

namespace Modelbouwer.Controls;

/// <summary>
/// Page in the new style for screens that are not a list with details (KAN-336), such as stock, orders and receipts:
/// a header with breadcrumb, title and subtitle, a "not saved" badge on the right, and the content below. The content
/// arranges its own cards (App.Card). The look is the implicit style in Resources\Styles\AppPageStyle.xaml.
/// </summary>
public class AppPage : ContentControl
{
	public static readonly DependencyProperty BreadcrumbProperty = DependencyProperty.Register( nameof( Breadcrumb ), typeof( string ), typeof( AppPage ) );
	public string? Breadcrumb { get => (string?)GetValue( BreadcrumbProperty ); set => SetValue( BreadcrumbProperty, value ); }

	public static readonly DependencyProperty PageTitleProperty = DependencyProperty.Register( nameof( PageTitle ), typeof( string ), typeof( AppPage ) );
	public string? PageTitle { get => (string?)GetValue( PageTitleProperty ); set => SetValue( PageTitleProperty, value ); }

	public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register( nameof( Subtitle ), typeof( string ), typeof( AppPage ) );
	public string? Subtitle { get => (string?)GetValue( SubtitleProperty ); set => SetValue( SubtitleProperty, value ); }

	/// <summary>Shows the "not saved" badge in the header; bind it to the screen's HasUnsavedChanges.</summary>
	public static readonly DependencyProperty ShowUnsavedProperty = DependencyProperty.Register( nameof( ShowUnsaved ), typeof( bool ), typeof( AppPage ) );
	public bool ShowUnsaved { get => (bool)GetValue( ShowUnsavedProperty ); set => SetValue( ShowUnsavedProperty, value ); }

	/// <summary>Extra content right in the header, before the badge (for example an order selection).</summary>
	public static readonly DependencyProperty HeaderContentProperty = DependencyProperty.Register( nameof( HeaderContent ), typeof( object ), typeof( AppPage ) );
	public object? HeaderContent { get => GetValue( HeaderContentProperty ); set => SetValue( HeaderContentProperty, value ); }
}
