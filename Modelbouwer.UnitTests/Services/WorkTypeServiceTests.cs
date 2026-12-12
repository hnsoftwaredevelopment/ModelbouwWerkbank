namespace Modelbouwer.UnitTests.Services;

// KAN-89 (CB-05): WorkTypeService — the same tree pattern for work types
[TestClass]
public class WorkTypeServiceTests
{
	private ServiceQueryProbe _probe = null!;
	private WorkTypeService _service = null!;

	[TestInitialize]
	public void Setup()
	{
		_probe = new ServiceQueryProbe();
		_service = new WorkTypeService( _probe.DataService.Object );
	}

	[TestMethod]
	public async Task GetAll_MapsEveryColumn()
	{
		_probe.SetupQuery<WorkTypeModel>( ServiceQueryProbe.Table(
			(DBNames.WorkTypeFieldNameId, 7),
			(DBNames.WorkTypeFieldNameParentId, 2),
			(DBNames.WorkTypeFieldNameName, "Schuren") ) );

		var workType = ( await _service.GetAllWorkTypesAsync() ).Single();

		Assert.AreEqual( 7, workType.WorktypeId );
		Assert.AreEqual( 2, workType.ParentId );
		Assert.AreEqual( "Schuren", workType.WorktypeName );
		Assert.AreEqual( _service.CompleteWorkTypeList, _probe.Single().Query );
	}

	[TestMethod]
	public async Task Insert_ReturnsTheNewId_AndSendsParentAndName()
	{
		_probe.ScalarUInt = 15;

		var id = await _service.InsertNewWorkTypeAsync( Parameters( parentId: 2, name: "Lakken" ) );

		Assert.AreEqual( 15, id );
		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.AddNewWorkTypeQuery, query );
		Assert.AreEqual( 2, parameters [ $"@{DBNames.WorkTypeFieldNameParentId}" ] );
		Assert.AreEqual( "Lakken", parameters [ $"@{DBNames.WorkTypeFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Update_SendsIdParentAndName_TopLevelAsNull()
	{
		await _service.UpdateWorkTypeAsync( Parameters( id: 7, parentId: null, name: "Bouwen" ) );

		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.UpdateWorkTypeQuery, query );
		Assert.AreEqual( 7, parameters [ $"@{DBNames.WorkTypeFieldNameId}" ] );
		Assert.AreEqual( DBNull.Value, parameters [ $"@{DBNames.WorkTypeFieldNameParentId}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Delete_SendsTheId_AndInUseBecomesEntityInUse()
	{
		await _service.DeleteWorkTypeAsync( 9 );
		Assert.AreEqual( _service.DeleteWorkTypeQuery, _probe.Single().Query );
		Assert.AreEqual( 9, _probe.Single().Parameters [ $"@{DBNames.WorkTypeFieldNameId}" ] );

		_probe.ThrowOnScalar = new NumberedDbException( DatabaseErrors.RowIsReferenced );
		await Assert.ThrowsAsync<EntityInUseException>( () => _service.DeleteWorkTypeAsync( 9 ) );
	}

	[TestMethod]
	public async Task NameExists_PerParent()
	{
		Assert.IsFalse( await _service.NameExistsAsync( "", 3 ) );
		Assert.IsEmpty( _probe.Calls );

		_probe.ScalarInt = 0;
		Assert.IsFalse( await _service.NameExistsAsync( "Schuren", 3 ) );
		Assert.AreEqual( 3, _probe.Single().Parameters [ $"@{DBNames.WorkTypeFieldNameParentId}" ] );
		Assert.AreEqual( "Schuren", _probe.Single().Parameters [ $"@{DBNames.WorkTypeFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	private static Dictionary<string, object?> Parameters( int id = 1, int? parentId = 1, string name = "Schuren" ) => new()
	{
		{ $"@{DBNames.WorkTypeFieldNameId}", id },
		{ $"@{DBNames.WorkTypeFieldNameParentId}", parentId },
		{ $"@{DBNames.WorkTypeFieldNameName}", name }
	};
}
