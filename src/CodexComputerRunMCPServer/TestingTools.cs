using System.ComponentModel;
using ModelContextProtocol.Server;

namespace CodexComputerRunMCPServer;

/// <summary>Only the signed-in Master's review workflow uses this one-shot stdio profile.</summary>
[McpServerToolType]
public static class TestingTools
{
    [McpServerTool, Description("List local application windows for the owner to choose.")]
    public static string testing_windows() => Run(nameof(testing_windows), WindowsTesting.List);

    [McpServerTool, Description("Review an exact application window, omitting sensitive controls.")]
    public static string testing_window_capture(long handle, int processId, long started, string title) =>
        Run(nameof(testing_window_capture), () => WindowsTesting.Capture(handle, processId, started, title));

    [McpServerTool, Description("Recheck and invoke one owner-approved native button.")]
    public static string testing_window_invoke(long handle, int processId, long started, string title, string identity, string name) =>
        Run(nameof(testing_window_invoke), () => WindowsTesting.Invoke(handle, processId, started, title, identity, name), true);

    [McpServerTool, Description("List loopback test pages on a local Chromium debugging port.")]
    public static string testing_tabs(int port) => Run(nameof(testing_tabs), () => BrowserTesting.List(port));

    [McpServerTool, Description("Review a specific local test page and its supported actions.")]
    public static string testing_tab_capture(int port, string targetId, string url) =>
        Run(nameof(testing_tab_capture), () => BrowserTesting.Capture(port, targetId, url));

    [McpServerTool, Description("Recheck and invoke one owner-approved button on the exact test page.")]
    public static string testing_tab_invoke(int port, string targetId, string url, string identity, string name) =>
        Run(nameof(testing_tab_invoke), () => BrowserTesting.Invoke(port, targetId, url, identity, name), true);

    private static string Run(string tool, Func<string> action, bool write = false)
    {
        using var invocation = ComputerRunToolRuntime.BeginToolInvocation();
        using var lease = write ? ComputerRunToolRuntime.BeginDesktopControlInvocation() : null;
        return ComputerRunAuditLogger.Execute(tool, null, action);
    }
}
