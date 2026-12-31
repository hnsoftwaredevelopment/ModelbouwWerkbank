using System.Globalization;
using System.Net;

using Modelbouwer.Helpers;
using Modelbouwer.Services;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>
/// KAN-303: product from the URL of a web shop. The pages below are short, hand-written copies of the structure the
/// example shops use (checked against the real pages on 2-12-2026), so the tests need no internet.
/// </summary>
[TestClass]
public class ProductFromUrlTests
{
	private const string VerspagetUrl = "https://www.verspaget.nl/bouwpakketten-bouwdozen/occre/occre-15007-belle-poule";
	private const string CornwallUrl = "https://www.cornwallmodelboats.co.uk/acatalog/AMTECH-F1100-drill-set-AM-F1100.html";
	private const string ArtesaniaUrl = "https://artesanialatina.net/nl/2208-messing-verzinkte-ijzeren-boren-10-mm-200-stuks.html";

	// OpenCart: brand as object, image array, price as text.
	private const string VerspagetPage = """
		<html><head><script type="application/ld+json">
		{ "@context": "https://schema.org", "@type": "Product",
		  "name": "Belle Poule houten scheepsmodel 1:90",
		  "image": ["https:\/\/www.verspaget.nl\/image\/cache\/catalog\/occre-15007-bella-poule-497x497.jpg"],
		  "description": "Ontdek de Occre Belle Poule.",
		  "sku": "15007",
		  "brand": { "@type": "Brand", "name": "Occre" },
		  "offers": { "@type": "Offer", "priceCurrency": "EUR", "price": "389.00" } }
		</script>
		<script type="application/ld+json">{ "@context": "https://schema.org", "@type": "BreadcrumbList", "itemListElement": [] }</script>
		</head><body></body></html>
		""";

	// Cornwall Model Boats: EAN in sku, own number in productID, brand as text, relative image, HTML codes, number price.
	private const string CornwallPage = """
		<html><head>
		<meta property="og:title" content="AMTECH F1100 13 Piece high speed steel (HSS) drill set 2- 8mm Sizes" />
		<meta property="og:image" content="https://www.cornwallmodelboats.co.uk/acatalog/AM-F1100.jpg" />
		<script type="application/ld+json">{ "@context": "https://schema.org", "@type": "Organization", "name": "Cornwall Model Boats Ltd" }</script>
		<script type="application/ld+json">
		{ "@context": "https://schema.org", "@type": "Product", "productID": "AM-F1100", "image": "AM-F1100.jpg",
		  "description":"DURABLE&#58; These drill bits are made from high speed steel &#40;HSS&#41;&#46; &#13;HANDY STORAGE BOX&#58; plastic case&#46;",
		  "brand": "Amtech", "mpn": "RDR2346/A", "sku":"5060030661935",
		  "name": "AMTECH F1100 13 Piece high speed steel &#40;HSS&#41; drill set 2&#45; 8mm Sizes",
		  "offers": { "@type": "Offer", "price": 7.50, "priceCurrency": "GBP" } }
		</script></head></html>
		""";

	// PrestaShop: gtin13, the same photo in two sizes, more photos in the offer, accent in the brand.
	private const string ArtesaniaPage = """
		<html><head>
		<meta property="og:site_name" content="Artesanía Latina">
		<meta property="product:price:amount" content="3.49">
		<script type="application/ld+json">
		{ "@context": "https://schema.org/", "@type": "Product",
		  "name": "Messing verzinkte ijzeren boren 10 mm (200 stuks)",
		  "description": "Essentieel modelbouwaccessoire: messing ijzeren spijkers 10 mm (200 stuks).",
		  "image" :"https://artesanialatina.net/7072-home_default/messing-boren.jpg", "sku": "8602", "mpn": "8602", "gtin13": "8421426086027",
		  "brand": { "@type": "Brand", "name": "Artesanía Latina" },
		  "offers": { "@type": "Offer", "priceCurrency": "EUR", "price": "3.49",
		    "image": ["https://artesanialatina.net/7072-thickbox_default/messing-boren.jpg","https://artesanialatina.net/7073-thickbox_default/messing-boren.jpg"] } }
		</script></head></html>
		""";

	private static readonly BrandModel Occre = new() { BrandId = 36, BrandName = "Occre" };
	private static readonly BrandModel Artesania = new() { BrandId = 7, BrandName = "Artesania Latina" };
	private static readonly SupplierModel CornwallSupplier = new() { Id = 1, Name = "Cornwall Model Boats Ltd", Url = "https://www.cornwallmodelboats.co.uk/", CurrencyId = 3 };
	private static readonly SupplierModel OccreSupplier = new() { Id = 13, Name = "Occre Import S.L.", Url = "https://occre.com/en", CurrencyId = 1 };

