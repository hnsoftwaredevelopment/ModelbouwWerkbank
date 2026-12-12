namespace Modelbouwer.UnitTests.Services;

// KAN-89 (CB-02): CountryService — list and mapping, insert, update, delete and the exists checks
[TestClass]
public class CountryServiceTests
{
	private ServiceQueryProbe _probe = null!;
	private CountryService _service = null!;

	[TestInitialize]
	public void Setup()
	{
		_probe = new ServiceQueryProbe();
		_service = new CountryService( _probe.DataService.Object );
	}

	[TestMethod]
	public async Task GetAll_MapsEveryColumn()
	{
		_probe.SetupQuery<CountryModel>( ServiceQueryProbe.Table(
			(DBNames.CountryFieldNameId, 3),
			(DBNames.CountryFieldNameCode, "NL"),
			(DBNames.CountryFieldNameName, "Nederland"),
			(DBNames.CountryFieldNameCurrencyId, 1),
			(DBNames.CountryFieldNameCurrencySymbol, "€") ) );

		var country = ( await _service.GetAllCountriesAsync() ).Single();

		Assert.AreEqual( 3, country.CountryId );
		Assert.AreEqual( "NL", country.CountryCode );
		Assert.AreEqual( "Nederland", country.CountryName );
		Assert.AreEqual( 1, country.CountryCurrencyId );
		Assert.AreEqual( "€", country.CountryCurrencySymbol );
		Assert.AreEqual( _service.CompleteCountryList, _probe.Single().Query );
	}

	[TestMethod]
	public async Task Insert_ReturnsTheNewId_AndSendsEveryField()
	{
		_probe.ScalarUInt = 42;

		var id = await _service.InsertNewCountryAsync( Parameters( name: "België" ) );

		Assert.AreEqual( 42, id );
		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.AddNewCountryQuery, query );
		Assert.AreEqual( "België", parameters [ $"@{DBNames.CountryFieldNameName}" ] );
		Assert.AreEqual( "BE", parameters [ $"@{DBNames.CountryFieldNameCode}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Insert_EmptyValueGoesToTheDatabaseAsNull()
	{
		var parameters = Parameters();
		parameters [ $"@{DBNames.CountryFieldNameCurrencySymbol}" ] = null;

		await _service.InsertNewCountryAsync( parameters );

		Assert.AreEqual( DBNull.Value, _probe.Single().Parameters [ $"@{DBNames.CountryFieldNameCurrencySymbol}" ] );
	}

	[TestMethod]
	public async Task Update_SendsTheIdAndEveryField()
	{
		await _service.UpdateCountryAsync( Parameters( id: 7, name: "Duitsland" ) );

		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.UpdateCountryQuery, query );
		Assert.AreEqual( 7, parameters [ $"@{DBNames.CountryFieldNameId}" ] );
		Assert.AreEqual( "Duitsland", parameters [ $"@{DBNames.CountryFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Delete_SendsTheId()
	{
		await _service.DeleteCountryAsync( 12 );

		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.DeleteCountryQuery, query );
		Assert.AreEqual( 12, parameters [ $"@{DBNames.CountryFieldNameId}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Delete_StillInUse_ThrowsEntityInUse_OtherErrorsPassThrough()
	{
		_probe.ThrowOnScalar = new NumberedDbException( DatabaseErrors.RowIsReferenced );
		await Assert.ThrowsAsync<EntityInUseException>( () => _service.DeleteCountryAsync( 1 ) );

		_probe.ThrowOnScalar = new NumberedDbException( 1205 );
		await Assert.ThrowsAsync<NumberedDbException>( () => _service.DeleteCountryAsync( 1 ) );
	}

	[TestMethod]
	public async Task CodeAndNameExists_TrimTheValue_AndSkipEmptyInput()
	{
		Assert.IsFalse( await _service.CodeExistsAsync( "  " ) );
		Assert.IsFalse( await _service.NameExistsAsync( null ) );
		Assert.IsEmpty( _probe.Calls, "Empty input asks nothing." );

		_probe.ScalarInt = 1;
		Assert.IsTrue( await _service.CodeExistsAsync( " nl " ) );
		Assert.IsTrue( await _service.NameExistsAsync( " Nederland " ) );

		Assert.AreEqual( "nl", _probe.Calls [ 0 ].Parameters [ $"@{DBNames.CountryFieldNameCode}" ] );
		Assert.AreEqual( "Nederland", _probe.Calls [ 1 ].Parameters [ $"@{DBNames.CountryFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();

		_probe.ScalarInt = 0;
		Assert.IsFalse( await _service.NameExistsAsync( "Atlantis" ) );
	}

	private static Dictionary<string, object?> Parameters( int id = 1, string name = "Nederland" ) => new()
	{
		{ $"@{DBNames.CountryFieldNameId}", id },
		{ $"@{DBNames.CountryFieldNameCode}", name == "België" ? "BE" : "NL" },
		{ $"@{DBNames.CountryFieldNameName}", name },
		{ $"@{DBNames.CountryFieldNameCurrencyId}", 1 },
		{ $"@{DBNames.CountryFieldNameCurrencySymbol}", "€" }
	};
}

/// <summary>A database error with a number, like MySqlException, which tests cannot create (KAN-89).</summary>
internal sealed class NumberedDbException( int number ) : Exception( $"Database error {number}" )
{
	public int Number { get; } = number;
}
