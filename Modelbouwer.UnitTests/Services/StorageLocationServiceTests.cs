namespace Modelbouwer.UnitTests.Services;

// KAN-89 (CB-04): StorageLocationService — the same tree pattern, and a loaded location starts unchanged
[TestClass]
public class StorageLocationServiceTests
{
	private ServiceQueryProbe _probe = null!;
	private StorageLocationService _service = null!;

	[TestInitialize]
	public void Setup()
	{
		_probe = new ServiceQueryProbe();
		_service = new StorageLocationService( _probe.DataService.Object );
	}

	[TestMethod]
	public async Task GetAll_MapsEveryColumn_AndTheLocationIsUnchanged()
	{
		_probe.SetupQuery<StorageLocationModel>( ServiceQueryProbe.Table(
			(DBNames.StorageFieldNameId, 11),
			(DBNames.StorageFieldNameParentId, 1),
			(DBNames.StorageFieldNameName, "Lade 3") ) );

		var location = ( await _service.GetAllStorageLocationsAsync() ).Single();

		Assert.AreEqual( 11, location.StorageId );
		Assert.AreEqual( 1, location.ParentId );
		Assert.AreEqual( "Lade 3", location.StorageName );
		Assert.AreEqual( StorageLocationModel.RecordState.Unchanged, location.State, "A loaded location is no change." );
		Assert.AreEqual( _service.CompleteStorageLocationList, _probe.Single().Query );
	}

	[TestMethod]
	public async Task Insert_ReturnsTheNewId_AndEmptyNameGoesAsNull()
	{
		_probe.ScalarUInt = 20;
		var parameters = Parameters( parentId: 1, name: null );

		var id = await _service.InsertNewStorageLocationAsync( parameters );

		Assert.AreEqual( 20, id );
		var (query, sent) = _probe.Single();
		Assert.AreEqual( _service.AddNewStorageLocationQuery, query );
		Assert.AreEqual( DBNull.Value, sent [ $"@{DBNames.StorageFieldNameName}" ] );
		Assert.AreEqual( 1, sent [ $"@{DBNames.StorageFieldNameParentId}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Update_SendsIdParentAndName()
	{
		await _service.UpdateStorageLocationAsync( Parameters( id: 11, parentId: 2, name: "Kast" ) );

		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.UpdateStorageLocationQuery, query );
		Assert.AreEqual( 11, parameters [ $"@{DBNames.StorageFieldNameId}" ] );
		Assert.AreEqual( 2, parameters [ $"@{DBNames.StorageFieldNameParentId}" ] );
		Assert.AreEqual( "Kast", parameters [ $"@{DBNames.StorageFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Delete_SendsTheId_AndInUseBecomesEntityInUse()
	{
		await _service.DeleteStorageLocationAsync( 4 );
		Assert.AreEqual( 4, _probe.Single().Parameters [ $"@{DBNames.StorageFieldNameId}" ] );

		_probe.ThrowOnScalar = new NumberedDbException( DatabaseErrors.RowIsReferenced );
		await Assert.ThrowsAsync<EntityInUseException>( () => _service.DeleteStorageLocationAsync( 4 ) );
	}

	[TestMethod]
	public async Task NameExists_PerParent_TopLevelAsNull()
	{
		Assert.IsFalse( await _service.NameExistsAsync( null, null ) );
		Assert.IsEmpty( _probe.Calls );

		_probe.ScalarInt = 1;
		Assert.IsTrue( await _service.NameExistsAsync( "Werkbank", 0 ) );
		Assert.AreEqual( DBNull.Value, _probe.Single().Parameters [ $"@{DBNames.StorageFieldNameParentId}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	private static Dictionary<string, object?> Parameters( int id = 1, int? parentId = 1, string? name = "Lade" ) => new()
	{
		{ $"@{DBNames.StorageFieldNameId}", id },
		{ $"@{DBNames.StorageFieldNameParentId}", parentId },
		{ $"@{DBNames.StorageFieldNameName}", name }
	};
}
