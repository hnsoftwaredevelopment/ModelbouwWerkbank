using System.Globalization;

namespace Modelbouwer.UnitTests.ViewModels;

/// <summary>KAN-405: Time and material asks before leaving with hours or material that are not saved.</summary>
[TestClass]
public class TimeRegistrationLeaveGuardTests
{
	private Mock<ITimeRegistrationService> _service = null!;
	private TimeRegistrationViewModel _vm = null!;
	private List<string> _warnings = null!;

	[TestInitialize]
	public async Task CreateAsync()
	{
		_service = new Mock<ITimeRegistrationService>();
		_service.Setup( s => s.GetCultureAsync() ).ReturnsAsync( CultureInfo.InvariantCulture );
		_service.Setup( s => s.GetHourRateAsync() ).ReturnsAsync( 15 );
		_service.Setup( s => s.GetTimeEntriesByProjectAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( () => [] );
		_service.Setup( s => s.GetMaterialUsageByProjectAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ) ).ReturnsAsync( () => [] );
		_service.Setup( s => s.GetMaterialUsageByProjectAsync( It.IsAny<int>() ) ).ReturnsAsync( () => [] );
		_service.Setup( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ) ).ReturnsAsync( 1 );
		_service.Setup( s => s.InsertMaterialUsageAsync( It.IsAny<MaterialUsageModel>() ) ).ReturnsAsync( 1 );

		var projects = new Mock<IProjectService>();
		projects.Setup( s => s.GetAllProjectsAsync() ).ReturnsAsync( () => [new ProjectModel { ProjectId = 5, ProjectName = "Endeavour" }, new ProjectModel { ProjectId = 4, ProjectName = "Pandora" }] );
		var products = new Mock<IProductService>();
		products.Setup( s => s.GetAllProductsAsync() ).ReturnsAsync( () => [new ProductModel { ProductId = 7, ProductName = "Garen", ProductPrice = 2 }] );
		var worktypes = new Mock<IWorkTypeService>();
		worktypes.Setup( s => s.GetAllWorkTypesAsync() ).ReturnsAsync( () => [new WorkTypeModel { WorktypeId = 3, WorktypeName = "Romp" }] );
		var categories = new Mock<ICategoryService>();
		categories.Setup( s => s.GetAllCategorysAsync() ).ReturnsAsync( () => [] );

		_warnings = [];
		_vm = new TimeRegistrationViewModel( _service.Object, projects.Object, products.Object, worktypes.Object, categories.Object )
		{
			ShowWarning = ( message, _ ) => _warnings.Add( message ),
			Later = action => action()
		};

