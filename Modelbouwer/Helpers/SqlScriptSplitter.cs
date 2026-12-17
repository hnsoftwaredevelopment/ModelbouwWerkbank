namespace Modelbouwer.Helpers;

/// <summary>
/// Splits a SQL script into single statements, the way the mysql client does (KAN-420): a <c>DELIMITER</c> line
/// changes the statement end, and a delimiter inside a string, a quoted name or a comment does not end a statement.
/// Comments are kept inside a statement and dropped when nothing else is left. Works without MySqlScript, so the
/// database creation does not depend on one connector.
/// </summary>
public static class SqlScriptSplitter
{
	public static IReadOnlyList<string> Split( string script )
	{
		ArgumentNullException.ThrowIfNull( script );

		var statements = new List<string>();
		var current = new StringBuilder();
		var delimiter = ";";
		var position = 0;

		while ( position < script.Length )
		{
			if ( IsLineStart( script, position ) && TryReadDelimiterLine( script, position, out var newDelimiter, out var lineEnd ) )
			{
				AddStatement( statements, current );
				delimiter = newDelimiter;
				position = lineEnd;
				continue;
			}

			var c = script [ position ];

			if ( c is '\'' or '"' or '`' )
			{
				position = CopyQuoted( script, position, current );
				continue;
			}

			if ( StartsWith( script, position, "-- " ) || StartsWith( script, position, "--\t" ) || IsDashDashAtLineEnd( script, position ) || c == '#' )
			{
				position = CopyUntilLineEnd( script, position, current );
				continue;
			}

			if ( StartsWith( script, position, "/*" ) )
			{
				var end = script.IndexOf( "*/", position + 2, StringComparison.Ordinal );
				end = end < 0 ? script.Length : end + 2;
				current.Append( script, position, end - position );
				position = end;
				continue;
			}

			if ( StartsWith( script, position, delimiter ) )
			{
				AddStatement( statements, current );
				position += delimiter.Length;
				continue;
			}

			current.Append( c );
			position++;
		}

		AddStatement( statements, current );
		return statements;
	}

	private static bool IsLineStart( string script, int position )
	{
		for ( var i = position - 1; i >= 0; i-- )
		{
			if ( script [ i ] == '\n' )
				return true;
			if ( script [ i ] is not (' ' or '\t' or '\r') )
				return false;
		}

		return true;
	}

	private static bool TryReadDelimiterLine( string script, int position, out string delimiter, out int lineEnd )
	{
		delimiter = string.Empty;
		lineEnd = script.IndexOf( '\n', position );
		lineEnd = lineEnd < 0 ? script.Length : lineEnd + 1;

		var line = script [ position..lineEnd ].Trim();
		const string keyword = "DELIMITER";

		if ( line.Length <= keyword.Length
			|| !line.StartsWith( keyword, StringComparison.OrdinalIgnoreCase )
			|| !char.IsWhiteSpace( line [ keyword.Length ] ) )
			return false;

		delimiter = line [ keyword.Length.. ].Trim();
		return delimiter.Length > 0;
	}

	private static int CopyQuoted( string script, int position, StringBuilder current )
	{
		var quote = script [ position ];
		var i = position + 1;

		while ( i < script.Length )
		{
			var c = script [ i ];

			// A backslash escapes the next character in strings, not in quoted names.
			if ( c == '\\' && quote != '`' && i + 1 < script.Length )
			{
				i += 2;
				continue;
			}

			if ( c == quote )
			{
				// A doubled quote is a quote inside the text.
				if ( i + 1 < script.Length && script [ i + 1 ] == quote )
				{
					i += 2;
					continue;
				}

				i++;
				break;
			}

			i++;
		}

		current.Append( script, position, i - position );
		return i;
	}

	private static int CopyUntilLineEnd( string script, int position, StringBuilder current )
	{
		var end = script.IndexOf( '\n', position );
		end = end < 0 ? script.Length : end;
		current.Append( script, position, end - position );
		return end;
	}

	private static bool IsDashDashAtLineEnd( string script, int position ) =>
		StartsWith( script, position, "--" )
		&& ( position + 2 == script.Length || script [ position + 2 ] is '\r' or '\n' );

	private static bool StartsWith( string script, int position, string value ) =>
		string.CompareOrdinal( script, position, value, 0, value.Length ) == 0;

	private static void AddStatement( List<string> statements, StringBuilder current )
	{
		var statement = current.ToString().Trim();
		current.Clear();

		if ( statement.Length > 0 && !IsOnlyComments( statement ) )
			statements.Add( statement );
	}

	private static bool IsOnlyComments( string statement )
	{
		var withoutBlocks = System.Text.RegularExpressions.Regex.Replace( statement, @"/\*.*?\*/", string.Empty,
			System.Text.RegularExpressions.RegexOptions.Singleline );

		return withoutBlocks
			.Split( '\n' )
			.Select( line => line.Trim() )
			.All( line => line.Length == 0 || line.StartsWith( "--", StringComparison.Ordinal ) || line.StartsWith( '#' ) );
	}
}
