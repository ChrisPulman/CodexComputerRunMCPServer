using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;

namespace CodexComputerRunMCPServer.Tests;

public class TestingProfileTests
{
    [Test]
    public async Task TestingProfileRegistersOnlyReviewTools()
    {
        using var runtimeLock = await RuntimeMutationLock.AcquireAsync();
        using var host = Program.CreateHost(["--agentgrid-testing"]);
        var names = host.Services.GetServices<McpServerTool>().Select(tool => tool.ProtocolTool.Name).Order(StringComparer.Ordinal);
        await Assert.That(string.Join("|", names)).IsEqualTo(
            "testing_tab_capture|testing_tab_invoke|testing_tabs|testing_window_capture|testing_window_invoke|testing_windows");
        var options = host.Services.GetRequiredService<ComputerRunLifecycleOptions>();
        await Assert.That(options.ControlLockEnabled).IsTrue();
        await Assert.That(options.IdleShutdownEnabled).IsTrue();
    }

    [Test]
    public async Task RejectsConflictingProfileFlags()
    {
        await Assert.That(await Program.Main(["--agentgrid-testing", "--install-skill"])).IsEqualTo(2);
    }
}
