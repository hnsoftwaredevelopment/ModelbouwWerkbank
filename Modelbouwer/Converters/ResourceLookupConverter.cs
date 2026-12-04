namespace Modelbouwer.Converters;

/// <summary>Turns a resource key (such as an icon name from a view model) into the resource itself (KAN-315).</summary>
[ValueConversion( typeof( string ), typeof( object ) )]
public sealed class ResourceLookupConverter : IValueConverter
{
	public object? Convert( object? value, Type targetType, object? parameter, CultureInfo culture ) =>
		value is string key && !string.IsNullOrEmpty( key ) && Application.Current?.TryFindResource( key ) is { } resource
			? resource
			: DependencyProperty.UnsetValue;

	public object ConvertBack( object? value, Type targetType, object? parameter, CultureInfo culture ) =>
		throw new NotSupportedException();
}
