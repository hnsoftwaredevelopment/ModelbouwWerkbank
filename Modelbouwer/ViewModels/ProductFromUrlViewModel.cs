using System.IO;
using System.Net;
using System.Windows.Media;
using System.Windows.Media.Imaging;

using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

/// <summary>An image of the product page to choose from.</summary>
public sealed partial class WebImageOption : ObservableObject
{
	public required string Url { get; init; }
	[ObservableProperty] private byte []? _bytes;
	[ObservableProperty] private ImageSource? _preview;
}

/// <summary>What the user takes over from the product page into a new product (KAN-303).</summary>
public sealed record ProductFromUrlResult(
	string Code,
	string Name,
	string? Dimensions,
	double? CostPrice,
	string? Description,
	byte []? Image,
	BrandModel? Brand,
	string? NewBrandName,
	SupplierModel? Supplier,
	string? NewSupplierName,
	string? NewSupplierCode,
	string? Currency,
	string? ArticleNumber,
	double? UnitPrice,
	string? SupplierDescription,
	string Url );

/// <summary>
/// The "product from URL" window (KAN-303): fetches the page once, proposes the values, and lets the user check and
/// complete them. Nothing is saved here; the product screen takes the result over as a new, unsaved product.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage( "Design", "CA1001:Types that own disposable fields should be disposable", Justification = "A view model made by the DI container: IDisposable would make the container keep every instance until the app closes. The CancellationTokenSource uses no wait handle or timer, so it holds nothing that needs releasing (KAN-438)." )]
public partial class ProductFromUrlViewModel : AsyncObservableObject
{
	private readonly IWebPageClient _client;
	private readonly List<BrandModel> _brands;
	private readonly List<SupplierModel> _suppliers;
	private readonly List<string?> _existingCodes;
	private readonly string? _userCurrency;
	private readonly IBrowserPageLoader? _browser;
	private CancellationTokenSource? _fetch;

	public ProductFromUrlViewModel( IWebPageClient client, IEnumerable<BrandModel> brands, IEnumerable<SupplierModel> suppliers,
		IEnumerable<string?> existingCodes, string? userCurrency, IBrowserPageLoader? browser = null )
	{
		_client = client;
		_browser = browser;
		_brands = brands.Where( b => b.BrandId > 0 ).OrderBy( b => b.BrandName ).ToList();
		_suppliers = suppliers.Where( s => s.Id > 0 ).OrderBy( s => s.Name ).ToList();
		_existingCodes = existingCodes.ToList();
		_userCurrency = userCurrency;
		FetchCommand = new AsyncRelayCommand( FetchAsync, () => !IsBusy );
	}

	public IReadOnlyList<BrandModel> Brands => _brands;
	public IReadOnlyList<SupplierModel> Suppliers => _suppliers;
	public IAsyncRelayCommand FetchCommand { get; }

