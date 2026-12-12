namespace Modelbouwer.UnitTests.Services;

// KAN-89 (CB-06): CurrencyService — list and mapping of the currency fields, insert, update, delete, exists checks
[TestClass]
public class CurrencyServiceTests
{
	private ServiceQueryProbe _probe = null!;
	private CurrencyService _service = null!;

	[TestInitialize]
	public void Setup()
	{
		_probe = new ServiceQueryProbe();
		_service = new CurrencyService( _probe.DataService.Object );
	}

	[TestMethod]
	public async Task GetAll_MapsEveryColumn_IncludingTheRate()
	{
		_probe.SetupQuery<CurrencyModel>( ServiceQueryProbe.Table(
			(DBNames.CurrencyFieldNameId, 2),
			(DBNames.CurrencyFieldNameCode, "USD"),
			(DBNames.CurrencyFieldNameSymbol, "$"),
			(DBNames.CurrencyFieldNameName, "Amerikaanse dollar"),
			(DBNames.CurrencyFieldNameRate, 0.92) ) );

		var currency = ( await _service.GetAllCurrenciesAsync() ).Single();

		Assert.AreEqual( 2, currency.CurrencyId );
		Assert.AreEqual( "USD", currency.CurrencyCode );
		Assert.AreEqual( "$", currency.CurrencySymbol );
		Assert.AreEqual( "Amerikaanse dollar", currency.CurrencyName );
		Assert.AreEqual( 0.92, currency.CurrencyConversionRate, 1e-9 );
		Assert.AreEqual( _service.CompleteCurrencyList, _probe.Single().Query );
	}

	[TestMethod]
	public async Task Insert_ReturnsTheNewId_AndSendsEveryField()
	{
		_probe.ScalarUInt = 9;

		var input = Parameters();
		var id = await _service.InsertNewCurrencyAsync( input );

		Assert.AreEqual( 9, id );
		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.AddNewCurrencyQuery, query );
		Assert.AreEqual( "GBP", parameters [ $"@{DBNames.CurrencyFieldNameCode}" ] );
		Assert.AreEqual( 1.17, parameters [ $"@{DBNames.CurrencyFieldNameRate}" ] );
		ServiceTestValues.AssertSent( input, parameters, $"@{DBNames.CurrencyFieldNameId}" );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Insert_EmptySymbolGoesToTheDatabaseAsNull()
	{
		var parameters = Parameters();
		parameters [ $"@{DBNames.CurrencyFieldNameSymbol}" ] = null;

		await _service.InsertNewCurrencyAsync( parameters );

		Assert.AreEqual( DBNull.Value, _probe.Single().Parameters [ $"@{DBNames.CurrencyFieldNameSymbol}" ] );
	}

	[TestMethod]
	public async Task Update_SendsTheIdAndEveryField()
	{
		var input = Parameters( id: 4 );
		await _service.UpdateCurrencyAsync( input );

		var (query, parameters) = _probe.Single();
		Assert.AreEqual( _service.UpdateCurrencyQuery, query );
		Assert.AreEqual( 4, parameters [ $"@{DBNames.CurrencyFieldNameId}" ] );
		Assert.AreEqual( "Britse pond", parameters [ $"@{DBNames.CurrencyFieldNameName}" ] );
		ServiceTestValues.AssertSent( input, parameters );
		_probe.AssertAllCallsWellFormed();
	}

	[TestMethod]
	public async Task Delete_SendsTheId_AndInUseBecomesEntityInUse()
	{
		await _service.DeleteCurrencyAsync( 5 );
		Assert.AreEqual( 5, _probe.Single().Parameters [ $"@{DBNames.CurrencyFieldNameId}" ] );
		Assert.AreEqual( _service.DeleteCurrencyQuery, _probe.Single().Query );

		_probe.ThrowOnScalar = new NumberedDbException( DatabaseErrors.RowIsReferencedLegacy );
		await Assert.ThrowsAsync<EntityInUseException>( () => _service.DeleteCurrencyAsync( 5 ) );
	}

	[TestMethod]
	public async Task CodeAndNameExists_TrimTheValue_AndSkipEmptyInput()
	{
		Assert.IsFalse( await _service.CodeExistsAsync( null ) );
		Assert.IsFalse( await _service.NameExistsAsync( "" ) );
		Assert.IsEmpty( _probe.Calls );

		_probe.ScalarInt = 2;
		Assert.IsTrue( await _service.CodeExistsAsync( " eur " ) );
		Assert.IsTrue( await _service.NameExistsAsync( " Euro " ) );

		Assert.AreEqual( "eur", _probe.Calls [ 0 ].Parameters [ $"@{DBNames.CurrencyFieldNameCode}" ] );
		Assert.AreEqual( "Euro", _probe.Calls [ 1 ].Parameters [ $"@{DBNames.CurrencyFieldNameName}" ] );
		_probe.AssertAllCallsWellFormed();
	}

	private static Dictionary<string, object?> Parameters( int id = 1 ) => new()
	{
		{ $"@{DBNames.CurrencyFieldNameId}", id },
		{ $"@{DBNames.CurrencyFieldNameCode}", "GBP" },
		{ $"@{DBNames.CurrencyFieldNameName}", "Britse pond" },
		{ $"@{DBNames.CurrencyFieldNameSymbol}", "£" },
		{ $"@{DBNames.CurrencyFieldNameRate}", 1.17 }
	};
}
