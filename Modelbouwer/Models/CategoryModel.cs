namespace Modelbouwer.Models;

public partial class CategoryModel : ObservableObject
{
	[ObservableProperty] private int _categoryId;

	[ObservableProperty] private int? _parentId;

	[ObservableProperty] private CategoryModel? _parent = null;

	[ObservableProperty] private string _categoryName = string.Empty;

	public ObservableCollection<CategoryModel> Children { get; set; } = [ ];

	public static readonly Dictionary<string, string[]> ColumnMappings = new()
	{
		[nameof(CategoryId)] = [ "ID" ],
		[nameof(ParentId)] = [ "Parent" ],

		[nameof(CategoryName)] = [
			"Categorie",
			"Category",
			"Kategorie" ]
	};
}