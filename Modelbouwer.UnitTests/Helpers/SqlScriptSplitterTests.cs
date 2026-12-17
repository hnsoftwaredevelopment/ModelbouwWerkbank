namespace Modelbouwer.UnitTests.Helpers;

[TestClass]
public class SqlScriptSplitterTests
{
	[TestMethod]
	public void Split_SemicolonsEndStatements()
	{
		var statements = SqlScriptSplitter.Split( "SELECT 1;\nSELECT 2;\n" );

		CollectionAssert.AreEqual( new [] { "SELECT 1", "SELECT 2" }, statements.ToArray() );
	}

	[TestMethod]
	public void Split_LastStatementWithoutSemicolon_IsKept()
	{
		CollectionAssert.AreEqual( new [] { "SELECT 1", "SELECT 2" }, SqlScriptSplitter.Split( "SELECT 1; SELECT 2" ).ToArray() );
	}

	[TestMethod]
	public void Split_SemicolonInsideQuotes_DoesNotEndTheStatement()
	{
		var statements = SqlScriptSplitter.Split( "INSERT INTO t VALUES ('a;b', \"c;d\", 'it''s; fine', 'back\\';slash');\nSELECT `odd;name` FROM t;" );

		Assert.AreEqual( 2, statements.Count );
		Assert.AreEqual( "INSERT INTO t VALUES ('a;b', \"c;d\", 'it''s; fine', 'back\\';slash')", statements [ 0 ] );
		Assert.AreEqual( "SELECT `odd;name` FROM t", statements [ 1 ] );
	}

	[TestMethod]
	public void Split_SemicolonInsideComments_DoesNotEndTheStatement()
	{
		var statements = SqlScriptSplitter.Split( "-- a; comment\nSELECT 1 /* x; y */ + 1; # tail; note\nSELECT 2;" );

		Assert.AreEqual( 2, statements.Count );
		StringAssert.EndsWith( statements [ 0 ], "SELECT 1 /* x; y */ + 1" );
		StringAssert.EndsWith( statements [ 1 ], "SELECT 2" );
	}

	[TestMethod]
	public void Split_OnlyComments_GivesNoStatements()
	{
		Assert.AreEqual( 0, SqlScriptSplitter.Split( "-- header\n# note\n/* block */\n;\n--\n" ).Count );
	}

	[TestMethod]
	public void Split_Delimiter_KeepsRoutineBodiesTogether()
	{
		var script = """
			CREATE TABLE a (Id int);
			DELIMITER ;;
			CREATE FUNCTION f() RETURNS int DETERMINISTIC
			BEGIN
			    DECLARE x INT;
			    SET x = 1;
			    RETURN x;
			END ;;
			DELIMITER ;
			SELECT f();
			""";

		var statements = SqlScriptSplitter.Split( script );

		Assert.AreEqual( 3, statements.Count );
		Assert.AreEqual( "CREATE TABLE a (Id int)", statements [ 0 ] );
		StringAssert.StartsWith( statements [ 1 ], "CREATE FUNCTION f()" );
		StringAssert.EndsWith( statements [ 1 ], "END" );
		StringAssert.Contains( statements [ 1 ], "SET x = 1;" );
		Assert.AreEqual( "SELECT f()", statements [ 2 ] );
	}

	[TestMethod]
	public void Split_DelimiterWordInsideAStatement_IsNotACommand()
	{
		var statements = SqlScriptSplitter.Split( "SELECT 'DELIMITER ;;' AS x;\nSELECT 2;" );

		CollectionAssert.AreEqual( new [] { "SELECT 'DELIMITER ;;' AS x", "SELECT 2" }, statements.ToArray() );
	}
}
