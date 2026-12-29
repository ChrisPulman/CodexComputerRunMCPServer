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
}