	// ---- Reading the page ----

	[TestMethod]
	public void Parser_OpenCartPage()
	{
		var info = WebProductParser.Parse( VerspagetPage, VerspagetUrl );

		Assert.AreEqual( "Belle Poule houten scheepsmodel 1:90", info.Name );
		Assert.AreEqual( "Occre", info.Brand );
		Assert.AreEqual( "15007", info.Sku );
		Assert.AreEqual( 389d, info.Price );
		Assert.AreEqual( "EUR", info.Currency );
		Assert.AreEqual( "https://www.verspaget.nl/image/cache/catalog/occre-15007-bella-poule-497x497.jpg", info.Images.Single() );
	}

	[TestMethod]
	public void Parser_CornwallPage_DecodesTextAndResolvesTheRelativeImage()
	{
		var info = WebProductParser.Parse( CornwallPage, CornwallUrl );

		Assert.AreEqual( "AMTECH F1100 13 Piece high speed steel (HSS) drill set 2- 8mm Sizes", info.Name );
		Assert.AreEqual( "Amtech", info.Brand );
		Assert.AreEqual( "AM-F1100", info.ProductId );
		Assert.AreEqual( 7.5, info.Price );
		Assert.AreEqual( "GBP", info.Currency );
		Assert.AreEqual( "Cornwall Model Boats Ltd", info.SiteName );
		Assert.AreEqual( "https://www.cornwallmodelboats.co.uk/acatalog/AM-F1100.jpg", info.Images.Single(), "Relative image resolved; the same as og:image." );
		Assert.AreEqual( "DURABLE: These drill bits are made from high speed steel (HSS).\nHANDY STORAGE BOX: plastic case.", info.Description );
	}

	[TestMethod]
	public void Parser_PrestaShopPage_KeepsOnePhotoPerSize()
	{
		var info = WebProductParser.Parse( ArtesaniaPage, ArtesaniaUrl );

		Assert.AreEqual( "Artesanía Latina", info.Brand );
		Assert.AreEqual( "8421426086027", info.Gtin );
		CollectionAssert.AreEqual( new [ ]
		{
			"https://artesanialatina.net/7072-thickbox_default/messing-boren.jpg",
			"https://artesanialatina.net/7073-thickbox_default/messing-boren.jpg"
		}, info.Images, "home_default and thickbox_default of photo 7072 are one photo; the large one stays." );
	}

	[TestMethod]
	public void Parser_PageWithOnlyMetaTags_UsesThem()
	{
		const string page = """
			<meta property="og:title" content="Zwart garen 0,25 mm &amp; klos">
			<meta property="og:image" content="//shop.example.nl/img/garen.png">
			<meta property="product:price:amount" content="2,95"><meta property="product:price:currency" content="eur">
			""";

		var info = WebProductParser.Parse( page, "https://shop.example.nl/garen" );

		Assert.AreEqual( "Zwart garen 0,25 mm & klos", info.Name );
		Assert.AreEqual( 2.95, info.Price );
		Assert.AreEqual( "EUR", info.Currency );
		Assert.AreEqual( "https://shop.example.nl/img/garen.png", info.Images.Single() );
	}

	[TestMethod]
	public void Parser_BrokenOrMissingData_GivesNoProductData()
	{
		var info = WebProductParser.Parse( "<script type=\"application/ld+json\">{ broken </script><p>Hallo</p>", "https://example.nl/" );

		Assert.IsFalse( info.HasProductData );
	}

	[TestMethod]
	public void Parser_GraphWithProduct()
	{
		const string page = """<script type="application/ld+json">{ "@graph": [ { "@type": "WebSite", "name": "Shop" }, { "@type": ["Product"], "name": "Lijm", "offers": [ { "lowPrice": "4.50", "priceCurrency": "EUR" } ] } ] }</script>""";

		var info = WebProductParser.Parse( page, "https://example.nl/lijm" );

		Assert.AreEqual( "Lijm", info.Name );
		Assert.AreEqual( 4.5, info.Price );
		Assert.AreEqual( "Shop", info.SiteName );
	}

	[TestMethod]
	[DataRow( "389.00", 389d )]
	[DataRow( "2,99", 2.99 )]
	[DataRow( "1.234,50", 1234.5 )]
	[DataRow( "1,234.50", 1234.5 )]
	[DataRow( "€ 3.49", 3.49 )]
	public void ParsePrice_ReadsTheNotationsOfShops( string text, double expected )
	{
		Assert.AreEqual( expected, WebProductParser.ParsePrice( text )!.Value, 0.0001 );
	}

	// ---- Proposal ----

