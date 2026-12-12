using System.Globalization;

namespace Modelbouwer.UnitTests.Services;

// KAN-378: export of all data as CSV, next to the export of the visible columns
[TestClass]
public class ExportChoiceTests
{
	private sealed record Item( string Name, double Price, DateOnly? Date, string? Note );

	private static readonly IReadOnlyList<ExcelColumn<Item>> Columns =
	[
		new( "Naam", i => i.Name ),
		new( "Prijs", i => i.Price ),
		new( "Datum", i => i.Date ),
		new( "Opmerking", i => i.Note )
	];

	[TestMethod]
	public void AllData_WritesEveryColumnInTheUsersNotation()
	{
		var service = new CsvExportService { IncludeBom = false };
		var items = new List<Item> { new( "Houtlijm", 4.5, new DateOnly( 2026, 12, 11 ), "met; puntkomma" ) };

		var csv = service.GenerateCsvContent( items, Columns, new CultureInfo( "nl-NL" ) );
		var lines = csv.Split( Environment.NewLine, StringSplitOptions.RemoveEmptyEntries );

		Assert.AreEqual( "Naam;Prijs;Datum;Opmerking", lines [ 0 ] );
		Assert.AreEqual( "Houtlijm;4,5;11-12-2026;\"met; puntkomma\"", lines [ 1 ] );
	}

	[TestMethod]
	public void AllData_EmptyValuesStayEmpty_AndAFailingValueDoesNotStopTheExport()
	{
		var service = new CsvExportService { IncludeBom = false };
		IReadOnlyList<ExcelColumn<Item>> columns = [ .. Columns, new( "Fout", _ => throw new InvalidOperationException() ) ];

		var csv = service.GenerateCsvContent( [ new Item( "Penseel", 0, null, null ) ], columns, CultureInfo.InvariantCulture );

		Assert.AreEqual( "Penseel;0;;;", csv.Split( Environment.NewLine ) [ 1 ] );
	}

	[TestMethod]
	public void AllData_StartsWithTheByteOrderMark_ForExcel()
	{
		var csv = new CsvExportService().GenerateCsvContent( new List<Item>(), Columns, CultureInfo.InvariantCulture );

		Assert.AreEqual( '﻿', csv [ 0 ] );
	}

	[TestMethod]
	public void EveryListExport_AsksWhichColumns()
	{
		// Each master data screen asks before both exports and passes the choice on
		foreach ( var view in new [] { "Brand", "Category", "ContactType", "Country", "Currency", "Product", "Project", "StorageLocation", "Supplier", "Unit", "WorkType" } )
		{
			var source = File.ReadAllText( Path.Combine( RepoRoot(), "Modelbouwer", "Views", $"{view}View.xaml.cs" ) );
			Assert.AreEqual( 2, CountOf( source, "ExportChoiceDialog.Ask( this )" ), view );
			Assert.AreEqual( 1, CountOf( source, "ExportAllDataToCsvAsync(" ), view );
			Assert.AreEqual( 1, CountOf( source, "DataContext, choice );" ), view );
		}
	}

	private static int CountOf( string text, string part ) =>
		( text.Length - text.Replace( part, "", StringComparison.Ordinal ).Length ) / part.Length;

	private static string RepoRoot()
	{
		var dir = new DirectoryInfo( AppContext.BaseDirectory );
		while ( dir != null && !File.Exists( Path.Combine( dir.FullName, "Modelbouwer", "Modelbouwer.csproj" ) ) )
			dir = dir.Parent;
		return dir?.FullName ?? throw new DirectoryNotFoundException( "Repository root not found." );
	}
}
