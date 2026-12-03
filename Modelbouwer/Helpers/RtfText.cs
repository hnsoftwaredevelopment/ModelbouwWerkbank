using System.Text;

namespace Modelbouwer.Helpers;

/// <summary>Plain text as RTF, for memo fields that the RTF editor shows (KAN-303).</summary>
public static class RtfText
{
	public static string FromPlainText( string? text )
	{
		var builder = new StringBuilder( @"{\rtf1\ansi\deff0{\fonttbl{\f0 Segoe UI;}}\f0\fs18 " );
		foreach ( var c in ( text ?? string.Empty ).Replace( "\r\n", "\n", StringComparison.Ordinal ) )
		{
			switch ( c )
			{
				case '\\': builder.Append( @"\\" ); break;
				case '{': builder.Append( @"\{" ); break;
				case '}': builder.Append( @"\}" ); break;
				case '\n': builder.Append( @"\par " ); break;
				case '\r': break;
				default:
					if ( c < 128 )
						builder.Append( c );
					else
						builder.Append( @"\u" ).Append( ( int ) ( short ) c ).Append( '?' );
					break;
			}
		}

		return builder.Append( '}' ).ToString();
	}
}
