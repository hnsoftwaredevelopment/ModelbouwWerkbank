using System.Windows;

using Syncfusion.UI.Xaml.Grid;
using Syncfusion.UI.Xaml.TreeGrid;
using Syncfusion.XlsIO;

namespace Modelbouwer.UnitTests.Services;

/// <summary>
/// KAN-91: what the exports take from a real SfDataGrid and SfTreeGrid (columns, hidden columns, the where-used
/// column, filtered rows, collapsed children), and the basic layout of the Excel file. A safety net for the
/// Syncfusion upgrade (KAN-87): these are the places where the exports depend on the grid.
/// </summary>
[TestClass]
public class ExportGridTests
{
	public sealed class Item
	{
		public string? Code { get; set; }
		public string? Name { get; set; }
		public double Price { get; set; }
		public int Quantity { get; set; }
		public DateTime? Date { get; set; }
		public int WhereUsedCount { get; set; }
		public List<Item> Children { get; set; } = [ ];
	}

	private static List<Item> Items() =>
	[
		new() { Code = "0012", Name = "Lindehout", Price = 2.5, Quantity = 3, WhereUsedCount = 4 },
		new() { Code = "0013", Name = "Lijm", Price = 4, Quantity = 1, WhereUsedCount = 0 }
	];

	/// <summary>
	/// One UI thread for all grid tests: Syncfusion keeps resources per thread, and grids on a second UI thread wait
	/// for the first one forever.
	/// </summary>
	private static System.Windows.Threading.Dispatcher? _ui;

	/// <summary>True when a Syncfusion license key was found and registered.</summary>
	private static bool _licensed;

	[ClassInitialize]
	public static void StartUiThread( TestContext _ )
	{
		// The license must be registered before the first Syncfusion control is made; otherwise Syncfusion shows its
		// trial pop-up on the desktop. Without a key (the release build on GitHub) the grid tests are skipped.
		var key = SyncfusionLicenseKeyResolver.ResolveFromEnvironmentAndLocalFiles();
		_licensed = !string.IsNullOrWhiteSpace( key );
		if ( _licensed )
			Syncfusion.Licensing.SyncfusionLicenseProvider.RegisterLicense( key );

		using var ready = new ManualResetEventSlim();
		var thread = new Thread( () =>
		{
			_ui = System.Windows.Threading.Dispatcher.CurrentDispatcher;
			ready.Set();
			System.Windows.Threading.Dispatcher.Run();
		} ) { IsBackground = true };
		thread.SetApartmentState( ApartmentState.STA );
		thread.Start();
		ready.Wait();
	}

	[ClassCleanup]
	public static void StopUiThread() => _ui?.InvokeShutdown();

	/// <summary>Runs the test on the UI thread and closes the windows it opened.</summary>
	private static void RunSta( Action action )
	{
		if ( !_licensed )
			Assert.Inconclusive( "No Syncfusion license on this machine: a grid would show the trial pop-up." );

		_ui!.Invoke( () =>
		{
			try
			{
				action();
			}
			finally
			{
				_windows?.ForEach( window => window.Close() );
				_windows = null;
			}
		} );
	}

	private static SfDataGrid DataGrid( IEnumerable<Item> items )
	{
		var grid = new SfDataGrid { AutoGenerateColumns = false };
		grid.Columns.Add( new GridTextColumn { MappingName = nameof( Item.Code ), HeaderText = "Code" } );
		grid.Columns.Add( new GridTextColumn { MappingName = nameof( Item.Name ), HeaderText = "Naam" } );
		grid.Columns.Add( new GridNumericColumn { MappingName = nameof( Item.Price ), HeaderText = "Prijs" } );
		grid.Columns.Add( new GridTextColumn { MappingName = nameof( Item.Quantity ), HeaderText = "Aantal", IsHidden = true } );
		grid.Columns.Add( new GridTextColumn { MappingName = ExportHeaders.WhereUsedColumn, HeaderText = "Gebruikt" } );
		grid.ItemsSource = items.ToList();
		Load( grid );
		return grid;
	}

	/// <summary>
	/// A data grid builds its view (sorting, filtering, the records the export reads) once it is loaded, so it is put
	/// in a window outside the screen for a moment, as on a real screen.
	/// </summary>
	private static void Load( FrameworkElement grid )
	{
		var window = new Window
		{
			Content = grid, Width = 600, Height = 400, Left = -10000, Top = -10000,
			WindowStyle = WindowStyle.None, ShowInTaskbar = false, ShowActivated = false
		};
		window.Show();
		window.UpdateLayout();
		( _windows ??= [ ] ).Add( window );
	}

	/// <summary>The windows opened on the test thread; <see cref="RunSta"/> closes them.</summary>
	[ThreadStatic] private static List<Window>? _windows;