	[TestMethod]
	public void ArticleNumber_IsNeverTheEan()
	{
		var cornwall = WebProductParser.Parse( CornwallPage, CornwallUrl );
		var artesania = WebProductParser.Parse( ArtesaniaPage, ArtesaniaUrl );

		Assert.AreEqual( "AM-F1100", ProductProposal.ArticleNumber( cornwall ), "Herbert: the supplier's article number, not the EAN in sku." );
		Assert.AreEqual( "5060030661935", ProductProposal.Ean( cornwall ) );
		Assert.AreEqual( "8602", ProductProposal.ArticleNumber( artesania ) );
		Assert.AreEqual( "8421426086027", ProductProposal.Ean( artesania ) );
	}

	[TestMethod]
	[DataRow( "Black Acrylic Paint 20 ml", "20ml" )]
	[DataRow( "AMTECH F1100 13 Piece drill set 2- 8mm Sizes", "2-8mm" )]
	[DataRow( "Messing boren 10 mm (200 stuks)", "10mm" )]
	[DataRow( "Belle Poule houten scheepsmodel 1:90", "1:90" )]
	[DataRow( "Houtlijm", null )]
	public void Dimensions_FromTheName( string name, string? expected )
	{
		Assert.AreEqual( expected, ProductProposal.Dimensions( name ) );
	}

	[TestMethod]
	public void Code_FromTheNameWithoutBrandLetters()
	{
		// Herbert changed his mind: no brand letters, many products (black thread) have no brand.
		Assert.AreEqual( "BLACK-ACRYLIC-PAINT-20-ML", ProductProposal.Code( "Black Acrylic Paint 20 ml", [] ) );
		Assert.AreEqual( "MESSING-VERZINKTE-IJZEREN", ProductProposal.Code( "Messing verzinkte ijzeren boren 10 mm (200 stuks)", [] ) );
	}

	[TestMethod]
	public void Code_IsAtMost30AndUnique()
	{
		var code = ProductProposal.Code( "Artesanía Latina messing verzinkte ijzeren boren", [ "ARTESANIA-LATINA-MESSING" ] );

		Assert.IsTrue( code.Length <= ProductProposal.CodeMaxLength );
		Assert.AreEqual( "ARTESANIA-LATINA-MESSING-2", code, "Accents removed; -2 because the code exists." );
	}

	[TestMethod]
	public void CostPrice_OnlyInTheUsersCurrency()
	{
		var cornwall = WebProductParser.Parse( CornwallPage, CornwallUrl );
		var verspaget = WebProductParser.Parse( VerspagetPage, VerspagetUrl );

		Assert.IsNull( ProductProposal.CostPrice( cornwall, "EUR" ), "Herbert: a price in pounds is not converted; the cost price stays empty." );
		Assert.AreEqual( 389d, ProductProposal.CostPrice( verspaget, "EUR" ) );
	}

	[TestMethod]
	public void Supplier_IsFoundByTheDomainOfItsWebsite()
	{
		SupplierModel [ ] suppliers = [ CornwallSupplier, OccreSupplier, new() { Id = 17, Name = "The Cool Tool", Url = "https://shop.thecooltool.com/?srsltid=x" } ];

		Assert.AreSame( CornwallSupplier, ProductProposal.MatchSupplier( CornwallUrl, suppliers ) );
		Assert.AreSame( OccreSupplier, ProductProposal.MatchSupplier( "https://occre.com/en/products/negro-20-ml", suppliers ), "occre.com/en matches the product page." );
		Assert.AreEqual( 17, ProductProposal.MatchSupplier( "https://thecooltool.com/p/1", suppliers )?.Id, "A shop sub domain matches." );
		Assert.IsNull( ProductProposal.MatchSupplier( VerspagetUrl, suppliers ) );
	}

	[TestMethod]
	public void Brand_IgnoresAccentsAndFallsBackToTheShopDomain()
	{
		BrandModel [ ] brands = [ Occre, Artesania ];

		Assert.AreSame( Artesania, ProductProposal.MatchBrand( "Artesanía Latina", ArtesaniaUrl, brands ) );
		Assert.AreSame( Occre, ProductProposal.MatchBrand( null, "https://occre.com/en/products/negro-20-ml", brands ), "Occre's own shop: the domain is the brand." );
		Assert.IsNull( ProductProposal.MatchBrand( "Amtech", CornwallUrl, brands ) );
	}

	[TestMethod]
	public void NewSupplier_NameAndCodeFromTheShop()
	{
		var info = WebProductParser.Parse( VerspagetPage, VerspagetUrl );

		Assert.AreEqual( "Verspaget", ProductProposal.SupplierName( info ) );
		Assert.AreEqual( "VERSPAGET", ProductProposal.SupplierCode( VerspagetUrl ) );
	}

