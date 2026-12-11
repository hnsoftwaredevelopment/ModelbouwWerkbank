using System.Windows;

using Modelbouwer.Views;

namespace Modelbouwer.UnitTests.Helpers;

/// <summary>KAN-369: messages in the chosen theme instead of the Windows message box.</summary>
[TestClass]
public class AppMessageBoxTests
{
	[TestMethod]
	public void YesNo_YesActsFirstAndEnterPressesIt_EscGivesNo()
	{
		var buttons = MessageWindow.Buttons( MessageBoxButton.YesNo );

		CollectionAssert.AreEqual( new [ ] { MessageBoxResult.Yes, MessageBoxResult.No }, buttons.Select( b => b.Result ).ToArray() );
		CollectionAssert.AreEqual( new [ ] { Lang.DialogButtonYes, Lang.DialogButtonNo }, buttons.Select( b => b.Text ).ToArray() );
		Assert.IsTrue( buttons [ 0 ].IsDefault && buttons [ 0 ].IsPrimary );
		Assert.IsTrue( buttons [ 1 ].IsCancel );
	}

	[TestMethod]
	public void OK_IsOneButtonForEnterAndEsc()
	{
		var ok = MessageWindow.Buttons( MessageBoxButton.OK ).Single();

		Assert.AreEqual( MessageBoxResult.OK, ok.Result );
		Assert.AreEqual( Lang.DialogButtonOk, ok.Text );
		Assert.IsTrue( ok.IsDefault && ok.IsCancel && ok.IsPrimary );
	}

	[TestMethod]
	public void OKCancel_AndYesNoCancel_HaveACancelButton()
	{
		Assert.AreEqual( MessageBoxResult.Cancel, MessageWindow.Buttons( MessageBoxButton.OKCancel ).Single( b => b.IsCancel ).Result );
		var yesNoCancel = MessageWindow.Buttons( MessageBoxButton.YesNoCancel );
		CollectionAssert.AreEqual( new [ ] { MessageBoxResult.Yes, MessageBoxResult.No, MessageBoxResult.Cancel }, yesNoCancel.Select( b => b.Result ).ToArray() );
		Assert.AreEqual( 1, yesNoCancel.Count( b => b.IsCancel ) );
		Assert.AreEqual( 1, yesNoCancel.Count( b => b.IsDefault ) );
	}

	[TestMethod]
	public void ClosingTheWindow_NeverConfirms()
	{
		// Every Yes/No question is a delete confirmation: closing must not delete
		Assert.AreEqual( MessageBoxResult.No, MessageWindow.CloseResult( MessageBoxButton.YesNo ) );
		Assert.AreEqual( MessageBoxResult.Cancel, MessageWindow.CloseResult( MessageBoxButton.OKCancel ) );
		Assert.AreEqual( MessageBoxResult.Cancel, MessageWindow.CloseResult( MessageBoxButton.YesNoCancel ) );
		Assert.AreEqual( MessageBoxResult.OK, MessageWindow.CloseResult( MessageBoxButton.OK ) );
	}

	[TestMethod]
	public void EveryKindOfMessage_HasASignInThemeColours()
	{
		foreach ( var icon in new [ ] { MessageBoxImage.Error, MessageBoxImage.Warning, MessageBoxImage.Question, MessageBoxImage.Information } )
		{
			var style = MessageWindow.IconStyle( icon );
			Assert.IsNotNull( style, icon.ToString() );
			StringAssert.StartsWith( style.Value.Background, "App.", icon.ToString() );
			StringAssert.StartsWith( style.Value.Foreground, "App.", icon.ToString() );
		}
		Assert.AreEqual( "App.Danger", MessageWindow.IconStyle( MessageBoxImage.Error )!.Value.Foreground );
		Assert.AreEqual( "App.Warning.Text", MessageWindow.IconStyle( MessageBoxImage.Warning )!.Value.Foreground );
		Assert.IsNull( MessageWindow.IconStyle( MessageBoxImage.None ) );
	}

	[TestMethod]
	public void NoWindowsMessageBoxIsLeft_OutsideTheFallback()
	{
		var root = Path.Combine( RepoRoot(), "Modelbouwer" );
		var offenders = Directory.GetFiles( root, "*.cs", SearchOption.AllDirectories )
			.Where( f => !f.Contains( $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}" ) && Path.GetFileName( f ) != "AppMessageBox.cs" )
			.Where( f => System.Text.RegularExpressions.Regex.IsMatch( File.ReadAllText( f ), @"(?<![\w.])MessageBox\.Show\(" ) )
			.Select( Path.GetFileName )
			.ToList();

		Assert.AreEqual( 0, offenders.Count, "Use AppMessageBox.Show in: " + string.Join( ", ", offenders ) );
	}

	[TestMethod]
	public void ThemeResourcesUsedByTheMessage_ExistInEveryTheme()
	{
		var keys = new [ ] { "App.Danger", "App.Warning.Background", "App.Warning.Text", "App.AccentSoft", "App.Accent" };
		foreach ( var theme in Directory.GetFiles( Path.Combine( RepoRoot(), "Modelbouwer", "Resources", "Theme", "Themes" ), "*.xaml" ) )
		{
			var source = File.ReadAllText( theme );
			foreach ( var key in keys )
				StringAssert.Contains( source, $"x:Key=\"{key}\"", $"{Path.GetFileName( theme )} misses {key}." );
		}
	}

	private static string RepoRoot()
	{
		var directory = AppContext.BaseDirectory;
		while ( directory != null && !File.Exists( Path.Combine( directory, "ModelbouwWerkbank.slnx" ) ) )
			directory = Directory.GetParent( directory )?.FullName;
		return directory ?? throw new DirectoryNotFoundException();
	}
}