		await WaitUntilAsync( () => _vm.SelectedProject != null && _vm.SelectedWorktype != null && _vm.SelectedProduct != null );
		await WaitUntilAsync( () => !_vm.HasUnsavedChanges );
	}

	[TestMethod]
	public void Leave_WithoutChanges_DoesNotAsk()
	{
		var asked = false;
		_vm.AskUnsaved = _ => { asked = true; return UnsavedChoice.Cancel; };

		Assert.IsTrue( _vm.ConfirmLeave( () => { } ) );
		Assert.IsFalse( asked );
	}

	[TestMethod]
	public void Leave_NewHours_Asks_AndCancelStays()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Cancel;

		Assert.IsFalse( _vm.ConfirmLeave( () => Assert.Fail( "Cancel stays on the screen." ) ) );
		Assert.IsTrue( _vm.HasUnsavedChanges );
		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Never );
	}

	[TestMethod]
	public void Leave_Discard_LeavesWithoutSaving()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Discard;

		Assert.IsTrue( _vm.ConfirmLeave( () => { } ) );
		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Never );
	}

	[TestMethod]
	public async Task Leave_Save_SavesHoursAndMaterialThenLeaves()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Save;
		var left = new TaskCompletionSource();

		Assert.IsFalse( _vm.ConfirmLeave( () => left.TrySetResult() ), "The screen leaves itself once both lists are saved." );

		Assert.AreSame( left.Task, await Task.WhenAny( left.Task, Task.Delay( 5000 ) ), "Left after the save." );
		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Once );
		_service.Verify( s => s.InsertMaterialUsageAsync( It.IsAny<MaterialUsageModel>() ), Times.Once );
		Assert.IsFalse( _vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Leave_SaveOfHoursThatIsRefused_StaysAndKeepsTheMaterial()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.SelectedTimeEntry!.EndTime = "08:00"; // before the start: the save refuses it
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Save;
		var left = false;

		Assert.IsFalse( _vm.ConfirmLeave( () => left = true ) );
		await WaitUntilAsync( () => _warnings.Count > 0 );
		await Task.Delay( 200 );

		Assert.IsFalse( left, "A save the validation refuses keeps the screen." );
		Assert.AreEqual( 0, _vm.SelectedTabIndex, "KAN-434: the tab of the wrong row opens." );
		Assert.AreSame( _vm.TimeEntries.Single(), _vm.SelectedTimeEntry, "KAN-434: the wrong row is selected." );
		Assert.IsTrue( _vm.HasUnsavedTimeChanges );
		Assert.IsTrue( _vm.HasUnsavedMaterialChanges, "The material is not saved while the hours are refused." );
		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Never );
		_service.Verify( s => s.InsertMaterialUsageAsync( It.IsAny<MaterialUsageModel>() ), Times.Never );
	}

	/// <summary>KAN-434: one save stores the hours and the material together.</summary>
	[TestMethod]
	public async Task Save_StoresHoursAndMaterialTogether()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );

		await _vm.SaveCommand.ExecuteAsync( null );

		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Once );
		_service.Verify( s => s.InsertMaterialUsageAsync( It.IsAny<MaterialUsageModel>() ), Times.Once );
		Assert.IsFalse( _vm.HasUnsavedChanges );
	}

	/// <summary>KAN-434: all or nothing; a wrong material row keeps the hours unsaved too, and its tab and row show.</summary>
	[TestMethod]
	public async Task Save_WrongMaterial_SavesNothingAndShowsTheRow()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );
		var usage = _vm.MaterialUsages.Single();
		_vm.MaterialAmount = 0; // the selected row follows the field
		_vm.SelectedTabIndex = 0;

		await _vm.SaveCommand.ExecuteAsync( null );

		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Never );
		_service.Verify( s => s.InsertMaterialUsageAsync( It.IsAny<MaterialUsageModel>() ), Times.Never );
		Assert.AreEqual( 1, _vm.SelectedTabIndex );
		Assert.AreSame( usage, _vm.SelectedMaterialUsage );
		Assert.AreEqual( 1, _warnings.Count );
		Assert.IsTrue( _vm.HasUnsavedTimeChanges );
		Assert.IsTrue( _vm.HasUnsavedMaterialChanges );
	}

	// KAN-430: another project with hours or material that are not saved

	[TestMethod]
	public void OtherProject_WithoutChanges_DoesNotAsk()
	{
		var other = _vm.Projects.Single( p => p.ProjectId == 4 );
		_vm.AskUnsaved = _ => { Assert.Fail( "Nothing to ask." ); return UnsavedChoice.Cancel; };

		_vm.SelectedProject = other;

		Assert.AreSame( other, _vm.SelectedProject );
	}

	[TestMethod]
	public void OtherProject_Cancel_StaysWithTheRows()
	{
		var first = _vm.SelectedProject;
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Cancel;
		var raised = new List<string?>();
		_vm.PropertyChanged += ( _, e ) => raised.Add( e.PropertyName );

		_vm.SelectedProject = _vm.Projects.Single( p => p.ProjectId == 4 );

		Assert.AreSame( first, _vm.SelectedProject );
		Assert.AreEqual( 1, _vm.TimeEntries.Count, "The new row is still there." );
		CollectionAssert.Contains( raised, nameof( TimeRegistrationViewModel.SelectedProject ), "The list shows this project again." );
	}

	[TestMethod]
	public async Task OtherProject_Discard_SwitchesWithoutSaving()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Discard;
		var other = _vm.Projects.Single( p => p.ProjectId == 4 );

		_vm.SelectedProject = other;

		Assert.AreEqual( 0, _vm.TimeEntries.Count, "PR #104 review: the discarded row goes at once, not only after the load." );
		Assert.AreSame( other, _vm.SelectedProject );
		Assert.IsFalse( _vm.HasUnsavedChanges );
		_service.Verify( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ), Times.Never );
	}

	[TestMethod]
	public async Task OtherProject_Save_SavesFirstThenSwitches()
	{
		var first = _vm.SelectedProject!;
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Save;
		var other = _vm.Projects.Single( p => p.ProjectId == 4 );

		_vm.SelectedProject = other;
		await WaitUntilAsync( () => ReferenceEquals( _vm.SelectedProject, other ) );

		_service.Verify( s => s.InsertMaterialUsageAsync( It.Is<MaterialUsageModel>( u => u.ProjectId == first.ProjectId ) ), Times.Once );
		Assert.IsFalse( _vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task OtherProject_SaveRefused_StaysWithTheRows()
	{
		var first = _vm.SelectedProject;
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.SelectedTimeEntry!.EndTime = "08:00";
		_vm.AskUnsaved = _ => UnsavedChoice.Save;

		_vm.SelectedProject = _vm.Projects.Single( p => p.ProjectId == 4 );
		await WaitUntilAsync( () => _warnings.Count > 0 );
		await WaitUntilAsync( () => _vm.IsEditable );

		Assert.AreSame( first, _vm.SelectedProject );
		Assert.AreEqual( 1, _vm.TimeEntries.Count );
	}

	/// <summary>PR #104 review: discarded rows must not wait for a load that may fail, or a later save takes them along.</summary>
	[TestMethod]
	public async Task Refresh_DiscardAndTheLoadFails_LeavesNothingToSave()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		_service.Setup( s => s.GetTimeEntriesByProjectAsync( It.IsAny<int>(), It.IsAny<CancellationToken>() ) )
			.ThrowsAsync( new InvalidOperationException( "connection lost" ) );
		_vm.AskUnsaved = _ => UnsavedChoice.Discard;

		await _vm.RefreshCommand.ExecuteAsync( null ).ContinueWith( _ => { } );

		Assert.AreEqual( 0, _vm.TimeEntries.Count );
		Assert.IsFalse( _vm.HasUnsavedChanges );
	}

	/// <summary>PR #104 review: a saved row loses its * and italics at once, also when the rest of the save stops.</summary>
	[TestMethod]
	public void SavedRow_LosesItsMarker()
	{
		var entry = new TimeEntryModel { State = TimeEntryModel.RecordState.Added };
		var usage = new MaterialUsageModel { State = MaterialUsageModel.RecordState.Added };
		var raised = new List<string?>();
		entry.PropertyChanged += ( _, e ) => raised.Add( "time " + e.PropertyName );
		usage.PropertyChanged += ( _, e ) => raised.Add( "material " + e.PropertyName );

		entry.State = TimeEntryModel.RecordState.Unchanged;
		usage.State = MaterialUsageModel.RecordState.Unchanged;

		CollectionAssert.Contains( raised, "time " + nameof( TimeEntryModel.StatusMarker ) );
		CollectionAssert.Contains( raised, "material " + nameof( MaterialUsageModel.StatusMarker ) );
		Assert.AreEqual( string.Empty, entry.StatusMarker );
	}

	[TestMethod]
	public void Refresh_WithChanges_AsksAndCancelKeepsThem()
	{
		_vm.AddTimeEntryCommand.Execute( null );
		var asked = false;
		_vm.AskUnsaved = _ => { asked = true; return UnsavedChoice.Cancel; };

		_vm.RefreshCommand.Execute( null );

		Assert.IsTrue( asked );
		Assert.AreEqual( 1, _vm.TimeEntries.Count );
		Assert.IsTrue( _vm.HasUnsavedChanges );
	}

	// PR #100 review

	[TestMethod]
	public async Task Leave_SaveWithADatabaseError_ShowsItAndStays()
	{
		_service.Setup( s => s.InsertTimeEntryAsync( It.IsAny<TimeEntryModel>() ) ).ThrowsAsync( new InvalidOperationException( "connection lost" ) );
		var errors = new List<string>();
		_vm.ShowError = ( message, _ ) => errors.Add( message );
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Save;
		var left = false;

		Assert.IsFalse( _vm.ConfirmLeave( () => left = true ) );
		await WaitUntilAsync( () => errors.Count > 0 );
		await WaitUntilAsync( () => _vm.IsEditable );

		CollectionAssert.AreEqual( new [] { "connection lost" }, errors );
		Assert.IsFalse( left );
		Assert.IsTrue( _vm.HasUnsavedTimeChanges );
	}

	[TestMethod]
	public async Task Leave_WhileSaving_NothingCanBeAddedOrChanged()
	{
		var insert = new TaskCompletionSource<int>();
		_service.Setup( s => s.InsertMaterialUsageAsync( It.IsAny<MaterialUsageModel>() ) ).Returns( () => insert.Task );
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );
		_vm.AskUnsaved = _ => UnsavedChoice.Save;
		var left = new TaskCompletionSource();

		Assert.IsFalse( _vm.ConfirmLeave( () => left.TrySetResult() ) );
		await WaitUntilAsync( () => !_vm.IsEditable );

		Assert.IsFalse( _vm.AddTimeEntryCommand.CanExecute( null ) );
		Assert.IsFalse( _vm.AddMaterialUsageCommand.CanExecute( null ) );
		Assert.IsFalse( _vm.RefreshCommand.CanExecute( null ) );
		Assert.IsFalse( _vm.ConfirmLeave( () => Assert.Fail( "A second leave waits for the save." ) ) );

		insert.SetResult( 1 );
		Assert.AreSame( left.Task, await Task.WhenAny( left.Task, Task.Delay( 5000 ) ) );
		Assert.IsTrue( _vm.IsEditable );
		Assert.IsTrue( _vm.AddTimeEntryCommand.CanExecute( null ) );
	}

	[TestMethod]
	public async Task OtherProject_WhileSaving_IsRefusedAndTheListStaysWithThisProject()
	{
		var first = _vm.SelectedProject!;
		var reload = new TaskCompletionSource<List<TimeEntryModel>>();
		_service.Setup( s => s.GetTimeEntriesByProjectAsync( first.ProjectId, CancellationToken.None ) ).Returns( () => reload.Task );
		_vm.AddTimeEntryCommand.Execute( null );
		_vm.AskUnsaved = _ => { Assert.Fail( "No question while a save runs." ); return UnsavedChoice.Cancel; };

		var save = _vm.SaveCommand.ExecuteAsync( null );
		await WaitUntilAsync( () => !_vm.IsEditable );
		_vm.SelectedProject = _vm.Projects.Single( p => p.ProjectId != first.ProjectId );
		Assert.AreSame( first, _vm.SelectedProject, "PR #100 review: no other project while the save runs." );

		reload.SetResult( [new TimeEntryModel { ProjectId = first.ProjectId, WorkDate = DateTime.Today, StartTime = "09:00", EndTime = "10:00" }] );
		await save;

		Assert.AreEqual( 1, _vm.TimeEntries.Count );
		Assert.IsFalse( _vm.HasUnsavedChanges );
	}

	[TestMethod]
	public async Task Leave_OnlyMaterial_Asks()
	{
		_vm.MaterialAmount = 6;
		await _vm.AddMaterialUsageCommand.ExecuteAsync( null );
		var asked = false;
		_vm.AskUnsaved = _ => { asked = true; return UnsavedChoice.Cancel; };

		Assert.IsFalse( _vm.ConfirmLeave( () => { } ) );
		Assert.IsTrue( asked );
	}

	private static async Task WaitUntilAsync( Func<bool> condition )
	{
		using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( 5 ) );
		while ( !condition() )
		{
			if ( timeout.IsCancellationRequested )
				Assert.Fail( "Condition was not met before timeout." );
			await Task.Delay( 10 );
		}
	}
}
