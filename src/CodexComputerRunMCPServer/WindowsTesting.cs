using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CodexComputerRunMCPServer;

/// <summary>Restricted window inspection and semantic button invocation in a bounded native helper.</summary>
internal static class WindowsTesting
{
    private const string SafeError = "The window could not be inspected or acted on safely.";
    private const int MaximumOutput = 72 * 1024 * 1024;

    public static string List() => Run(new { Operation = "list" });

    public static string Capture(long handle, int processId, long started, string title) =>
        Run(new { Operation = "capture", Handle = handle, ProcessId = processId, Started = started, Name = ProcessName(handle, processId, started, title), Title = title });

    public static string Invoke(long handle, int processId, long started, string title, string identity, string name)
    {
        if (string.IsNullOrWhiteSpace(identity) || identity.Length > 32768 || string.IsNullOrWhiteSpace(name) || name.Length > 8192)
            throw new InvalidOperationException(SafeError);
        return Run(new { Operation = "invoke", Handle = handle, ProcessId = processId, Started = started, Name = ProcessName(handle, processId, started, title), Title = title, Identity = identity, ButtonName = name });
    }

    private static string ProcessName(long handle, int processId, long started, string title)
    {
        if (!OperatingSystem.IsWindows() || handle == 0 || processId <= 0 || started <= 0 || string.IsNullOrWhiteSpace(title) || title.Length > 4096)
            throw new InvalidOperationException(SafeError);
        try
        {
            using var process = Process.GetProcessById(processId);
            if (process.StartTime.ToUniversalTime().Ticks != started)
                throw new InvalidOperationException(SafeError);
            return process.ProcessName;
        }
        catch { throw new InvalidOperationException(SafeError); }
    }

    private static string Run(object request)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Restricted Windows testing requires Windows.");
        try
        {
            using var resource = typeof(WindowsTesting).Assembly.GetManifestResourceStream("CodexComputerRunMCPServer.WindowsTestingHelper.ps1")
                ?? throw new InvalidOperationException(SafeError);
            using var reader = new StreamReader(resource);
            var script = reader.ReadToEnd();
            var info = new ProcessStartInfo
            {
                FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe"),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            // Only this assembly's fixed helper is executable; all caller input travels as JSON data.
            foreach (var argument in new[] { "-NoLogo", "-NoProfile", "-NonInteractive", "-Command", script })
                info.ArgumentList.Add(argument);
            info.Environment["AGENTGRID_DESKTOP_REQUEST"] = JsonSerializer.Serialize(request);
            using var process = Process.Start(info) ?? throw new InvalidOperationException(SafeError);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try
            {
                var output = ReadBounded(process.StandardOutput, MaximumOutput, timeout.Token);
                var error = ReadBounded(process.StandardError, 16384, timeout.Token);
                Task.WhenAll(output, error, process.WaitForExitAsync(timeout.Token)).GetAwaiter().GetResult();
                if (process.ExitCode != 0 || error.Result.Length != 0)
                    throw new InvalidOperationException(SafeError);
                using var document = JsonDocument.Parse(output.Result);
                if (document.RootElement.ValueKind != JsonValueKind.Object)
                    throw new InvalidOperationException(SafeError);
                return output.Result;
            }
            finally
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
        }
        catch { throw new InvalidOperationException(SafeError); }
    }

    private static async Task<string> ReadBounded(StreamReader reader, int maximum, CancellationToken cancellationToken)
    {
        var result = new StringBuilder();
        var buffer = new char[8192];
        int count;
        while ((count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken)) != 0)
        {
            if (result.Length > maximum - count)
                throw new InvalidOperationException(SafeError);
            result.Append(buffer, 0, count);
        }
        return result.ToString();
    }
}