	private static SfTreeGrid TreeGrid( IEnumerable<Item> roots )
	{
		var grid = new SfTreeGrid { AutoGenerateColumns = false, ChildPropertyName = nameof( Item.Children ) };
		grid.Columns.Add( new TreeGridTextColumn { MappingName = nameof( Item.Name ), HeaderText = "Naam" } );
		grid.Columns.Add( new TreeGridTextColumn { MappingName = nameof( Item.Code ), HeaderText = "Code", IsHidden = true } );
		grid.Columns.Add( new TreeGridTextColumn { MappingName = ExportHeaders.WhereUsedColumn, HeaderText = "Gebruikt" } );
		grid.ItemsSource = roots.ToList();
		return grid;
	}

	private static List<Item> Tree() =>
	[
		new() { Name = "Hout", Code = "H", Children = [ new Item { Name = "Lindehout", Code = "L" } ] },
		new() { Name = "Lijm", Code = "J" }
	];

	#region Data grid
	[TestMethod]
	public void FixedGroup_StaysHiddenWhenRestoringVisibleColumn() => RunSta( () =>
	{
		var grid = DataGrid( Items() );
		grid.AllowGrouping = false;
		grid.ShowColumnWhenGrouped = false;
		var adapter = new DataGridColumnsAdapter( grid );
		var layout = adapter.Read();
		grid.GroupColumnDescriptions.Add( new GroupColumnDescription { ColumnName = nameof( Item.Code ) } );
		grid.UpdateLayout();
		adapter.Apply( layout );
		grid.UpdateLayout();
		Assert.IsTrue( grid.Columns [ 0 ].IsHidden );
		Assert.IsFalse( adapter.Read().Columns.First( c => c.Name == nameof( Item.Code ) ).Visible );
		Assert.AreEqual( 1, grid.GroupColumnDescriptions.Count );
	} );

	[TestMethod]
	public void GroupedColumns_HideTemporarilyAndSurviveLayoutRoundTrip() => RunSta( () =>
	{
		var grid = DataGrid( Items() );
		grid.AllowGrouping = true;
		grid.ShowColumnWhenGrouped = false;
		var adapter = new DataGridColumnsAdapter( grid );
		var original = adapter.Read();
		var grouped = adapter.Read();
		grouped.Groups.Add( nameof( Item.Code ) );
		grouped.Groups.Add( nameof( Item.Name ) );
		adapter.Apply( grouped );
		grid.UpdateLayout();
		Assert.IsTrue( grid.Columns [ 0 ].IsHidden && grid.Columns [ 1 ].IsHidden );
		var saved = adapter.Read();
		Assert.IsTrue( saved.Columns.First( c => c.Name == nameof( Item.Code ) ).Visible );
		adapter.Apply( original );
		adapter.Apply( saved );
		grid.UpdateLayout();
		Assert.IsTrue( grid.Columns [ 0 ].IsHidden && grid.Columns [ 1 ].IsHidden );
		grid.GroupColumnDescriptions.Clear();
		grid.UpdateLayout();
		Assert.IsFalse( grid.Columns [ 0 ].IsHidden || grid.Columns [ 1 ].IsHidden );
		Assert.IsTrue( grid.Columns [ 3 ].IsHidden );
	} );

	[TestMethod]
	public void DataGrid_VisibleColumnsOnly_WithoutTheWhereUsedColumn()
	{
		RunSta( () =>
		{
			var grid = DataGrid( Items() );

			var csv = new CsvExportService().PrepareDataGridExportData<Item>( grid, null );
			var excel = new ExcelExportService().PrepareDataGridExportData<Item>( grid, null );

			CollectionAssert.AreEqual( new [ ] { "Code", "Naam", "Prijs" }, csv.Headers, "Hidden 'Aantal' and the where-used column stay out." );
			CollectionAssert.AreEqual( csv.Headers, excel.Headers, "CSV and Excel take the same columns." );
			Assert.AreEqual( 2, csv.Items.Count );
		} );
	}

	[TestMethod]
	public void DataGrid_HeaderOverrideReplacesTheGridHeader()
	{
		RunSta( () =>
		{
			var data = new CsvExportService().PrepareDataGridExportData<Item>( DataGrid( Items() ), new Dictionary<string, string> { [ nameof( Item.Name ) ] = "Omschrijving" } );

			CollectionAssert.AreEqual( new [ ] { "Code", "Omschrijving", "Prijs" }, data.Headers );
		} );
	}

