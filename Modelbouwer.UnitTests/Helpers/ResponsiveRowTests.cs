using System.Windows;
using System.Windows.Controls;

using Modelbouwer.Helpers;

namespace Modelbouwer.UnitTests.Helpers;

/// <summary>PR #80 (CodeRabbit): the comment field moves to its own line when its column gets too narrow.</summary>
[TestClass]
public class ResponsiveRowTests
{
	[TestMethod]
	public void Wraps_OnlyBelowTheMinimum()
	{
		Assert.IsTrue( ResponsiveRow.ShouldWrap( lastColumnWidth: 14, minWidth: 200 ) );
		Assert.IsFalse( ResponsiveRow.ShouldWrap( lastColumnWidth: 200, minWidth: 200 ) );
		Assert.IsFalse( ResponsiveRow.ShouldWrap( lastColumnWidth: 14, minWidth: 0 ), "Without a minimum nothing moves." );
	}

	[TestMethod]
	public void CommentMovesBelowAndBack_WithTheWidth()
	{
		RunOnSta( () =>
		{
			var grid = new Grid();
			grid.ColumnDefinitions.Add( new ColumnDefinition { Width = new GridLength( 400 ) } );
			grid.ColumnDefinitions.Add( new ColumnDefinition { Width = new GridLength( 1, GridUnitType.Star ) } );
			var date = new Border { Height = 30 };
			var comment = new Border { Height = 30 };
			Grid.SetColumn( comment, 1 );
			grid.Children.Add( date );
			grid.Children.Add( comment );
			ResponsiveRow.SetLastChildMinWidth( grid, 200 );

			Layout( grid, 500 );
			Assert.IsTrue( ResponsiveRow.IsWrapped( grid ), "100 px left for the comment." );
			Assert.AreEqual( 1, Grid.GetRow( comment ) );
			Assert.AreEqual( 2, Grid.GetColumnSpan( comment ) );
			Assert.AreEqual( 12d, comment.Margin.Top );

			Layout( grid, 800 );
			Assert.IsFalse( ResponsiveRow.IsWrapped( grid ), "400 px left: back on the same line." );
			Assert.AreEqual( 0, Grid.GetRow( comment ) );
			Assert.AreEqual( 1, Grid.GetColumn( comment ) );
			Assert.AreEqual( 1, Grid.GetColumnSpan( comment ) );
			Assert.AreEqual( 0d, comment.Margin.Top );
			Assert.AreEqual( 0, grid.RowDefinitions.Count, "The added rows are removed again." );
		} );
	}

	private static void Layout( Grid grid, double width )
	{
		grid.Measure( new Size( width, 200 ) );
		grid.Arrange( new Rect( 0, 0, width, 200 ) );
		ResponsiveRow.Update( grid );
	}

	private static void RunOnSta( Action action )
	{
		Exception? error = null;
		var thread = new Thread( () =>
		{
			try { action(); }
			catch ( Exception ex ) { error = ex; }
		} );
		thread.SetApartmentState( ApartmentState.STA );
		thread.Start();
		thread.Join();
		if ( error != null )
			System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture( error ).Throw();
	}
}
