using System.Windows;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-90: delete, validation and command states of the project screen.</summary>
[TestClass]
public class ProjectPageViewModelCrudTests
{
	private Mock<IProjectService> _service = null!;
	private List<ProjectModel> _stored = null!;
	private readonly List<string> _confirmations = [ ];
	private readonly List<(string Text, MessageBoxImage Image)> _messages = [ ];
	private bool _answer = true;

	[TestInitialize]
	public void Setup()
	{
		_stored =
		[
			new() { ProjectId = 3, ProjectName = "Bismarck" },
			new() { ProjectId = 9, ProjectName = "Victory" }
		];
		_service = new Mock<IProjectService>();
		_service.Setup( s => s.GetAllProjectsAsync( It.IsAny<CancellationToken>() ) )
			.ReturnsAsync( () => _stored.Select( p => new ProjectModel { ProjectId = p.ProjectId, ProjectName = p.ProjectName } ).ToList() );
	}

	private async Task<ProjectPageViewModel> CreateAsync( params string [ ] validationErrors )
	{
		var result = new ValidationResult();
		result.Errors.AddRange( validationErrors );
		var validator = new Mock<IEntityValidator<ProjectModel>>();
		validator.Setup( v => v.ValidateAsync( It.IsAny<ProjectModel>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( result );
		var vm = new ProjectPageViewModel( _service.Object, validator.Object, new Mock<ITimeRegistrationService>().Object )
		{
			ConfirmDelete = text => { _confirmations.Add( text ); return _answer; },
			ShowMessage = ( text, image ) => _messages.Add( (text, image) )
		};
		await WaitUntilAsync( () => vm.Projects.Count == _stored.Count );
		return vm;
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

	[TestMethod]
	public async Task Delete_Confirmed_DeletesTheProjectAndReloads()
	{
		var vm = await CreateAsync();
		_service.Setup( s => s.DeleteProjectAsync( 3, It.IsAny<CancellationToken>() ) ).Returns( Task.CompletedTask ).Callback( () => _stored.RemoveAll( p => p.ProjectId == 3 ) );
		vm.SelectedProject = vm.Projects.Single( p => p.ProjectId == 3 );

		await vm.DeleteCommand.ExecuteAsync( null );

		StringAssert.Contains( _confirmations.Single(), "Bismarck" );
		Assert.IsFalse( vm.Projects.Any( p => p.ProjectId == 3 ) );
	}

	[TestMethod]
	public async Task Delete_Declined_KeepsTheProject()
	{
		var vm = await CreateAsync();
		_answer = false;
		vm.SelectedProject = vm.Projects.Single( p => p.ProjectId == 3 );

		await vm.DeleteCommand.ExecuteAsync( null );

		_service.Verify( s => s.DeleteProjectAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ), Times.Never );
	}

	[TestMethod]
	public async Task Delete_ProjectWithHours_ShowsWhy()
	{
		var vm = await CreateAsync();
		_service.Setup( s => s.DeleteProjectAsync( 9, It.IsAny<CancellationToken>() ) ).ThrowsAsync( new EntityInUseException( "Victory heeft geboekte uren." ) );
		vm.SelectedProject = vm.Projects.Single( p => p.ProjectId == 9 );

		await vm.DeleteCommand.ExecuteAsync( null );

		Assert.AreEqual( ("Victory heeft geboekte uren.", MessageBoxImage.Information), _messages.Single() );
		Assert.IsTrue( vm.Projects.Any( p => p.ProjectId == 9 ) );
	}

	[TestMethod]
	public async Task Save_Invalid_ShowsTheErrorsAndSavesNothing()
	{
		var vm = await CreateAsync( "Projectnaam is verplicht." );
		vm.AddProjectCommand.Execute( null );

		await vm.SaveProjectCommand.ExecuteAsync( null );

		Assert.AreEqual( ("Projectnaam is verplicht.", MessageBoxImage.Error), _messages.Single() );
		_service.Verify( s => s.InsertNewProjectAsync( It.IsAny<Dictionary<string, object?>>(), It.IsAny<CancellationToken>() ), Times.Never );
		Assert.AreEqual( 0, vm.SelectedProject?.ProjectId, "The new project is still there to correct." );
	}

	[TestMethod]
	public async Task Commands_FollowTheSelection()
	{
		var vm = await CreateAsync();

		Assert.IsTrue( vm.DeleteCommand.CanExecute( null ) );
		Assert.IsFalse( vm.SaveProjectCommand.CanExecute( null ) );

		vm.SelectedProject = null;
		Assert.IsFalse( vm.DeleteCommand.CanExecute( null ) );
	}
}
