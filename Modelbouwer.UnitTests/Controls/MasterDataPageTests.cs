using Modelbouwer.Controls;

namespace Modelbouwer.UnitTests.Controls;

/// <summary>KAN-330: the search field moves under the buttons when the list is too narrow for both.</summary>
[TestClass]
public class MasterDataPageTests
{
	[TestMethod]
	public void SearchStaysNextToTheButtons_WhenBothFit()
	{
		Assert.IsFalse( MasterDataPage.SearchNeedsOwnRow( toolbarWidth: 600, buttonsWidth: 220 ) );
		Assert.IsFalse( MasterDataPage.SearchNeedsOwnRow( toolbarWidth: 220 + MasterDataPage.SearchMinWidth, buttonsWidth: 220 ) );
	}

	[TestMethod]
	public void SearchGetsItsOwnRow_WhenTheButtonsLeaveTooLittleRoom()
	{
		Assert.IsTrue( MasterDataPage.SearchNeedsOwnRow( toolbarWidth: 300, buttonsWidth: 220 ) );
	}

	[TestMethod]
	public void SearchStaysPut_BeforeTheFirstLayout()
	{
		// Width 0: the page is not laid out yet, so there is nothing to decide
		Assert.IsFalse( MasterDataPage.SearchNeedsOwnRow( toolbarWidth: 0, buttonsWidth: 220 ) );
	}
}
