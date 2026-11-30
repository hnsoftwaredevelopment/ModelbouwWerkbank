namespace Modelbouwer.Converters;

/// <summary>
/// Shows how often an item is used (KAN-149). Values: the item id and the view model's usage counts by id.
/// New items (id 0) show nothing; known items without usages show 0.
/// </summary>
public class UsageCountConverter : IMultiValueConverter
{
	public object Convert( object [] values, Type targetType, object parameter, CultureInfo culture )
	{
		if ( values.Length < 2 || values [ 0 ] is not int id || id == 0 )
			return string.Empty;

		var count = values [ 1 ] is IReadOnlyDictionary<int, int> counts && counts.TryGetValue( id, out var value ) ? value : 0;
		return count.ToString( culture );
	}

	public object [] ConvertBack( object value, Type [] targetTypes, object parameter, CultureInfo culture ) => throw new NotSupportedException();
}
