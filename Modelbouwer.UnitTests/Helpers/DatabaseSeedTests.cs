namespace Modelbouwer.UnitTests.Helpers;

[TestClass]
public class DatabaseSeedTests
{
	public static IEnumerable<object []> Languages => DatabaseSeed.Languages.Select( l => new object [] { l } );

	[TestMethod]
	[DynamicData( nameof( Languages ) )]
	public void Seed_HasTheRowsTheColumnDefaultsNeed( string language )
	{
		var seed = DatabaseSeed.For( language );

		Assert.AreEqual( language, seed.Language );
		Assert.IsFalse( string.IsNullOrWhiteSpace( seed.StorageRoot ) );
		Assert.IsTrue( seed.Currencies.Count > 0 );
		Assert.IsTrue( seed.Countries.Count > 0 );
		Assert.IsTrue( seed.ContactTypes.Count > 0 );
		Assert.AreEqual( "EUR", seed.Currencies [ 0 ].Code, "Rates are in euro, so euro is currency 1." );
	}

	[TestMethod]
	[DynamicData( nameof( Languages ) )]
	public void Seed_EveryCountryHasAKnownCurrency( string language )
	{
		var seed = DatabaseSeed.For( language );

		foreach ( var country in seed.Countries )
			Assert.IsTrue( seed.Currencies.Any( c => c.Code == country.CurrencyCode ), country.Code );
	}

	[TestMethod]
	[DynamicData( nameof( Languages ) )]
	public void Seed_HasNoDuplicatesInUniqueColumns( string language )
	{
		var seed = DatabaseSeed.For( language );

		Assert.AreEqual( seed.Currencies.Count, seed.Currencies.Select( c => c.Code ).Distinct().Count() );
		Assert.AreEqual( seed.Countries.Count, seed.Countries.Select( c => c.Code ).Distinct().Count() );
		Assert.AreEqual( seed.Units.Count, seed.Units.Distinct( StringComparer.OrdinalIgnoreCase ).Count() );
	}

	[TestMethod]
	[DynamicData( nameof( Languages ) )]
	public void Seed_TextFitsTheColumns( string language )
	{
		var seed = DatabaseSeed.For( language );

		Assert.IsTrue( seed.Currencies.All( c => c.Code.Length <= 4 && c.Symbol.Length <= 2 && c.Name.Length <= 45 ) );
		Assert.IsTrue( seed.Countries.All( c => c.Code.Length <= 4 && c.Name.Length <= 45 ) );
		Assert.IsTrue( seed.ContactTypes.All( c => c.Length <= 50 ) );
		Assert.IsTrue( seed.Units.All( u => u.Length <= 25 ) );
		Assert.IsTrue( seed.StorageRoot.Length <= 150 );
	}

	[TestMethod]
	public void Seed_LanguagesHaveTheSameStructure()
	{
		var dutch = DatabaseSeed.For( "NL" );

		foreach ( var language in DatabaseSeed.Languages )
		{
			var seed = DatabaseSeed.For( language );
			Assert.AreEqual( dutch.Currencies.Count, seed.Currencies.Count, language );
			Assert.AreEqual( dutch.Countries.Count, seed.Countries.Count, language );
			Assert.AreEqual( dutch.ContactTypes.Count, seed.ContactTypes.Count, language );
			Assert.AreEqual( dutch.Units.Count, seed.Units.Count, language );
		}
	}

	[TestMethod]
	public void Seed_UnknownLanguage_IsDutch()
	{
		Assert.AreEqual( "NL", DatabaseSeed.For( null ).Language );
		Assert.AreEqual( "NL", DatabaseSeed.For( "FR" ).Language );
		Assert.AreEqual( "EN", DatabaseSeed.For( " en " ).Language );
	}

	[TestMethod]
	public void Seed_CultureIsOneTheSettingsScreenKnows()
	{
		foreach ( var language in DatabaseSeed.Languages )
			CollectionAssert.Contains( new [] { "nl-NL", "en-US", "en-GB" }, DatabaseSeed.For( language ).Culture, language );
	}
}
