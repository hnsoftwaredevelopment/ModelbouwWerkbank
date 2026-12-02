namespace Modelbouwer.Helpers;

/// <summary>The answer to "there are unsaved changes" (KAN-299).</summary>
public enum UnsavedChoice
{
	/// <summary>Save first, then continue.</summary>
	Save,

	/// <summary>Throw the changes away and continue.</summary>
	Discard,

	/// <summary>Stay where you are.</summary>
	Cancel
}

/// <summary>
/// A screen that can hold unsaved changes and wants to be asked before the user leaves it (KAN-299). The navigation
/// view model asks the current screen before it opens another one.
/// </summary>
public interface ILeaveGuard
{
	/// <summary>
	/// True when the user may leave now. False means stay; when the user chose to save, the screen saves and calls
	/// <paramref name="continueLeaving"/> itself once the save succeeded.
	/// </summary>
	bool ConfirmLeave( Action continueLeaving );
}

/// <summary>
/// The standard question for unsaved changes: Save, Discard or Cancel. Its own window, because MessageBox shows
/// Yes/No/Cancel in the language of Windows instead of the language of the settings.
/// </summary>
public static class UnsavedChangesDialog
{
	public static UnsavedChoice Ask( string message )
	{
		var window = new Modelbouwer.Views.UnsavedChangesWindow( message ) { Owner = Application.Current?.MainWindow };
		return window.ShowDialog() == true ? window.Choice : UnsavedChoice.Cancel;
	}
}
