namespace CodexComputerRunMCPServer.Tests;

public class WindowsTestingTests
{
    [Test]
    public async Task Capture_RejectsInvalidWindowBeforeStartingHelper()
    {
        await Assert.That(() => WindowsTesting.Capture(0, 0, 0, "window")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Invoke_RejectsMissingSemanticIdentity()
    {
        await Assert.That(() => WindowsTesting.Invoke(1, 1, 1, "window", "", "OK")).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Invoke_RejectsOversizedButtonName()
    {
        await Assert.That(() => WindowsTesting.Invoke(1, 1, 1, "window", "identity", new string('x', 8193))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task Capture_RejectsOversizedTitle()
    {
        await Assert.That(() => WindowsTesting.Capture(1, 1, 1, new string('x', 4097))).Throws<InvalidOperationException>();
    }

    [Test]
    public async Task WindowsHelper_UsesOnlyCompiledResource()
    {
        var names = typeof(WindowsTesting).Assembly.GetManifestResourceNames();
        await Assert.That(names.Any(name => name.EndsWith(".ps1", StringComparison.OrdinalIgnoreCase))).IsFalse();
        if (OperatingSystem.IsWindows())
        {
            await Assert.That(names).Contains("CodexComputerRunMCPServer.WindowsTestingHelper.exe");
        }
    }

    [Test]
    public async Task WindowsHelper_ListsTargetsWithoutShell()
    {
        if (!OperatingSystem.IsWindows())
        {
            await Assert.That(WindowsTesting.List).Throws<PlatformNotSupportedException>();
            return;
        }

        using var result = System.Text.Json.JsonDocument.Parse(WindowsTesting.List());
        await Assert.That(result.RootElement.GetProperty("Targets").ValueKind).IsEqualTo(System.Text.Json.JsonValueKind.Array);
    }
}