	[TestMethod]
	public void DataGrid_FilteredRowsOnly()
	{
		RunSta( () =>
		{
			var grid = DataGrid( Items() );
			Assert.IsNotNull( grid.View, "The grid builds its view when it gets its items." );
			grid.View.Filter = record => ( ( Item ) record ).Name == "Lijm";
			grid.View.RefreshFilter();

			var data = new ExcelExportService().PrepareDataGridExportData<Item>( grid, null );

			Assert.AreEqual( "Lijm", data.Items.Single().Name, "What the user sees is what is exported." );
		} );
	}

	[TestMethod]
	public void DataGrid_EmptyGrid_GivesHeadersAndNoRows()
	{
		RunSta( () =>
		{
			var data = new CsvExportService().PrepareDataGridExportData<Item>( DataGrid( [ ] ), null );

			Assert.AreEqual( 3, data.Headers.Count );
			Assert.AreEqual( 0, data.Items.Count );
		} );
	}
	#endregion

	#region All data of an item (KAN-306)
	private static readonly ExcelColumn<Item> [ ] AllData =
	[
		new( "Naam", i => i.Name ),
		new( "Aantal", i => i.Quantity ),
		new( "Prijs", i => i.Price )
	];

	[TestMethod]
	public void DataGrid_ScreenColumns_IncludeDataNotInTheGrid_InTheOrderAndFilterOfTheGrid()
	{
		RunSta( () =>
		{
			var grid = DataGrid( Items() );
			grid.View.Filter = record => ( ( Item ) record ).Price > 1;
			grid.View.RefreshFilter();

			var data = ExcelExportService.PrepareDataGridRows( grid, AllData );

			CollectionAssert.AreEqual( new [ ] { "Naam", "Aantal", "Prijs" }, data.Headers, "Aantal is hidden in the grid but part of the data." );
			CollectionAssert.AreEqual( new [ ] { "Lindehout", "Lijm" }, data.Items.Select( i => i.Name ).ToArray() );
			Assert.AreEqual( 3, data.ColumnInfos [ 1 ].Value!( data.Items [ 0 ] ) );
		} );
	}

	[TestMethod]
	public void TreeGrid_ScreenColumns_AllNodesWithLevels_TreeInTheFirstColumn()
	{
		RunSta( () =>
		{
			var data = new ExcelExportService().PrepareTreeGridRows( TreeGrid( Tree() ), AllData );

			CollectionAssert.AreEqual( new [ ] { "Hout", "Lindehout", "Lijm" }, data.Items.Select( i => i.Name ).ToArray() );
			CollectionAssert.AreEqual( new [ ] { 0, 1, 0 }, data.Levels );
			Assert.AreEqual( "Naam", data.HierarchyColumn );
		} );
	}

	[TestMethod]
	public void TreeGrid_FollowsTheFilterAndTheSortOrderOfTheGrid()
	{
		RunSta( () =>
		{
			List<Item> roots =
			[
				new() { Name = "Hout", Children = [ new Item { Name = "Balsa" }, new Item { Name = "Lindehout" }, new Item { Name = "Grenen" } ] },
				new() { Name = "Lijm" },
				new() { Name = "Verf" }
			];
			var grid = TreeGrid( roots );
			Load( grid );
			grid.SortColumnDescriptions.Add( new SortColumnDescription { ColumnName = nameof( Item.Name ), SortDirection = System.ComponentModel.ListSortDirection.Descending } );
			grid.View.Filter = node => ( ( Item ) node ).Name != "Lijm" && ( ( Item ) node ).Name != "Grenen";
			grid.View.RefreshFilter();

			var data = new ExcelExportService().PrepareTreeGridRows( grid, AllData );

			CollectionAssert.AreEqual( new [ ] { "Verf", "Hout", "Lindehout", "Balsa" }, data.Items.Select( i => i.Name ).ToArray(),
				"Lijm and Grenen are filtered out; every level in the sort order of the grid (Z-A)." );
			CollectionAssert.AreEqual( new [ ] { 0, 0, 1, 1 }, data.Levels );
		} );
	}
	#endregion

	#region Tree grid
	[TestMethod]
	public void TreeGrid_ExportsAllNodesWithLevels_AndSkipsHiddenColumns()
	{
		RunSta( () =>
		{
			var grid = TreeGrid( Tree() );

			var excel = new ExcelExportService().PrepareTreeGridExportData<Item>( grid, null );
			var csv = new CsvExportService().PrepareTreeGridExportData<Item>( grid, null );

			CollectionAssert.AreEqual( new [ ] { "Hout", "Lindehout", "Lijm" }, excel.Items.Select( i => i.Name ).ToArray(), "Collapsed children are exported too." );
			CollectionAssert.AreEqual( new [ ] { 0, 1, 0 }, excel.Levels );
			Assert.AreEqual( nameof( Item.Name ), excel.HierarchyColumn );
			CollectionAssert.AreEqual( new [ ] { "Naam" }, excel.Headers );
			CollectionAssert.AreEqual( new [ ] { "Naam" }, csv.Headers, "The CSV export of a tree also leaves hidden columns out (was exported before KAN-91)." );
			Assert.AreEqual( 3, csv.Items.Count );
		} );
	}
	#endregion

