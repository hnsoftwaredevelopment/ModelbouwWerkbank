namespace Modelbouwer.UnitTests.Helpers;

/// <summary>KAN-433: an installed version does not start on an incomplete database.</summary>
[TestClass]
[DoNotParallelize]
public class DatabaseStartupCheckTests
{
	private Func<string, string, CancellationToken, Task<IReadOnlyList<string>?>> _find = null!;
	private IReadOnlyList<string>? _missing;
	private readonly List<string> _checked = [ ];

	private static readonly DatabaseConnection Nas =
		new( DatabaseTarget.Production, "nas.local", "Server=nas.local;Port=3306;Database=modelbuilder;User Id=root;Password=x" );

	[TestInitialize]
	public void UseFake()
	{
		_find = DatabaseStartupCheck.FindMissing;
		_missing = [ ];
		_checked.Clear();
		DatabaseStartupCheck.FindMissing = ( _, database, _ ) =>
		{
			_checked.Add( database );
			return Task.FromResult<IReadOnlyList<string>?>( _missing );
		};
	}

	[TestCleanup]
	public void Restore() => DatabaseStartupCheck.FindMissing = _find;

	[TestMethod]
	public async Task Complete_Starts()
	{
		var result = await DatabaseStartupCheck.CheckAsync( Nas, development: false, useVariables: false );

		Assert.AreEqual( StartupDatabaseOutcome.Start, result.Outcome );
		CollectionAssert.AreEqual( new [ ] { "modelbuilder" }, _checked );
	}

	[TestMethod]
	public async Task Incomplete_OnAnInstalledVersion_AsksForTheSetup()
	{
		_missing = [ "table stocklog", "start row currency 1" ];

		var result = await DatabaseStartupCheck.CheckAsync( Nas, development: false, useVariables: false );

		Assert.AreEqual( StartupDatabaseOutcome.AskSetup, result.Outcome );
		CollectionAssert.AreEqual( _missing.ToList(), result.Missing.ToList() );
	}

	[TestMethod]
	public async Task Incomplete_WithTheDatabaseVariables_WarnsAndStarts()
	{
		_missing = [ "FUNCTION GetCategoryPath" ];

		var result = await DatabaseStartupCheck.CheckAsync( Nas, development: false, useVariables: true );

		Assert.AreEqual( StartupDatabaseOutcome.WarnAndStart, result.Outcome );
		CollectionAssert.AreEqual( new [ ] { "FUNCTION GetCategoryPath" }, result.Missing.ToList() );
	}

	[TestMethod]
	public async Task DevelopmentVersion_DoesNotCheck()
	{
		_missing = [ "table stocklog" ];

		var result = await DatabaseStartupCheck.CheckAsync( Nas, development: true, useVariables: false );

		Assert.AreEqual( StartupDatabaseOutcome.Start, result.Outcome );
		Assert.AreEqual( 0, _checked.Count );
	}

	[TestMethod]
	public async Task NotCheckable_StartsAsBefore()
	{
		_missing = null;

		var result = await DatabaseStartupCheck.CheckAsync( Nas, development: false, useVariables: false );

		Assert.AreEqual( StartupDatabaseOutcome.Start, result.Outcome );
	}

	[TestMethod]
	public void DatabaseName_ComesFromTheConnection()
	{
		Assert.AreEqual( "modelbuilder", DatabaseStartupCheck.DatabaseName( Nas ) );
		Assert.AreEqual( "other_db", DatabaseStartupCheck.DatabaseName( Nas with { ConnectionString = "Server=x;Database=other_db" } ) );
		Assert.AreEqual( DBNames.Database, DatabaseStartupCheck.DatabaseName( Nas with { ConnectionString = "Server=x" } ) );
	}
}