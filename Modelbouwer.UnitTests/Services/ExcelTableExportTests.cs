using Syncfusion.XlsIO;

namespace Modelbouwer.UnitTests.Services;

/// <summary>KAN-306: the Excel export with all data of an item, as an Excel table.</summary>
[TestClass]
public class ExcelTableExportTests
{
	public sealed class Item
	{
		public string? Code { get; set; }
		public int BrandId { get; set; }
		public double Price { get; set; }
		public DateOnly? Since { get; set; }
		public List<Item> Children { get; set; } = [ ];
	}

	private static readonly Dictionary<int, string> Brands = new() { [ 7 ] = "Artesanía Latina", [ 36 ] = "Occre" };

	private static readonly ExcelColumn<Item> [ ] Columns =
	[
		new( "Zoeknaam", i => i.Code ),
		new( "Merk", i => Brands.GetValueOrDefault( i.BrandId ) ),
		new( "Kostprijs", i => i.Price ),
		new( "Sinds", i => i.Since )
	];

	[ClassInitialize]
	public static void License( TestContext context ) => ExportServiceTests.RegisterSyncfusionLicense( context );

	private static void WithSheet( ExportData<Item> data, string? table, Action<IWorksheet> check )
	{
		var path = Path.Combine( Path.GetTempPath(), $"kan306-{Guid.NewGuid():N}.xlsx" );
		try
		{
			new ExcelExportService().WriteExcelFile<Item, object>( data, path, null, table );
			using var engine = new ExcelEngine();
			check( engine.Excel.Workbooks.Open( path ).Worksheets [ 0 ] );
		}
		finally
		{
			File.Delete( path );
		}
	}

	private static ExportData<Item> Data( params Item [ ] items )
	{
		var data = ExcelExportService.FromColumns<Item>( Columns );
		data.Items.AddRange( items );
		return data;
	}

	[TestMethod]
	public void Columns_GiveNamesInsteadOfIdsAndKeepTypes()
	{
		var item = new Item { Code = "BOREN-10", BrandId = 7, Price = 3.49, Since = new DateOnly( 2026, 12, 4 ) };

		WithSheet( Data( item ), null, sheet =>
		{
			CollectionAssert.AreEqual( new [ ] { "Zoeknaam", "Merk", "Kostprijs", "Sinds" }, Enumerable.Range( 1, 4 ).Select( c => sheet.Range [ 1, c ].Text ).ToArray() );
			Assert.AreEqual( "BOREN-10", sheet.Range [ 2, 1 ].Text );
			Assert.AreEqual( "Artesanía Latina", sheet.Range [ 2, 2 ].Text, "The brand by name, not id 7." );
			Assert.AreEqual( 3.49, sheet.Range [ 2, 3 ].Number );
			Assert.AreEqual( new DateTime( 2026, 12, 4 ), sheet.Range [ 2, 4 ].DateTime );
		} );
	}

	[TestMethod]
	public void Export_IsAnExcelTableOverAllRows()
	{
		WithSheet( Data( new Item { Code = "A" }, new Item { Code = "B" }, new Item { Code = "C" } ), "Producten", sheet =>
		{
			var table = sheet.ListObjects.Single();
			Assert.AreEqual( "Producten", table.Name );
			Assert.AreEqual( 1, table.Location.Row );
			Assert.AreEqual( 4, table.Location.LastRow, "Header and three rows." );
			Assert.AreEqual( 4, table.Location.LastColumn );
			Assert.IsTrue( table.ShowAutoFilter, "The user can sort and filter at once." );
		} );
	}

	[TestMethod]
	public void Export_Empty_IsATableWithOneEmptyRow()
	{
		WithSheet( Data(), "Merken", sheet =>
		{
			Assert.AreEqual( 2, sheet.ListObjects.Single().Location.LastRow, "Excel needs a data row in a table." );
		} );
	}

	[TestMethod]
	public void Export_WithoutTableName_HasNoTable()
	{
		WithSheet( Data( new Item { Code = "A" } ), null, sheet => Assert.AreEqual( 0, sheet.ListObjects.Count ) );
	}

	[TestMethod]
	public void Tree_KeepsIndentAndGroupsInsideTheTable()
	{
		var data = ExcelExportService.FromColumns<Item>( Columns );
		data.HierarchyColumn = data.ColumnInfos [ 0 ].MappingName;
		new ExcelExportService().AddItemAndChildren( new Item { Code = "Hout", Children = [ new Item { Code = "Lindehout" } ] }, data, nameof( Item.Children ) );

		WithSheet( data, "Categorieen", sheet =>
		{
			Assert.AreEqual( 1, sheet.Range [ 3, 1 ].CellStyle.IndentLevel );
			Assert.AreEqual( 1, sheet.Range [ 3, 1 ].RowGroupLevel );
			Assert.AreEqual( 1, sheet.ListObjects.Count );
		} );
	}

