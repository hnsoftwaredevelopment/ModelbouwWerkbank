using System.Text.RegularExpressions;

namespace Modelbouwer.UnitTests.Views;

/// <summary>
/// KAN-91: every column of the main list of a master data screen points to a property of its item. The exports, and
/// sorting and filtering in the grid, read the value through the MappingName; a wrong name gave an empty "Zoeknaam"
/// column in the product export (MappingName "Code" instead of "ProductCode").
/// </summary>
[TestClass]
public class GridMappingNameTests
{
	private static string ViewsFolder()
	{
		for ( var folder = new DirectoryInfo( AppContext.BaseDirectory ); folder != null; folder = folder.Parent )
		{
			var views = Path.Combine( folder.FullName, "Modelbouwer", "Views" );
			if ( Directory.Exists( views ) )
				return views;
		}

		throw new DirectoryNotFoundException( "Modelbouwer\\Views not found above the test folder." );
	}

	/// <summary>The MappingNames of the grid bound to <paramref name="itemsSource"/>, up to the next grid.</summary>
	private static List<string> MappingNames( string xaml, string itemsSource )
	{
		var start = xaml.IndexOf( $"ItemsSource=\"{{Binding {itemsSource}}}\"", StringComparison.Ordinal );
		Assert.IsTrue( start >= 0, $"No grid with ItemsSource {itemsSource}." );
		var next = xaml.IndexOf( "ItemsSource=", start + 1, StringComparison.Ordinal );
		var part = next < 0 ? xaml [ start.. ] : xaml [ start..next ];
		return Regex.Matches( part, "MappingName=\"([^\"]+)\"" ).Select( m => m.Groups [ 1 ].Value ).ToList();
	}

	[TestMethod]
	[DataRow( "BrandView.xaml", "Brands", typeof( BrandModel ) )]
	[DataRow( "CategoryView.xaml", "CategoryTree", typeof( CategoryModel ) )]
	[DataRow( "ContactTypeView.xaml", "ContactTypes", typeof( ContactTypeModel ) )]
	[DataRow( "CountryView.xaml", "Countries", typeof( CountryModel ) )]
	[DataRow( "CurrencyView.xaml", "Currencies", typeof( CurrencyModel ) )]
	[DataRow( "ProductView.xaml", "Products", typeof( ProductModel ) )]
	[DataRow( "ProjectView.xaml", "Projects", typeof( ProjectModel ) )]
	[DataRow( "StorageLocationView.xaml", "StorageLocationTree", typeof( StorageLocationModel ) )]
	[DataRow( "SupplierView.xaml", "Suppliers", typeof( SupplierModel ) )]
	[DataRow( "UnitView.xaml", "Units", typeof( UnitModel ) )]
	[DataRow( "WorkTypeView.xaml", "WorkTypeTree", typeof( WorkTypeModel ) )]
	public void MainListColumns_PointToPropertiesOfTheItem( string view, string itemsSource, Type itemType )
	{
		var xaml = File.ReadAllText( Path.Combine( ViewsFolder(), view ) );

		var names = MappingNames( xaml, itemsSource );

		Assert.IsTrue( names.Count > 0, $"{view}: no columns found." );
		// The where-used column is filled by the screen itself and never exported (KAN-149).
		var missing = names.Where( name => !ExportHeaders.IsNotExported( name ) && itemType.GetProperty( name ) == null ).ToList();
		Assert.AreEqual( 0, missing.Count, $"{view}: no property {string.Join( ", ", missing )} on {itemType.Name}." );
	}
}
