namespace Modelbouwer.Helpers;

/// <summary>
/// Opens a screen with one item selected (KAN-149). A caller requests the item; the navigation view model opens the
/// screen and the screen's view model takes the pending id once its items are loaded.
/// </summary>
public static class ItemNavigator
{
	private static readonly Dictionary<MasterDataKind, int> Pending = [];
	private static readonly Lock Gate = new();

	/// <summary>Raised after a request; the navigation view model opens the screen for the kind.</summary>
	public static event Action<MasterDataKind>? Requested;

	public static void Request( MasterDataKind kind, int id )
	{
		lock ( Gate )
			Pending [ kind ] = id;

		Requested?.Invoke( kind );
	}

	/// <summary>Takes (and removes) the pending id for a screen.</summary>
	public static bool TryTake( MasterDataKind kind, out int id )
	{
		lock ( Gate )
			return Pending.Remove( kind, out id );
	}

	/// <summary>For tests: forget all pending requests.</summary>
	internal static void Clear()
	{
		lock ( Gate )
			Pending.Clear();
	}
}
