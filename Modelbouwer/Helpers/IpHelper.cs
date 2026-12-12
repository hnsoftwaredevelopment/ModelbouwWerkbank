namespace Modelbouwer.Helpers;

public class IpHelper
{
	private static readonly string filePath = @".\Resources\Config\modelbouwer.config";
	private static readonly string externalFilePath = @".\Resources\Config\modelbouwer.config.external";
	private static readonly string defaultContent = "3924, 2400, 2400, 2412";

	public static string GetIP( string _forcelocal = "" )
	{
		if ( _forcelocal.Equals( "local", StringComparison.OrdinalIgnoreCase ) )
		{ return "localhost"; }
		int[] ipPart = new int[4];
		if ( !File.Exists( filePath ) )
		{
			File.WriteAllText( filePath, defaultContent );
		}
		else
		{
			string[] lines = File.ReadAllLines(filePath);

			foreach ( string line in lines )
			{
				string[] data = line.Split(", ");
				ipPart [ 0 ] = ( ( int.Parse( data [ 0 ] ) / 2 ) - 1200 ) / 6;
				ipPart [ 1 ] = ( ( int.Parse( data [ 1 ] ) / 2 ) - 1200 ) / 6;
				ipPart [ 2 ] = ( ( int.Parse( data [ 2 ] ) / 2 ) - 1200 ) / 6;
				ipPart [ 3 ] = ( ( int.Parse( data [ 3 ] ) / 2 ) - 1200 ) / 6;
			}
		}
		return $"{ipPart [ 0 ]}.{ipPart [ 1 ]}.{ipPart [ 2 ]}.{ipPart [ 3 ]}";
	}

	/// <summary>
	/// The address of the NAS from modelbouwer.config.external, for a development version (KAN-379); null when the
	/// file is not there or cannot be read.
	/// </summary>
	public static string? GetExternalIP()
	{
		try
		{
			return File.Exists( externalFilePath ) ? Decode( File.ReadAllText( externalFilePath ) ) : null;
		}
		catch ( Exception ex ) when ( ex is IOException or UnauthorizedAccessException )
		{
			return null;
		}
	}

	/// <summary>Decodes the four numbers of a config file into an address; null when the text is not valid.</summary>
	internal static string? Decode( string text )
	{
		var data = text.Trim().Split( ',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries );
		if ( data.Length != 4 || !data.All( d => int.TryParse( d, out _ ) ) )
			return null;

		return string.Join( ".", data.Select( d => ( ( int.Parse( d ) / 2 ) - 1200 ) / 6 ) );
	}
}
