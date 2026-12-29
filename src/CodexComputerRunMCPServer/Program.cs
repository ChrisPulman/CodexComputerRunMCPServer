using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Server;

namespace CodexComputerRunMCPServer;

/// <summary>
/// Provides application startup and host configuration for the MCP server process.
/// </summary>
public static class Program
{
    /// <summary>
    /// Application entry point.
    /// </summary>
    /// <param name="args">Command-line arguments passed to the process.</param>
    /// <returns>
    /// A task that resolves to an exit code:
    /// <c>0</c> when the server exits normally; <c>1</c> when skill installation fails.
    /// </returns>
    /// <remarks>
    /// The method enables per-monitor DPI awareness on Windows before creating and running the host.
    /// </remarks>
    [ExcludeFromCodeCoverage]
    public static async Task<int> Main(string[] args)
    {
        var testing = args is ["--agentgrid-testing"];
#if AGENTGRID_EMBEDDED
        if (!testing)
        {
            return 2;
        }
#endif
        if (!testing && args.Any(static option => option.StartsWith("--agentgrid", StringComparison.OrdinalIgnoreCase)))
        {
            return 2;
        }

        if (CodexSkillInstaller.IsInstallRequested(args))
        {
            var result = CodexSkillInstaller.InstallBundledSkill(
                createCodexHome: true,
                overwrite: CodexSkillInstaller.IsForceRequested(args));

            Console.Error.WriteLine(result.Message);
            return result.Success ? 0 : 1;
        }

        if (OperatingSystem.IsWindows())
        {
            NativeMethods.TryEnablePerMonitorDpiAwareness();
        }
        if (!testing)
        {
            _ = CodexSkillInstaller.TryAutoInstall(Console.Error);
        }

        using var host = CreateHost(args);
        await host.RunAsync().ConfigureAwait(false);
        return 0;
    }

    /// <summary>
    /// Creates and configures the application host used by the MCP server.
    /// </summary>
    /// <param name="args">Command-line arguments used to initialize the host builder.</param>
    /// <returns>A fully configured <see cref="IHost"/> instance.</returns>
    /// <remarks>
    /// Logging providers are reset and console logging is directed to standard error so that
    /// standard output remains reserved for MCP JSON-RPC stdio transport traffic.
    /// </remarks>
    public static IHost CreateHost(string[] args)
    {
        var testing = args is ["--agentgrid-testing"];
        var builder = testing
            ? Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { ContentRootPath = AppContext.BaseDirectory })
            : Host.CreateApplicationBuilder(args);

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options =>
        {
            // MCP stdio reserves stdout for JSON-RPC. Diagnostics must go to stderr.
            options.LogToStandardErrorThreshold = LogLevel.Trace;
        });

        var lifecycleOptions = testing
            ? ComputerRunLifecycleOptions.Default with { IdleShutdownEnabled = true, IdleTimeout = TimeSpan.FromMinutes(1) }
            : ComputerRunLifecycleOptions.FromConfiguration(builder.Configuration);
        ComputerRunToolRuntime.ConfigureControlLease(DesktopControlLease.FromOptions(lifecycleOptions));

        builder.Services.AddSingleton(_ => lifecycleOptions);
        builder.Services.AddHostedService<IdleShutdownService>();

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithTools(toolTypes: [testing ? typeof(TestingTools) : typeof(ComputerRunTools)]);

        return builder.Build();
    }
}
