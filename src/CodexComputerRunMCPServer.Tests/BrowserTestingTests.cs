namespace CodexComputerRunMCPServer.Tests;

public class BrowserTestingTests
{
    [Test]
    [Arguments("http://127.0.0.1:5432/test", true)]
    [Arguments("https://localhost/test", true)]
    [Arguments("http://[::1]:8000/test", true)]
    [Arguments("https://example.com/test", false)]
    [Arguments("file:///tmp/test.html", false)]
    [Arguments("http://localhost.example.com/test", false)]
    [Arguments("http://user:password@localhost/test", false)]
    public async Task TestPagesRequireLoopbackHttpWithoutCredentials(string url, bool allowed)
        => await Assert.That(BrowserTesting.IsTestUrl(url)).IsEqualTo(allowed);

    [Test]
    [Arguments("ws://example.com:9222/devtools/page/one")]
    [Arguments("ws://127.0.0.1:9223/devtools/page/one")]
    [Arguments("ws://127.0.0.1:9222/devtools/browser/one")]
    [Arguments("ws://user:password@127.0.0.1:9222/devtools/page/one")]
    [Arguments("ws://127.0.0.1:9222/devtools/page/one?redirect=remote")]
    public async Task DebuggerRejectsUnexpectedEndpoints(string url)
        => await Assert.That(() => CdpClient.ValidateWebSocketUrl(url, 9222)).Throws<InvalidOperationException>();
}
