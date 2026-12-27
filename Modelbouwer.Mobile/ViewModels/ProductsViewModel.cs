using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Modelbouwer.Mobile.Models;
using Modelbouwer.Mobile.Services;

namespace Modelbouwer.Mobile.ViewModels;

public partial class ProductsViewModel : BaseViewModel
{
	private readonly IMobileWorkspaceService workspace;

	[ObservableProperty] private MobileProduct? selectedProduct;
	[ObservableProperty] private MobileProduct? listSelection;
	[ObservableProperty] private ProductChoice? selectedBrand;
	[ObservableProperty] private ProductChoice? selectedLocation;
	public ObservableCollection<ProductChoice> Brands => workspace.Brands;
	public ObservableCollection<ProductChoice> Locations => workspace.Locations;
	[ObservableProperty] private MobileCategory? selectedCategory;
	[ObservableProperty] private MobileUnit? selectedUnit;

	public ProductsViewModel( IMobileWorkspaceService workspace )
	{
		this.workspace = workspace;
		Title = "Producten";
	}

	public ObservableCollection<MobileProduct> Products => workspace.Products;
	public ObservableCollection<MobileCategory> Categories => workspace.Categories;
	public ObservableCollection<MobileUnit> Units => workspace.Units;

	[RelayCommand]
	private Task LoadAsync()
	{
		return RunBusyAsync( async () =>
		{
			await workspace.LoadAsync();

			// A list reset can clear ListSelection. The editor still holds the
			// latest choice, including changes made while the load was pending.
			var current = SelectedProduct;
			if ( current is not { Id: 0 } )
			{
				ListSelection = Products.FirstOrDefault( p => p.Id == current?.Id ) ?? Products.FirstOrDefault();
				SelectedProduct = ListSelection;
			}

			// Refresh pickers even when the editor kept the same product.
			if ( ReferenceEquals( current, SelectedProduct ) )
				SyncSelectionsFromProduct();
		}, "Database geladen." );
	}

	[RelayCommand]
	private void NewProduct()
	{
		if ( IsBusy ) return;
		ListSelection = null;
		SelectedProduct = new MobileProduct();
		StatusText = "Vul de productgegevens in en kies Opslaan.";
	}

	partial void OnListSelectionChanged( MobileProduct? value )
	{
		if ( value != null ) SelectedProduct = value;
	}

	[RelayCommand]
	private Task SaveProductAsync()
	{
		var product = SelectedProduct;
		if ( product is null || string.IsNullOrWhiteSpace( product.Code ) || string.IsNullOrWhiteSpace( product.Name )
			|| SelectedBrand is null || SelectedLocation is null || SelectedCategory is null || SelectedUnit is null )
		{
			StatusText = "Vul code en naam in en kies merk, opslaglocatie, categorie en eenheid.";
			return Task.CompletedTask;
		}
		return RunBusyAsync( async () =>
		{
			if ( product.Id == 0 )
				await workspace.AddProductAsync( product );
			else
				await workspace.UpdateProductAsync( product );
			if ( ReferenceEquals( SelectedProduct, product ) )
				ListSelection = product;
		}, "Product opgeslagen." );
	}

	partial void OnSelectedProductChanged( MobileProduct? value )
	{
		SyncSelectionsFromProduct();
	}

	partial void OnSelectedBrandChanged( ProductChoice? value )
	{
		if ( SelectedProduct != null && value != null )
			SelectedProduct.BrandId = value.Id;
	}

	partial void OnSelectedLocationChanged( ProductChoice? value )
	{
		if ( SelectedProduct != null && value != null )
			SelectedProduct.StorageId = value.Id;
	}

	partial void OnSelectedCategoryChanged( MobileCategory? value )
	{
		if ( SelectedProduct is null || value is null )
			return;

		SelectedProduct.CategoryId = value.Id;
		SelectedProduct.Category = value.Name;
	}

	partial void OnSelectedUnitChanged( MobileUnit? value )
	{
		if ( SelectedProduct is null || value is null )
			return;

		SelectedProduct.UnitId = value.Id;
		SelectedProduct.Unit = value.Name;
	}

	private void SyncSelectionsFromProduct()
	{
		var product = SelectedProduct;
		SelectedBrand = Brands.FirstOrDefault( x => x.Id == product?.BrandId );
		SelectedLocation = Locations.FirstOrDefault( x => x.Id == product?.StorageId );
		SelectedCategory = Categories.FirstOrDefault( category => category.Id == product?.CategoryId );
		SelectedUnit = Units.FirstOrDefault( unit => unit.Id == product?.UnitId );
	}
}