	[TestMethod]
	public void ExtraSheets_EachAnExcelTableOnAWorksheetOfItsOwn()
	{
		var hours = ExcelSheet.Create( "Uren", new [ ] { ("BP", new DateTime( 2026, 12, 1 ), TimeSpan.FromHours( 9.5 ), 1.5) },
		[
			new( "Project", r => r.Item1 ),
			new( "Datum", r => r.Item2 ),
			new( "Begintijd", r => r.Item3 ),
			new( "Uren", r => r.Item4 )
		] );
		var usage = ExcelSheet.Create( "Verbruik", Array.Empty<string>(), [ new ExcelColumn<string>( "Product", r => r ) ] );

		var path = Path.Combine( Path.GetTempPath(), $"kan306-{Guid.NewGuid():N}.xlsx" );
		try
		{
			new ExcelExportService().WriteExcelFile<Item, object>( Data( new Item { Code = "BP" } ), path, null, "Projecten", [ hours, usage ] );
			using var engine = new ExcelEngine();
			var book = engine.Excel.Workbooks.Open( path );

			CollectionAssert.AreEqual( new [ ] { "Projecten", "Uren", "Verbruik" }, Enumerable.Range( 0, 3 ).Select( i => book.Worksheets [ i ].Name ).ToArray() );
			var sheet = book.Worksheets [ 1 ];
			Assert.AreEqual( "Uren", sheet.ListObjects.Single().Name );
			Assert.AreEqual( new DateTime( 2026, 12, 1 ), sheet.Range [ 2, 2 ].DateTime );
			Assert.AreEqual( 9.5 / 24, sheet.Range [ 2, 3 ].Number, 0.000001, "A time of day is a part of a day, so times can be subtracted." );
			Assert.AreEqual( ExcelExportService.TimeFormat, sheet.Range [ 2, 3 ].NumberFormat );
			Assert.AreEqual( 1.5, sheet.Range [ 2, 4 ].Number );
			Assert.AreEqual( 1, book.Worksheets [ 2 ].ListObjects.Count, "No usage: still a table, with one empty row." );
		}
		finally
		{
			File.Delete( path );
		}
	}

	[TestMethod]
	public async Task Projects_HoursAndUsageOfTheExportedProjects()
	{
		var time = new Mock<ITimeRegistrationService>();
		time.Setup( t => t.GetTimeEntriesByProjectAsync( 1, It.IsAny<CancellationToken>() ) ).ReturnsAsync(
		[
			new TimeEntryModel { WorkDate = new DateTime( 2026, 12, 2 ), StartTime = "13:00", EndTime = "14:30", WorktypeName = "Romp" },
			new TimeEntryModel { WorkDate = new DateTime( 2026, 12, 1 ), StartTime = "09:00", EndTime = "10:00", WorktypeName = "Kiel" }
		] );
		time.Setup( t => t.GetMaterialUsageByProjectAsync( 1, It.IsAny<CancellationToken>() ) ).ReturnsAsync(
			[ new MaterialUsageModel { ProductCode = "LIJM", ProductName = "Houtlijm", Amount = 2, Price = 3.5, Costs = 7 } ] );
		time.Setup( t => t.GetTimeEntriesByProjectAsync( It.Is<int>( id => id != 1 ), It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		time.Setup( t => t.GetMaterialUsageByProjectAsync( It.Is<int>( id => id != 1 ), It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		var projects = new Mock<IProjectService>();
		projects.Setup( p => p.GetAllProjectsAsync( It.IsAny<CancellationToken>() ) ).ReturnsAsync( [ ] );
		var vm = new ProjectPageViewModel( projects.Object, new Mock<IEntityValidator<ProjectModel>>().Object, time.Object );

		var sheets = await vm.GetExtraSheetsAsync( [ new ProjectModel { ProjectId = 1, ProjectCode = "BP", ProjectName = "Belle Poule" }, new ProjectModel { ProjectId = 2 } ], CancellationToken.None );

		CollectionAssert.AreEqual( new [ ] { Lang.ExcelSheetHours, Lang.ExcelSheetUsage }, sheets.Select( s => s.Name ).ToArray() );
		var hours = sheets [ 0 ];
		Assert.AreEqual( 2, hours.Rows.Count );
		Assert.AreEqual( "Kiel", hours.Rows [ 0 ] [ 6 ], "Oldest first." );
		Assert.AreEqual( "BP", hours.Rows [ 0 ] [ 0 ] );
		Assert.AreEqual( TimeSpan.FromHours( 13 ), hours.Rows [ 1 ] [ 3 ] );
		Assert.AreEqual( 1.5, hours.Rows [ 1 ] [ 5 ] );
		var usage = sheets [ 1 ].Rows.Single();
		Assert.AreEqual( "Belle Poule", usage [ 1 ] );
		Assert.AreEqual( 7d, usage [ 9 ] );
	}

	[TestMethod]
	public void FromColumns_MakesHeadersUnique()
	{
		var data = ExcelExportService.FromColumns<Item>( [ new( "Naam", i => i.Code ), new( "naam", i => i.Code ), new( " ", i => i.Code ) ] );

		CollectionAssert.AreEqual( new [ ] { "Naam", "naam (2)", "Kolom" }, data.Headers, "An Excel table needs unique headers." );
	}

	[TestMethod]
	[DataRow( "Producten", "Producten" )]
	[DataRow( "Categorieën", "Categorieën" )]
	[DataRow( "Opslag locaties", "Opslag_locaties" )]
	[DataRow( "2026 export", "T_2026_export" )]
	[DataRow( "!!!", "Export" )]
	public void TableName_IsValidForExcel( string name, string expected )
	{
		Assert.AreEqual( expected, ExcelExportService.TableName( name ) );
	}
}
