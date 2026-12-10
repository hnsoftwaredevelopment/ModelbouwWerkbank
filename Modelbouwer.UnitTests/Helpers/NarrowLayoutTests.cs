namespace Modelbouwer.UnitTests.Helpers;

/// <summary>KAN-333: the image moves under the fields when the detail card is too narrow for both side by side.</summary>
[TestClass]
public class NarrowLayoutTests
{
	[TestMethod]
	public void ImageMovesBelow_WhenNarrowerThanTheThreshold()
	{
		Assert.IsTrue( Modelbouwer.Helpers.NarrowLayout.IsNarrow( width: 352, threshold: 560 ) );
	}

	[TestMethod]
	public void ImageStaysBeside_WhenWideEnough()
	{
		Assert.IsFalse( Modelbouwer.Helpers.NarrowLayout.IsNarrow( width: 560, threshold: 560 ) );
		Assert.IsFalse( Modelbouwer.Helpers.NarrowLayout.IsNarrow( width: 900, threshold: 560 ) );
	}

	[TestMethod]
	public void NothingMoves_WithoutThresholdOrBeforeTheFirstLayout()
	{
		Assert.IsFalse( Modelbouwer.Helpers.NarrowLayout.IsNarrow( width: 300, threshold: 0 ) );
		Assert.IsFalse( Modelbouwer.Helpers.NarrowLayout.IsNarrow( width: 0, threshold: 560 ) );
	}
}