	[TestMethod]
	public void RtfText_EscapesAndKeepsLines()
	{
		var rtf = RtfText.FromPlainText( "Lijm {snel}\nC:\\map ë" );

		StringAssert.StartsWith( rtf, @"{\rtf1" );
		StringAssert.Contains( rtf, @"Lijm \{snel\}\par C:\\map \u235?" );
	}

	// ---- Window ----

	private static ProductFromUrlViewModel Window( Mock<IWebPageClient> client, string? userCurrency = "EUR" )
	{
		ProductFromUrlViewModel.CreatePreview = _ => null;
		return new ProductFromUrlViewModel( client.Object, [ Occre, Artesania ], [ CornwallSupplier, OccreSupplier ], [ "LIJM" ], userCurrency );
	}

	[TestMethod]
	public async Task Fetch_FillsTheProposal()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( CornwallUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( CornwallPage );
		var vm = Window( client );
		vm.Url = CornwallUrl;

		await vm.FetchAsync();

		Assert.IsTrue( vm.HasResult );
		Assert.AreEqual( Lang.ProductFromUrlHint, vm.Message );
		Assert.AreEqual( "AMTECH-F1100-13-PIECE-HIGH", vm.Code );
		Assert.AreEqual( "2-8mm", vm.Dimensions );
		Assert.IsNull( vm.CostPriceText, "Pounds: empty." );
		StringAssert.Contains( vm.CostPriceNote, "GBP" );
		Assert.AreEqual( 7.5.ToString( "0.00", CultureInfo.CurrentCulture ), vm.UnitPriceText );
		Assert.AreSame( CornwallSupplier, vm.SelectedSupplier );
		Assert.AreEqual( "AM-F1100", vm.ArticleNumber );
		Assert.IsNull( vm.SelectedBrand );
		Assert.IsTrue( vm.CreateNewBrand, "Amtech is not in the list: proposed as new brand." );
		Assert.AreEqual( "Amtech", vm.NewBrandName );
	}

