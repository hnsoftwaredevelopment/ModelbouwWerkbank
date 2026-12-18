namespace Modelbouwer.UnitTests.Helpers;

[TestClass]
public class DatabaseValueConverterTests
{
	// CodeRabbit, PR #94: a project without a start date showed 01-01-0001 in the time registration
	[TestMethod]
	public void GetNullableDateOnly_DatabaseNull_StaysEmpty()
	{
		Assert.IsNull( DatabaseValueConverter.GetNullableDateOnly( DBNull.Value ) );
		Assert.IsNull( DatabaseValueConverter.GetNullableDateOnly( null! ) );
	}

	// KAN-404: an older version wrote the empty end date back as 0001-01-01
	[TestMethod]
	public void GetNullableDateOnly_TheFirstOfJanuaryOfYearOne_IsEmpty()
	{
		Assert.IsNull( DatabaseValueConverter.GetNullableDateOnly( new DateTime( 1, 1, 1 ) ) );
	}

	[TestMethod]
	public void GetNullableDateOnly_ADate_KeepsTheDay()
	{
		Assert.AreEqual( new DateOnly( 2026, 12, 16 ), DatabaseValueConverter.GetNullableDateOnly( new DateTime( 2026, 12, 16, 14, 30, 0 ) ) );
	}
}
