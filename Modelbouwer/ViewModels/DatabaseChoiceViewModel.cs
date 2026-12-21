using CommunityToolkit.Mvvm.Input;

namespace Modelbouwer.ViewModels;

/// <summary>A database choice with its text for the settings screen.</summary>
public sealed record DatabaseChoiceOption( DatabaseChoice Value, string DisplayName );

/// <summary>
/// KAN-382: in a development version the settings screen shows which database the app uses and lets the developer
/// choose the NAS, the local test server or automatic, followed by a restart. Not shown in an installed version.
/// </summary>
public partial class DatabaseChoiceViewModel : ObservableObject
{
	private readonly DatabaseChoice _saved;
	private readonly Action<DatabaseChoice> _restart;

	public DatabaseChoiceViewModel()
		: this( DatabaseSelector.IsDevelopmentBuild, DBConnect.Current, DatabaseChoiceStore.Load(), App.RestartWithDatabase )
	{
	}

	public DatabaseChoiceViewModel( bool development, DatabaseConnection? current, DatabaseChoice saved, Action<DatabaseChoice> restart )
	{
		IsVisible = development;
		_saved = saved;
		_restart = restart;
		_selectedChoice = saved;
		CurrentText = current == null
			? string.Empty
			: string.Format( CultureInfo.CurrentCulture, Lang.DatabaseCurrentConnection, DatabaseSelector.DisplayName( current ) );
	}

	public bool IsVisible { get; }

	public string CurrentText { get; }

	public IReadOnlyList<DatabaseChoiceOption> Options { get; } =
	[
		new( DatabaseChoice.Automatic, Lang.DatabaseChoiceAutomatic ),
		new( DatabaseChoice.Production, Lang.DatabaseChoiceProduction ),
		new( DatabaseChoice.Test, Lang.DatabaseChoiceTest )
	];

	[ObservableProperty]
	[NotifyCanExecuteChangedFor( nameof( RestartCommand ) )]
	private DatabaseChoice _selectedChoice;

	/// <summary>Keeps the choice and starts the app again with it.</summary>
	[RelayCommand( CanExecute = nameof( CanRestart ) )]
	private void Restart() => _restart( SelectedChoice );

	private bool CanRestart() => IsVisible;

	/// <summary>The choice differs from the one the app started with.</summary>
	public bool IsChanged => SelectedChoice != _saved;

	partial void OnSelectedChoiceChanged( DatabaseChoice value ) => OnPropertyChanged( nameof( IsChanged ) );
}
