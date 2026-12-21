namespace Modelbouwer.Models;

public partial class WorkTypeModel : ObservableObject
{
	[ObservableProperty] private int _worktypeId;
	[ObservableProperty] private int? _parentId;
	[ObservableProperty] private string _worktypeName = string.Empty;

	[ObservableProperty] private ObservableCollection<WorkTypeModel> _children = [ ];

	public static readonly Dictionary<string, string[]> ColumnMappings = new()
	{
		[nameof(WorktypeId)] = [ "ID" ],
		[nameof(ParentId)] = [ "Parent" ],

		[nameof(WorktypeName)] = [
			"Werksoort",
			"WorkType",
			"Arbeitsart" ]
	};
}