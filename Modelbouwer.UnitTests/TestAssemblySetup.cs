namespace Modelbouwer.UnitTests;

[TestClass]
public static class TestAssemblySetup
{
	/// <summary>KAN-87: Syncfusion 34.2+ sends usage data while developing; test runs send nothing.</summary>
	[AssemblyInitialize]
	public static void DisableSyncfusionTelemetry( TestContext _ ) => Syncfusion.Telemetry.Telemetry.Disable();
}
