namespace Modelbouwer.ViewModels;

/// <summary>A screen whose tree can be rearranged by dragging (KAN-359). Used by <see cref="Helpers.TreeGridDragMove"/>.</summary>
public interface ITreeMoveTarget
{
	/// <summary>True when <paramref name="item"/> may get <paramref name="newParent"/> as parent (null: top level).</summary>
	bool CanMove( object item, object? newParent );

	/// <summary>Moves the item and saves it at once; true when it moved.</summary>
	Task<bool> MoveAsync( object item, object? newParent );
}

/// <summary>
/// Moving an item to another parent in the tree screens (categories, work types, storage locations; KAN-359). The
/// move is saved at once. An item can never be placed under itself or under one of its own sub items.
/// </summary>
public abstract partial class EntityPageViewModel<T> : ITreeMoveTarget
{
	/// <summary>True for the tree screens; they also override <see cref="GetParentId"/> and <see cref="SetParentId"/>.</summary>
	protected virtual bool SupportsMove => false;

	protected virtual int? GetParentId( T item ) => null;

	protected virtual void SetParentId( T item, int? parentId ) { }

	/// <summary>0 and null both mean "top level".</summary>
	private static int? TopLevelAsNull( int? parentId ) => parentId is > 0 ? parentId : null;

	internal bool CanMove( T item, T? newParent )
	{
		if ( !SupportsMove || IsSaving || IsLoading || item == null )
			return false;

		var id = GetId( item );
		if ( id == 0 )
			return false; // a new item that is not saved yet

		int? target = newParent == null ? null : GetId( newParent );
		if ( target == 0 )
			return false;

		if ( TopLevelAsNull( GetParentId( item ) ) == target )
			return false; // already there

		// Not under itself or under one of its own sub items: walk up from the new parent
		var parents = new Dictionary<int, int?>();
		foreach ( var i in Items )
			parents.TryAdd( GetId( i ), TopLevelAsNull( GetParentId( i ) ) );

		var steps = 0;
		for ( var p = target; p != null; p = parents.TryGetValue( p.Value, out var next ) ? next : null )
		{
			if ( p == id || ++steps > parents.Count )
				return false; // under itself, or a broken chain in the data
		}

		return true;
	}

	internal async Task<bool> MoveAsync( T item, T? newParent )
	{
		if ( !CanMove( item, newParent ) )
			return false;

		// A move saves the item; edits that are not saved yet would be saved along without the user asking for it
		if ( HasUnsavedChanges )
		{
			ShowMessage( Lang.TreeMoveSaveFirst, MessageBoxImage.Information );
			return false;
		}

		var oldParent = GetParentId( item );
		IsSaving = true;
		try
		{
			SetParentId( item, newParent == null ? null : GetId( newParent ) );
			await UpdateAsync( item, CancellationToken.None );
		}
		catch ( Exception ex ) when ( ex is not OperationCanceledException )
		{
			SetParentId( item, oldParent );
			Debug.WriteLine( $"Move failed: {ex}" );
			ShowMessage( $"{Lang.generalSaveFailedMessage}\n\n{ex.Message}", MessageBoxImage.Error );
			HasUnsavedChanges = false;
			return false;
		}
		finally
		{
			IsSaving = false;
		}

		// Rebuild the tree from the database and keep the moved item selected
		var id = GetId( item );
		await ReloadAsync( CancellationToken.None );
		if ( Items.FirstOrDefault( i => GetId( i ) == id ) is { } moved )
			SelectedItem = moved;

		HasUnsavedChanges = false;
		return true;
	}

	bool ITreeMoveTarget.CanMove( object item, object? newParent ) =>
		item is T t && ( newParent is null || newParent is T ) && CanMove( t, newParent is T p ? p : default );

	Task<bool> ITreeMoveTarget.MoveAsync( object item, object? newParent ) =>
		item is T t && ( newParent is null || newParent is T ) ? MoveAsync( t, newParent is T p ? p : default ) : Task.FromResult( false );
}