	[TestMethod]
	public async Task Fetch_RefusedBySite_ShowsWhyAndLeavesTheFieldsToTheUser()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( It.IsAny<string>(), It.IsAny<CancellationToken>() ) )
			.ThrowsAsync( new WebPageException( "geweigerd", HttpStatusCode.TooManyRequests ) );
		var vm = Window( client );
		vm.Url = "https://occre.com/en/products/negro-20-ml";

		await vm.FetchAsync();

		Assert.AreEqual( "geweigerd", vm.Message );
		Assert.IsTrue( vm.HasResult, "The user can fill in the fields by hand." );
		Assert.AreSame( OccreSupplier, vm.SelectedSupplier, "The supplier still follows from the URL." );
		Assert.AreSame( Occre, vm.SelectedBrand, "Occre's own shop: the brand follows from the URL too." );
	}

	[TestMethod]
	public async Task Fetch_InvalidUrl_DoesNotFetch()
	{
		var client = new Mock<IWebPageClient>();
		var vm = Window( client );
		vm.Url = "occre.com";

		await vm.FetchAsync();

		Assert.AreEqual( Lang.ProductFromUrlInvalidUrl, vm.Message );
		client.Verify( c => c.GetPageAsync( It.IsAny<string>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task Result_NeedsCodeAndNameAndValidPrices()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( VerspagetUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( VerspagetPage );
		var vm = Window( client );
		vm.Url = VerspagetUrl;
		await vm.FetchAsync();

		var (result, error) = vm.CreateResult();
		Assert.IsNull( error );
		Assert.AreEqual( 389d, result!.CostPrice );
		Assert.AreSame( Occre, result.Brand );
		Assert.IsNull( result.Supplier );
		Assert.AreEqual( "Verspaget", result.NewSupplierName, "Not a supplier yet: created when the user keeps the check box." );
		Assert.AreEqual( "15007", result.ArticleNumber );

		vm.CostPriceText = "abc";
		Assert.AreEqual( Lang.ProductFromUrlInvalidPrice, vm.CreateResult().Error );

		vm.CostPriceText = null;
		vm.Code = " ";
		Assert.AreEqual( Lang.ProductFromUrlCodeRequired, vm.CreateResult().Error );
	}

	[TestMethod]
	public async Task Images_OnlyThoseThatCanBeShownRemain()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( ArtesaniaUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( ArtesaniaPage );
		client.Setup( c => c.GetImageAsync( It.Is<string>( u => u.Contains( "7072" ) ), It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ 1, 2, 3 ] );
		client.Setup( c => c.GetImageAsync( It.Is<string>( u => u.Contains( "7073" ) ), It.IsAny<CancellationToken>() ) ).ThrowsAsync( new WebPageException( "404" ) );
		var vm = Window( client );
		ProductFromUrlViewModel.CreatePreview = _ => new System.Windows.Media.DrawingImage();
		vm.Url = ArtesaniaUrl;

		await vm.FetchAsync();

		Assert.AreEqual( 1, vm.Images.Count );
		Assert.AreSame( vm.Images [ 0 ], vm.SelectedImage );
		CollectionAssert.AreEqual( new byte [ ] { 1, 2, 3 }, vm.CreateResult().Result!.Image );
	}

	// ---- Product screen ----

	[TestMethod]
	public async Task ProductScreen_TakesTheProposalOverAsANewProduct_AndSavesTheSupplierLinkAfterTheProduct()
	{
		var products = new Mock<IProductService>();
		products.Setup( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		products.Setup( s => s.InsertNewProductAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( 500 );
		var brands = new Mock<IBrandService>();
		brands.Setup( s => s.GetAllBrandsAsync() ).ReturnsAsync( [ ] );
		brands.Setup( s => s.InsertNewBrandAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( 70 );
		var suppliers = new Mock<ISupplierService>();
		suppliers.Setup( s => s.GetAllSuppliersAsync() ).ReturnsAsync( [ CornwallSupplier ] );
		suppliers.Setup( s => s.GetAllProductSuppliersAsync() ).ReturnsAsync( [ ] );
		suppliers.Setup( s => s.UpsertProductSupplierAsync( It.IsAny<Modelbouwer.Model.ProductSupplierModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( 900 );
		var units = new Mock<IUnitService>();
		units.Setup( s => s.GetAllUnitsAsync() ).ReturnsAsync( [ ] );
		var categories = new Mock<ICategoryService>();
		categories.Setup( s => s.GetAllCategorysAsync() ).ReturnsAsync( [ ] );
		var storage = new Mock<IStorageLocationService>();
		storage.Setup( s => s.GetAllStorageLocationsAsync() ).ReturnsAsync( [ ] );
		var stock = new Mock<IStockService>();
		stock.Setup( s => s.GetStockHistoryAsync( It.IsAny<int>() ) ).ReturnsAsync( [ ] );
		var validator = new Mock<IEntityValidator<ProductModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<ProductModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );

		var vm = new ProductPageViewModel( products.Object, units.Object, brands.Object, categories.Object, storage.Object, suppliers.Object,
			stock.Object, validator.Object, null, new Mock<IWebPageClient>().Object ) { ShowProductFromUrlMessage = _ => { } };
		await WaitUntilAsync( () => vm.Suppliers.Count == 1 && !vm.IsLoading );

		var result = new ProductFromUrlResult( "AMTECH-F1100", "AMTECH F1100 drill set", "2-8mm", null, "Boren\nin een doos", [ 9 ],
			null, "Amtech", CornwallSupplier, null, null, "GBP", "AM-F1100", 7.5, "AMTECH F1100 drill set", CornwallUrl );

		await vm.ApplyProductFromUrlAsync( result, CancellationToken.None );

		var product = vm.SelectedItem!;
		Assert.AreSame( result.Image, product.ProductImage );
		Assert.AreEqual( 0, product.ProductId, "New and not saved yet." );
		Assert.AreEqual( "AMTECH-F1100", product.ProductCode );
		Assert.AreEqual( 70, product.ProductBrandId, "Amtech was created." );
		Assert.AreEqual( 0d, product.ProductPrice, "No cost price for a price in pounds." );
		StringAssert.Contains( product.ProductMemo, @"Boren\par in een doos" );
		Assert.IsTrue( vm.HasUnsavedChanges );
		var link = vm.FilteredSuppliers.Single();
		Assert.AreEqual( "AM-F1100", link.ProductNumber );
		Assert.AreEqual( 7.5, link.Price );
		suppliers.Verify( s => s.UpsertProductSupplierAsync( It.IsAny<Modelbouwer.Model.ProductSupplierModel>(), It.IsAny<CancellationToken>() ), Times.Never, "Waits for the product." );

		await vm.SaveProductCommand.ExecuteAsync( null );
		products.Verify( service => service.InsertNewProductAsync(
			It.Is<Dictionary<string, object?>>( values => ReferenceEquals( values [ "@Image" ], result.Image ) ),
			It.IsAny<CancellationToken>() ), Times.Once );

		suppliers.Verify( s => s.UpsertProductSupplierAsync( It.Is<Modelbouwer.Model.ProductSupplierModel>( l => l.ProductId == 500 && l.ProductNumber == "AM-F1100" ), It.IsAny<CancellationToken>() ), Times.Once );
	}

	/// <summary>The product screen with Cornwall as only supplier; inserting a product gives id 500.</summary>
	private static async Task<(ProductPageViewModel Screen, Mock<ISupplierService> Suppliers, List<string> Messages)> ScreenAsync()
	{
		var stored = new List<ProductModel>();
		var products = new Mock<IProductService>();
		products.Setup( s => s.GetAllProductsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( () => stored.ToList() );
		products.Setup( s => s.InsertNewProductAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ) )
			.Callback( () => stored.Add( new ProductModel { ProductId = 500, ProductName = "AMTECH F1100 drill set" } ) )
			.ReturnsAsync( 500 );
		var brands = new Mock<IBrandService>();
		brands.Setup( s => s.GetAllBrandsAsync() ).ReturnsAsync( [ ] );
		var suppliers = new Mock<ISupplierService>();
		suppliers.Setup( s => s.GetAllSuppliersAsync() ).ReturnsAsync( [ CornwallSupplier ] );
		suppliers.Setup( s => s.GetAllProductSuppliersAsync() ).ReturnsAsync( [ ] );
		var units = new Mock<IUnitService>();
		units.Setup( s => s.GetAllUnitsAsync() ).ReturnsAsync( [ ] );
		var categories = new Mock<ICategoryService>();
		categories.Setup( s => s.GetAllCategorysAsync() ).ReturnsAsync( [ ] );
		var storage = new Mock<IStorageLocationService>();
		storage.Setup( s => s.GetAllStorageLocationsAsync() ).ReturnsAsync( [ ] );
		var stock = new Mock<IStockService>();
		stock.Setup( s => s.GetStockHistoryAsync( It.IsAny<int>() ) ).ReturnsAsync( [ ] );
		var validator = new Mock<IEntityValidator<ProductModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<ProductModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( new ValidationResult() );

		var messages = new List<string>();
		var vm = new ProductPageViewModel( products.Object, units.Object, brands.Object, categories.Object, storage.Object, suppliers.Object,
			stock.Object, validator.Object, null, new Mock<IWebPageClient>().Object ) { ShowProductFromUrlMessage = messages.Add };
		await WaitUntilAsync( () => vm.Suppliers.Count == 1 && !vm.IsLoading );
		return (vm, suppliers, messages);
	}

	private static ProductFromUrlResult CornwallResult() => new( "AMTECH-F1100", "AMTECH F1100 drill set", "2-8mm", null, null, null,
		null, null, CornwallSupplier, null, null, "GBP", "AM-F1100", 7.5, "AMTECH F1100 drill set", CornwallUrl );

	[TestMethod]
	public async Task ProductScreen_UnitPriceInAnotherCurrencyThanTheSupplier_IsLeftEmptyAndSaid()
	{
		var (vm, suppliers, messages) = await ScreenAsync();
		suppliers.Setup( s => s.GetAllCurrenciesAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( [ new CurrencyModel { CurrencyId = 3, CurrencyCode = "EUR" } ] );

		await vm.ApplyProductFromUrlAsync( CornwallResult(), CancellationToken.None );

		Assert.AreEqual( 0d, vm.FilteredSuppliers.Single().Price, "Pounds are not stored as a price in euros." );
		StringAssert.Contains( messages.Single(), "GBP" );
		StringAssert.Contains( messages.Single(), "EUR" );
	}

	[TestMethod]
	public async Task ProductScreen_UnsavedNewProduct_IsNotOverwritten()
	{
		var (vm, _, messages) = await ScreenAsync();
		vm.ShowProductFromUrl = _ => throw new AssertFailedException( "The window must not open." );
		vm.AddCommand.Execute( null );
		vm.SelectedItem!.ProductName = "Mijn eigen concept";

		await vm.ProductFromUrlCommand.ExecuteAsync( null );

		Assert.AreEqual( Lang.ProductFromUrlUnsavedDraft, messages.Single() );
		Assert.AreEqual( "Mijn eigen concept", vm.SelectedItem.ProductName );
	}

	[TestMethod]
	public async Task ProductScreen_SupplierLinkFails_ProductStaysSavedAndTheLinkWaitsForSave()
	{
		var (vm, suppliers, messages) = await ScreenAsync();
		suppliers.Setup( s => s.UpsertProductSupplierAsync( It.IsAny<Modelbouwer.Model.ProductSupplierModel>(), It.IsAny<CancellationToken>() ) )
			.ThrowsAsync( new InvalidOperationException( "verbinding weg" ) );
		await vm.ApplyProductFromUrlAsync( CornwallResult(), CancellationToken.None );
		messages.Clear();

		await vm.SaveProductCommand.ExecuteAsync( null );

		StringAssert.Contains( messages.Single(), "verbinding weg" );
		var link = vm.FilteredSuppliers.Single();
		Assert.AreEqual( 500, link.ProductId, "The product has its id: saving again does not add it twice." );
		Assert.AreEqual( 0, link.ProductSupplierId );
		Assert.IsTrue( vm.HasUnsavedSupplierChanges, "Save under Suppliers tries the link again." );
	}

	[TestMethod]
	public void IsEan_NeedsACorrectCheckDigit()
	{
		Assert.IsTrue( ProductProposal.IsEan( "8421426086027" ) );
		Assert.IsFalse( ProductProposal.IsEan( "12345678" ), "An article number of 8 digits is not an EAN." );
		Assert.IsFalse( ProductProposal.IsEan( "8421426086028" ) );
	}

	[TestMethod]
	[DataRow( "verspaget.nl", "verspaget" )]
	[DataRow( "shop.thecooltool.com", "thecooltool" )]
	[DataRow( "cornwallmodelboats.co.uk", "cornwallmodelboats" )]
	[DataRow( "localhost", "localhost" )]
	public void DomainLabel_IsTheNameWithoutSubDomainAndEnding( string host, string expected )
	{
		Assert.AreEqual( expected, ProductProposal.DomainLabel( host ) );
	}

	[TestMethod]
	public void NewSupplier_FromASubDomain_UsesTheShopName()
	{
		var info = new WebProductInfo { Url = "https://shop.thecooltool.com/p/1" };

		Assert.AreEqual( "Thecooltool", ProductProposal.SupplierName( info ) );
		Assert.AreEqual( "THECOOLTOOL", ProductProposal.SupplierCode( info.Url ) );
	}

	[TestMethod]
	public void Parser_RelatedProducts_DoNotFillTheGapsOfTheMainProduct()
	{
		const string page = """
			<script type="application/ld+json">[
			  { "@type": "Product", "name": "Houtlijm", "offers": { "priceCurrency": "EUR" } },
			  { "@type": "Product", "name": "Kwast", "sku": "K-1", "offers": { "price": "1.95", "priceCurrency": "EUR" } } ]</script>
			""";

		var info = WebProductParser.Parse( page, "https://example.nl/houtlijm" );

		Assert.AreEqual( "Houtlijm", info.Name );
		Assert.IsNull( info.Sku );
		Assert.IsNull( info.Price );
	}

	[TestMethod]
	public void ImageKey_KeepsIdsAndDropsSizes()
	{
		Assert.AreNotEqual(
			WebProductParser.ImageKey( new Uri( "https://shop.nl/image.php?id=1" ) ),
			WebProductParser.ImageKey( new Uri( "https://shop.nl/image.php?id=2" ) ) );
		Assert.AreEqual(
			WebProductParser.ImageKey( new Uri( "https://shop.nl/foto.jpg?w=100&v=3" ) ),
			WebProductParser.ImageKey( new Uri( "https://shop.nl/foto.jpg?width=800" ) ) );
		Assert.AreNotEqual(
			WebProductParser.ImageKey( new Uri( "http://shop.nl:8080/a.jpg" ) ),
			WebProductParser.ImageKey( new Uri( "http://shop.nl:8081/a.jpg" ) ), "Another port is another source." );
		Assert.AreEqual(
			WebProductParser.ImageKey( new Uri( "http://shop.nl/a.jpg" ) ),
			WebProductParser.ImageKey( new Uri( "https://shop.nl/a.jpg" ) ), "Standard ports: http and https are one photo." );
	}

	[TestMethod]
	public async Task Result_ExistingCode_IsRefused()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( VerspagetUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( VerspagetPage );
		var vm = Window( client );
		vm.Url = VerspagetUrl;
		await vm.FetchAsync();

		vm.Code = "lijm";

		StringAssert.Contains( vm.CreateResult().Error, "LIJM".ToLowerInvariant() );
	}

	[TestMethod]
	public async Task Result_KeepsTheFetchedUrl()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( VerspagetUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( VerspagetPage );
		var vm = Window( client );
		vm.Url = VerspagetUrl;
		await vm.FetchAsync();

		vm.Url = "https://example.nl/iets-anders";

		Assert.AreEqual( VerspagetUrl, vm.CreateResult().Result!.Url );
		Assert.IsTrue( vm.CanAccept );
	}

	[TestMethod]
	public async Task Result_DutchPriceWithADot_IsRefusedInsteadOfReadAsHundreds()
	{
		var culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo( "nl-NL" );
		try
		{
			var client = new Mock<IWebPageClient>();
			client.Setup( c => c.GetPageAsync( VerspagetUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( VerspagetPage );
			var vm = Window( client );
			vm.Url = VerspagetUrl;
			await vm.FetchAsync();

			vm.UnitPriceText = "2.95";
			Assert.AreEqual( Lang.ProductFromUrlInvalidPrice, vm.CreateResult().Error );

			vm.UnitPriceText = "2,95";
			Assert.AreEqual( 2.95, vm.CreateResult().Result!.UnitPrice );
		}
		finally
		{
			CultureInfo.CurrentCulture = culture;
		}
	}

	// ---- KAN-304: built-in browser for shops that refuse a plain request ----

	private const string OccreUrl = "https://occre.com/en/products/negro-20-ml";

	private const string OccrePage = """
		<meta property="og:image" content="http://occre.com/cdn/shop/files/negro_19396.webp?v=1768549141">
		<script type="application/ld+json">{ "@context": "http://schema.org/", "@type": "Product", "name": "Black Acrylic Paint 20 ml",
		  "sku": "19396", "brand": { "@type": "Brand", "name": "OcCre" },
		  "image": [ "https:\/\/occre.com\/cdn\/shop\/files\/negro_19396.webp?v=1768549141&width=1200" ],
		  "offers": [ { "@type": "Offer", "price": "2.99", "priceCurrency": "EUR" } ] }</script>
		""";

	private static ProductFromUrlViewModel WindowWithBrowser( Mock<IWebPageClient> client, Mock<IBrowserPageLoader> browser )
	{
		ProductFromUrlViewModel.CreatePreview = _ => null;
		return new ProductFromUrlViewModel( client.Object, [ Occre ], [ OccreSupplier ], [ ], "EUR", browser.Object );
	}

	[TestMethod]
	[DataRow( HttpStatusCode.TooManyRequests )]
	[DataRow( HttpStatusCode.Forbidden )]
	public async Task Fetch_RefusedBySite_LoadsThePageThroughTheBrowser( HttpStatusCode status )
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( OccreUrl, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new WebPageException( "geweigerd", status ) );
		var browser = new Mock<IBrowserPageLoader>();
		browser.Setup( b => b.GetPageAsync( OccreUrl, It.IsAny<CancellationToken>() ) ).ReturnsAsync( OccrePage );
		var vm = WindowWithBrowser( client, browser );
		vm.Url = OccreUrl;

		await vm.FetchAsync();

		Assert.AreEqual( Lang.ProductFromUrlHint, vm.Message );
		Assert.AreEqual( "Black Acrylic Paint 20 ml", vm.Name );
		Assert.AreEqual( "19396", vm.ArticleNumber );
		Assert.AreEqual( 2.99.ToString( "0.00", CultureInfo.CurrentCulture ), vm.CostPriceText );
		Assert.AreSame( Occre, vm.SelectedBrand );
		Assert.AreSame( OccreSupplier, vm.SelectedSupplier );
	}

	[TestMethod]
	public async Task Fetch_OtherHttpError_DoesNotUseTheBrowser()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( OccreUrl, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new WebPageException( "niet gevonden", HttpStatusCode.NotFound ) );
		var browser = new Mock<IBrowserPageLoader>();
		var vm = WindowWithBrowser( client, browser );
		vm.Url = OccreUrl;

		await vm.FetchAsync();

		Assert.AreEqual( "niet gevonden", vm.Message );
		browser.Verify( b => b.GetPageAsync( It.IsAny<string>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task Fetch_BrowserFailsToo_ShowsBothReasons()
	{
		var client = new Mock<IWebPageClient>();
		client.Setup( c => c.GetPageAsync( OccreUrl, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new WebPageException( "geweigerd.", HttpStatusCode.TooManyRequests ) );
		var browser = new Mock<IBrowserPageLoader>();
#pragma warning disable CA2201 // WebView2 throws exactly this when no browser is installed
		browser.Setup( b => b.GetPageAsync( OccreUrl, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new System.Runtime.InteropServices.COMException( "geen browser" ) );
#pragma warning restore CA2201
		var vm = WindowWithBrowser( client, browser );
		vm.Url = OccreUrl;

		await vm.FetchAsync();

		StringAssert.Contains( vm.Message, "geweigerd." );
		StringAssert.Contains( vm.Message, "geen browser" );
		Assert.IsTrue( vm.HasResult, "The user can still fill in the fields by hand." );
	}

	[TestMethod]
	public void Parser_SamePhotoOverHttpAndHttps_KeepsTheHttpsOne()
	{
		var info = WebProductParser.Parse( OccrePage, OccreUrl );

		Assert.AreEqual( "https://occre.com/cdn/shop/files/negro_19396.webp?v=1768549141&width=1200", info.Images.Single() );
	}

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 2 ) );
		while ( !condition() )
		{
			if ( timeout.IsCancellationRequested )
				Assert.Fail( "Condition was not met before timeout." );
			await Task.Delay( 10 );
		}
	}
}