	#region Excel basic layout
	private static ExportData<Item> Data( params Item [ ] items )
	{
		var data = new ExportData<Item>();
		foreach ( var (mapping, header) in new [ ] { ("Code", "Code"), ("Name", "Naam"), ("Price", "Prijs"), ("Quantity", "Aantal"), ("Date", "Datum") } )
		{
			data.ColumnInfos.Add( new ColumnInfo { MappingName = mapping, HeaderText = header, Column = new object() } );
			data.Headers.Add( header );
		}
		data.Items.AddRange( items );
		return data;
	}

	private static void WithWorkbook( ExportData<Item> data, Action<IWorksheet> check )
	{
		ExportServiceTests.RegisterSyncfusionLicense( null! );
		var path = Path.Combine( Path.GetTempPath(), $"kan91-{Guid.NewGuid():N}.xlsx" );
		try
		{
			new ExcelExportService().WriteExcelFile<Item, object>( data, path, null );
			using var engine = new ExcelEngine();
			check( engine.Excel.Workbooks.Open( path ).Worksheets [ 0 ] );
		}
		finally
		{
			File.Delete( path );
		}
	}

	[TestMethod]
	public void Excel_NumbersAndDatesKeepTheirType_CodesStayText()
	{
		var item = new Item { Code = "0012", Name = "Lindehout", Price = 2.5, Quantity = 3, Date = new DateTime( 2026, 12, 3 ) };

		WithWorkbook( Data( item ), sheet =>
		{
			Assert.IsTrue( sheet.Range [ 2, 1 ].HasString, "A code with leading zeros stays text." );
			Assert.AreEqual( "0012", sheet.Range [ 2, 1 ].Text );
			Assert.IsTrue( sheet.Range [ 2, 3 ].HasNumber, "A price is a number Excel can calculate with." );
			Assert.AreEqual( 2.5, sheet.Range [ 2, 3 ].Number );
			Assert.AreEqual( 3d, sheet.Range [ 2, 4 ].Number );
			Assert.IsTrue( sheet.Range [ 2, 5 ].HasDateTime );
			Assert.AreEqual( new DateTime( 2026, 12, 3 ), sheet.Range [ 2, 5 ].DateTime );
			Assert.AreEqual( ExcelExportService.DateFormat, sheet.Range [ 2, 5 ].NumberFormat );
		} );
	}

	[TestMethod]
	public void Excel_EmptyValueGivesAnEmptyCell()
	{
		WithWorkbook( Data( new Item { Name = "Lijm" } ), sheet =>
		{
			Assert.AreEqual( string.Empty, sheet.Range [ 2, 1 ].Text ?? string.Empty, "No code: empty." );
			Assert.AreEqual( string.Empty, sheet.Range [ 2, 5 ].Text ?? string.Empty, "No date: empty." );
		} );
	}

	[TestMethod]
	public void Excel_HeaderIsBoldAndFrozen_ColumnsFitTheirContent()
	{
		var item = new Item { Code = "0012", Name = "Lindehout messing verzinkt 2 mm, doos van 200 stuks", Price = 2.5 };

		WithWorkbook( Data( item ), sheet =>
		{
			Assert.IsTrue( sheet.Range [ 1, 1 ].CellStyle.Font.Bold );
			Assert.IsTrue( sheet.Range [ 1, 5 ].CellStyle.Font.Bold );
			Assert.IsFalse( sheet.Range [ 2, 2 ].CellStyle.Font.Bold, "Only the header row." );
			Assert.AreEqual( 1, sheet.HorizontalSplit, "The header row stays in view while scrolling." );
			Assert.IsTrue( sheet.GetColumnWidth( 2 ) > sheet.GetColumnWidth( 1 ), "The long name gets a wider column than the short code." );
		} );
	}

	[TestMethod]
	public void Excel_CustomFormatterStaysText()
	{
		var path = Path.Combine( Path.GetTempPath(), $"kan91-{Guid.NewGuid():N}.xlsx" );
		try
		{
			ExportServiceTests.RegisterSyncfusionLicense( null! );
			new ExcelExportService().WriteExcelFile<Item, object>( Data( new Item { Price = 2.5 } ), path, ( _, _ ) => "12" );
			using var engine = new ExcelEngine();
			var sheet = engine.Excel.Workbooks.Open( path ).Worksheets [ 0 ];

			Assert.IsTrue( sheet.Range [ 2, 3 ].HasString, "A screen that formats a value itself decides how it looks." );
		}
		finally
		{
			File.Delete( path );
		}
	}
	#endregion
}
