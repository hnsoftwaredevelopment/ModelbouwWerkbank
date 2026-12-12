namespace Modelbouwer.UnitTests.Services;

// KAN-89 (CB-03): CategoryService — list and mapping, insert, update, delete and the name check per parent
[TestClass]
public class CategoryServiceTests
{
	private ServiceQueryProbe _probe = null!;
	private CategoryService _service = null!;

	[TestInitialize]
	public void Setup()
	{
		_probe = new ServiceQueryProbe();
		_service = new CategoryService( _probe.DataService.Object );
	}

	[TestMethod]
	public async Task GetAll_MapsEveryColumn()
	{
		_probe.SetupQuery<CategoryModel>( ServiceQueryProbe.Table(
			(DBNames.CategoryFieldNameId, 5),
			(DBNames.CategoryFieldNameParentId, 2),
			(DBNames.CategoryFieldNameName, "Lijm") ) );

		var category = ( await _service.GetAllCategorysAsync() ).Single();

		Assert.AreEqual( 5, category.CategoryId );
		Assert.AreEqual( 2, category.ParentId );
		Assert.AreEqual( "Lijm", category.CategoryName );
		Assert.AreEqual( _service.CompleteCategoryList, _probe.Single().Query );
	}

	[TestMethod]
	public async Task Insert_ReturnsTheNewId_AndATopLevelCategoryHasNoParent()
	{
		_probe.ScalarUInt = 31;

		var id = await _service.InsertNewCategoryAsync( Parameters( parentId: null, name: "Verf" ) );

		Assert.AreEqual( 31, id );
		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.AddNewCategoryQuery, query );
		Assert.AreEqual( DBNull.Value, parameters [ $"@{DBNames.CategoryFieldNameParentId}" ] );
		Assert.AreEqual( "Verf", parameters [ $"@{DBNames.CategoryFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Update_SendsIdParentAndName()
	{
		await _service.UpdateCategoryAsync( Parameters( id: 8, parentId: 3, name: "Secondelijm" ) );

		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.UpdateCategoryQuery, query );
		Assert.AreEqual( 8, parameters [ $"@{DBNames.CategoryFieldNameId}" ] );
		Assert.AreEqual( 3, parameters [ $"@{DBNames.CategoryFieldNameParentId}" ] );
		Assert.AreEqual( "Secondelijm", parameters [ $"@{DBNames.CategoryFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Delete_SendsTheId_AndInUseBecomesEntityInUse()
	{
		await _service.DeleteCategoryAsync( 6 );
		Assert.AreEqual( _service.DeleteCategoryQuery, _probe.Single().Query );
		Assert.AreEqual( 6, _probe.Single().Parameters [ $"@{DBNames.CategoryFieldNameId}" ] );

		_probe.ThrowOnScalar = new NumberedDbException( DatabaseErrors.RowIsReferenced );
		await Assert.ThrowsAsync<EntityInUseException>( () => _service.DeleteCategoryAsync( 6 ) );

		_probe.ThrowOnScalar = new NumberedDbException( 2013 );
		await Assert.ThrowsAsync<NumberedDbException>( () => _service.DeleteCategoryAsync( 6 ) );
	}

	[TestMethod]
	public async Task NameExists_PerParent_TopLevelAsNull()
	{
		Assert.IsFalse( await _service.NameExistsAsync( " ", 1 ) );
		Assert.IsEmpty( _probe.Calls, "Empty input asks nothing." );

		_probe.ScalarInt = 1;
		Assert.IsTrue( await _service.NameExistsAsync( "Lijm", 0 ) );
		Assert.IsTrue( await _service.NameExistsAsync( "Lijm", 4 ) );

		Assert.AreEqual( DBNull.Value, _probe.Calls [ 0 ].Parameters [ $"@{DBNames.CategoryFieldNameParentId}" ], "Parent 0 is the top level." );
		Assert.AreEqual( 4, _probe.Calls [ 1 ].Parameters [ $"@{DBNames.CategoryFieldNameParentId}" ] );
		_probe.AssertAllCallsWellFormed();

		_probe.ScalarInt = 0;
		Assert.IsFalse( await _service.NameExistsAsync( "Nieuw", null ) );
	}

	private static Dictionary<string, object?> Parameters( int id = 1, int? parentId = 1, string name = "Lijm" ) => new()
	{
		{ $"@{DBNames.CategoryFieldNameId}", id },
		{ $"@{DBNames.CategoryFieldNameParentId}", parentId },
		{ $"@{DBNames.CategoryFieldNameName}", name }
	};
}
