namespace Modelbouwer.ViewModels;

/// <summary>
/// KAN-384: a list whose items are added and renamed in the list itself, without a detail panel. The list (see
/// <see cref="Helpers.InlineEdit"/>) opens the name cell for editing when the view model asks, and reports back how the
/// edit ended: Enter commits, Escape cancels.
/// </summary>
public interface IInlineEditSource
{
	/// <summary>Open the name cell of this item for editing: a new item, or Rename.</summary>
	event EventHandler<object>? InlineEditRequested;

	/// <summary>The user starts editing the name of this item (also by F2 or a double click).</summary>
	void BeginInlineEdit( object item );

	/// <summary>Enter: keeps the name. True when the edit is done; false keeps the cell open (the reason was shown).</summary>
	Task<bool> CommitInlineEditAsync( object item );

	/// <summary>Escape: a new item disappears, a renamed item gets its old name back.</summary>
	void CancelInlineEdit( object item );

	// For the context menu of the list (KAN-392): the same commands as the toolbar

	ICommand AddCommand { get; }
	ICommand RenameCommand { get; }
	ICommand DeleteCommand { get; }
}