	[ObservableProperty] private string _url = string.Empty;

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( FetchCommand ) )]
	[NotifyPropertyChangedFor( nameof( CanAccept ) )]
	private bool _isBusy;

	[ObservableProperty] private string? _message;

	/// <summary>The page was fetched: the fields are filled (as far as the page had data) and can be taken over.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( CanAccept ) )]
	private bool _hasResult;

	/// <summary>Taking over waits until the images are loaded, so the chosen image is not left out.</summary>
	public bool CanAccept => HasResult && !IsBusy;

	/// <summary>The URL the shown proposal was fetched from; the result keeps it even when the URL box is changed later.</summary>
	private string _fetchedUrl = string.Empty;

	// Product
	[ObservableProperty] private string _code = string.Empty;
	[ObservableProperty] private string _name = string.Empty;
	[ObservableProperty] private string? _dimensions;
	[ObservableProperty] private string? _costPriceText;
	[ObservableProperty] private string? _costPriceNote;
	[ObservableProperty] private string? _description;
	[ObservableProperty] private string? _ean;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( CreateNewBrandText ), nameof( CanCreateNewBrand ) )]
	private BrandModel? _selectedBrand;

	/// <summary>The brand of the page when it is not in the list yet.</summary>
	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( CreateNewBrandText ), nameof( CanCreateNewBrand ) )]
	private string? _newBrandName;

	[ObservableProperty] private bool _createNewBrand;

	public bool CanCreateNewBrand => SelectedBrand == null && !string.IsNullOrWhiteSpace( NewBrandName );
	public string CreateNewBrandText => string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlNewBrand, NewBrandName );

	// Supplier
	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( CreateNewSupplierText ), nameof( CanCreateNewSupplier ) )]
	private SupplierModel? _selectedSupplier;

	[ObservableProperty]
	[NotifyPropertyChangedFor( nameof( CreateNewSupplierText ), nameof( CanCreateNewSupplier ) )]
	private string? _newSupplierName;

	[ObservableProperty] private string? _newSupplierCode;
	[ObservableProperty] private bool _createNewSupplier;
	[ObservableProperty] private string? _articleNumber;
	[ObservableProperty] private string? _unitPriceText;
	[ObservableProperty] private string? _currency;
	[ObservableProperty] private string? _supplierDescription;

	public bool CanCreateNewSupplier => SelectedSupplier == null && !string.IsNullOrWhiteSpace( NewSupplierName );
	public string CreateNewSupplierText => string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlNewSupplier, NewSupplierName );

	// Images
	public ObservableCollection<WebImageOption> Images { get; } = [];
	[ObservableProperty] private WebImageOption? _selectedImage;

	partial void OnSelectedBrandChanged( BrandModel? value )
	{
		if ( value != null )
			CreateNewBrand = false;
	}

	partial void OnSelectedSupplierChanged( SupplierModel? value )
	{
		if ( value != null )
			CreateNewSupplier = false;
	}

	/// <summary>Fetches the page once and fills the fields with the proposal.</summary>
	internal async Task FetchAsync()
	{
		var url = Url?.Trim() ?? string.Empty;
		if ( !Uri.TryCreate( url, UriKind.Absolute, out var uri ) || uri.Scheme is not ("http" or "https") )
		{
			Message = Lang.ProductFromUrlInvalidUrl;
			return;
		}

		_fetch?.Cancel();
		_fetch = new CancellationTokenSource();
		var token = _fetch.Token;

		IsBusy = true;
		HasResult = false;
		Message = Lang.ProductFromUrlFetching;
		_fetchedUrl = url;
		try
		{
			var html = await GetPageAsync( url, token );
			var info = WebProductParser.Parse( html, url );
			ApplyProposal( info );
			Message = info.HasProductData ? Lang.ProductFromUrlHint : Lang.ProductFromUrlNoData;
			HasResult = true;
			await LoadImagesAsync( token );
		}
		catch ( WebPageException ex )
		{
			Message = ex.Message;
			ApplyProposal( new WebProductInfo { Url = url } );
			HasResult = true;
		}
		catch ( OperationCanceledException ) when ( token.IsCancellationRequested )
		{
		}
		finally
		{
			IsBusy = false;
		}
	}

	/// <summary>
	/// The page with a plain request; when the shop refuses that (429 or 403, Shopify shops such as Occre), once more
	/// through the built-in browser, which the shop does serve (KAN-304).
	/// </summary>
	private async Task<string> GetPageAsync( string url, CancellationToken token )
	{
		try
		{
			return await _client.GetPageAsync( url, token );
		}
		catch ( WebPageException refused ) when ( _browser != null && refused.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.Forbidden )
		{
			Message = Lang.ProductFromUrlTryingBrowser;
			try
			{
				return await _browser.GetPageAsync( url, token );
			}
			catch ( Exception failed ) when ( failed is not OperationCanceledException )
			{
				// Also a browser that cannot start (COM error): the user gets the reason and fills in by hand.
				throw new WebPageException( string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlBrowserFailed, refused.Message, failed.Message ), refused.StatusCode );
			}
		}
	}

	/// <summary>Fills the fields from what the page says (KAN-303 mapping).</summary>
	internal void ApplyProposal( WebProductInfo info )
	{
		Name = info.Name ?? string.Empty;
		Code = ProductProposal.Code( info.Name, _existingCodes );
		Dimensions = ProductProposal.Dimensions( info.Name );
		Description = info.Description;
		Ean = ProductProposal.Ean( info );
		Currency = info.Currency;

		var costPrice = ProductProposal.CostPrice( info, _userCurrency );
		CostPriceText = costPrice?.ToString( "0.00", CultureInfo.CurrentCulture );
		CostPriceNote = info.Price != null && costPrice == null
			? string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlCostPriceOtherCurrency, info.Currency )
			: null;

		SelectedBrand = ProductProposal.MatchBrand( info.Brand, info.Url, _brands );
		NewBrandName = SelectedBrand == null ? info.Brand : null;
		CreateNewBrand = CanCreateNewBrand;

		SelectedSupplier = ProductProposal.MatchSupplier( info.Url, _suppliers );
		NewSupplierName = SelectedSupplier == null ? ProductProposal.SupplierName( info ) : null;
		NewSupplierCode = SelectedSupplier == null ? ProductProposal.SupplierCode( info.Url ) : null;
		CreateNewSupplier = CanCreateNewSupplier;

		ArticleNumber = ProductProposal.ArticleNumber( info );
		UnitPriceText = info.Price?.ToString( "0.00", CultureInfo.CurrentCulture );
		SupplierDescription = info.Name;

		Images.Clear();
		foreach ( var image in info.Images )
			Images.Add( new WebImageOption { Url = image } );
		SelectedImage = Images.FirstOrDefault();
	}

	/// <summary>Downloads the images for the choice; an image that fails or cannot be shown is left out.</summary>
	private async Task LoadImagesAsync( CancellationToken token )
	{
		// At most 8 images to choose from: one request each.
		foreach ( var extra in Images.Skip( 8 ).ToList() )
			Images.Remove( extra );

		foreach ( var option in Images.ToList() )
		{
			try
			{
				option.Bytes = await _client.GetImageAsync( option.Url, token );
				option.Preview = CreatePreview( option.Bytes );
			}
			catch ( Exception ex ) when ( ex is not OperationCanceledException )
			{
				// Not every image can be fetched or decoded; the others remain.
			}

			if ( option.Preview == null )
				Images.Remove( option );
		}

		if ( SelectedImage == null || !Images.Contains( SelectedImage ) )
			SelectedImage = Images.FirstOrDefault();
	}

	/// <summary>A preview for the choice; null when WPF cannot decode the format.</summary>
	internal static Func<byte [], ImageSource?> CreatePreview { get; set; } = bytes =>
	{
		using var stream = new MemoryStream( bytes );
		var image = new BitmapImage();
		image.BeginInit();
		image.CacheOption = BitmapCacheOption.OnLoad;
		image.DecodePixelWidth = 160;
		image.StreamSource = stream;
		image.EndInit();
		image.Freeze();
		return image;
	};

	/// <summary>The result to take over, or the reason why not (shown to the user).</summary>
	public (ProductFromUrlResult? Result, string? Error) CreateResult()
	{
		if ( string.IsNullOrWhiteSpace( Code ) )
			return (null, Lang.ProductFromUrlCodeRequired);
		if ( string.IsNullOrWhiteSpace( Name ) )
			return (null, Lang.ProductFromUrlNameRequired);
		if ( !TryParsePrice( CostPriceText, out var costPrice ) || !TryParsePrice( UnitPriceText, out var unitPrice ) )
			return (null, Lang.ProductFromUrlInvalidPrice);

		var code = Code.Trim();
		if ( code.Length > ProductProposal.CodeMaxLength )
			code = code [ ..ProductProposal.CodeMaxLength ];
		if ( _existingCodes.Any( existing => string.Equals( existing?.Trim(), code, StringComparison.OrdinalIgnoreCase ) ) )
			return (null, string.Format( CultureInfo.CurrentCulture, Lang.ProductFromUrlCodeExists, code ));

		return (new ProductFromUrlResult(
			code,
			Name.Trim(),
			string.IsNullOrWhiteSpace( Dimensions ) ? null : Dimensions.Trim(),
			costPrice,
			string.IsNullOrWhiteSpace( Description ) ? null : Description.Trim(),
			SelectedImage?.Bytes,
			SelectedBrand,
			SelectedBrand == null && CreateNewBrand ? NewBrandName?.Trim() : null,
			SelectedSupplier,
			SelectedSupplier == null && CreateNewSupplier ? NewSupplierName?.Trim() : null,
			SelectedSupplier == null && CreateNewSupplier ? NewSupplierCode?.Trim() : null,
			Currency,
			string.IsNullOrWhiteSpace( ArticleNumber ) ? null : ArticleNumber.Trim(),
			unitPrice,
			string.IsNullOrWhiteSpace( SupplierDescription ) ? null : SupplierDescription.Trim(),
			_fetchedUrl), null);
	}

	private static bool TryParsePrice( string? text, out double? price )
	{
		price = null;
		if ( string.IsNullOrWhiteSpace( text ) )
			return true;

		// No thousands separators: in Dutch "2.95" would otherwise be read as 295.
		const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite;
		if ( double.TryParse( text, style, CultureInfo.CurrentCulture, out var value ) && value >= 0 )
		{
			price = value;
			return true;
		}

		return false;
	}
}
