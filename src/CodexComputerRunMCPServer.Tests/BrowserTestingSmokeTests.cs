using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

namespace CodexComputerRunMCPServer.Tests;

public class BrowserTestingSmokeTests
{
    // Opt in with GRID_BROWSER_SMOKE=1 and GRID_CHROMIUM_PATH pointing to Chrome/Chromium/Edge.
    [Test]
    public async Task IsolatedChromiumReviewsInvokesAndRejectsUnsafeOrStalePages()
    {
        if (Environment.GetEnvironmentVariable("GRID_BROWSER_SMOKE") != "1") return;
        var executable = Environment.GetEnvironmentVariable("GRID_CHROMIUM_PATH")
            ?? throw new InvalidOperationException("GRID_CHROMIUM_PATH is required for the opted-in browser smoke test.");
        var profile = Path.Combine(Path.GetTempPath(), "grid-browser-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(profile);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        using var server = new TcpListener(IPAddress.Loopback, 0);
        server.Start();
        var serverTask = Serve(server, cancellation.Token);
        Process? browser = null;
        BrowserService.BrowserTab? target = null;
        var port = 0;
        try
        {
            var start = new ProcessStartInfo(executable) { UseShellExecute = false, CreateNoWindow = true };
            foreach (var argument in new[] { "--headless=new", "--disable-gpu", "--no-first-run", "--no-default-browser-check",
                "--remote-debugging-address=127.0.0.1", "--remote-debugging-port=0", "--user-data-dir=" + profile, "about:blank" })
                start.ArgumentList.Add(argument);
            browser = Process.Start(start) ?? throw new InvalidOperationException("Could not start isolated Chromium.");
            var activePort = Path.Combine(profile, "DevToolsActivePort");
            await Eventually(() => File.Exists(activePort) && File.ReadAllLines(activePort).Length >= 1, cancellation.Token);
            port = int.Parse(File.ReadAllLines(activePort)[0], System.Globalization.CultureInfo.InvariantCulture);
            await Eventually(() => (target = BrowserService.GetTabs(port).FirstOrDefault(t => t.Type == "page")) is not null, cancellation.Token);
            var origin = $"http://127.0.0.1:{((IPEndPoint)server.LocalEndpoint).Port}";
            var url = origin + "/test";
            Navigate(target!, port, url);
            await Eventually(() => BrowserService.GetTabs(port).Any(t => t.Id == target!.Id && t.Url == url), cancellation.Token);
            string capture = "";
            await Eventually(() => { capture = BrowserTesting.Capture(port, target!.Id, url); return FirstButton(capture).Name == "Count 0"; }, cancellation.Token);
            var first = FirstButton(capture);
            using (var png = JsonDocument.Parse(capture))
                await Assert.That(Convert.FromBase64String(png.RootElement.GetProperty("Png").GetString()!).Length > 100).IsTrue();
            await Assert.That(BrowserTesting.Invoke(port, target!.Id, url, first.Identity, first.Name)).IsEqualTo("{\"Ok\":true}");
            await Eventually(() => FirstButton(BrowserTesting.Capture(port, target.Id, url)).Name == "Count 1", cancellation.Token);
            await Assert.That(() => BrowserTesting.Invoke(port, target.Id, url, first.Identity, first.Name)).Throws<InvalidOperationException>();
            var beforeReload = FirstButton(BrowserTesting.Capture(port, target.Id, url));
            Navigate(target, port, url + "?reload=1");
            await Eventually(() => BrowserService.GetTabs(port).Any(t => t.Id == target.Id && t.Url == url + "?reload=1"), cancellation.Token);
            await Assert.That(() => BrowserTesting.Invoke(port, target.Id, url, beforeReload.Identity, beforeReload.Name)).Throws<InvalidOperationException>();
            await Assert.That(() => BrowserTesting.Invoke(port, target.Id, url + "?reload=1", beforeReload.Identity, beforeReload.Name)).Throws<InvalidOperationException>();
            Navigate(target, port, url);
            await Eventually(() => FirstButton(BrowserTesting.Capture(port, target.Id, url)).Name == "Count 0", cancellation.Token);
            await Assert.That(() => BrowserTesting.Invoke(port, target.Id, url, first.Identity, first.Name)).Throws<InvalidOperationException>();
            await Assert.That(() => BrowserTesting.Invoke(port, "different-target", url, first.Identity, first.Name)).Throws<InvalidOperationException>();
            Navigate(target, port, origin + "/redirect");
            await Eventually(() => BrowserService.GetTabs(port).Any(t => t.Id == target.Id && t.Url == origin + "/secret"), cancellation.Token);
            await Assert.That(() => BrowserTesting.Capture(port, target.Id, origin + "/redirect")).Throws<InvalidOperationException>();
            await Assert.That(() => BrowserTesting.Capture(port, target.Id, origin + "/secret")).Throws<InvalidOperationException>();
            await Assert.That(() => BrowserTesting.Capture(port, target.Id, "https://example.invalid/")).Throws<ArgumentException>();
        }
        finally
        {
            cancellation.Cancel();
            server.Stop();
            if (browser is not null)
            {
                // Let the isolated browser flush its databases before removing its profile.
                if (!browser.HasExited && target?.WebSocketDebuggerUrl is { } socket)
                {
                    try { CdpClient.Send(socket, "Browser.close", null, 3000, port); }
                    catch (Exception error) when (error is OperationCanceledException or System.Net.WebSockets.WebSocketException or IOException or InvalidOperationException)
                    {
                        // Chromium may disconnect before acknowledging Browser.close.
                    }
                    using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    try { await browser.WaitForExitAsync(deadline.Token); }
                    catch (OperationCanceledException) when (deadline.IsCancellationRequested) { }
                }
                if (!browser.HasExited) browser.Kill(entireProcessTree: true);
                await browser.WaitForExitAsync();
                browser.Dispose();
            }
            try { await serverTask; } catch (OperationCanceledException) { } catch (SocketException) { }
            // Only the GUID-named profile created by this test is removed.
            var cleanup = Stopwatch.StartNew();
            var grace = TimeSpan.FromSeconds(20);
            while (Directory.Exists(profile))
            {
                try { Directory.Delete(profile, recursive: true); break; }
                catch (IOException) when (cleanup.Elapsed < grace) { await Task.Delay(250); }
                catch (UnauthorizedAccessException) when (cleanup.Elapsed < grace) { await Task.Delay(250); }
            }
        }
    }

    private static void Navigate(BrowserService.BrowserTab target, int port, string url)
        => CdpClient.Send(target.WebSocketDebuggerUrl!, "Page.navigate", new { url }, 10_000, port);

    private static (string Name, string Identity) FirstButton(string capture)
    {
        using var json = JsonDocument.Parse(capture);
        var button = json.RootElement.GetProperty("Buttons")[0];
        return (button.GetProperty("Name").GetString()!, button.GetProperty("Identity").GetString()!);
    }

    private static async Task Eventually(Func<bool> condition, CancellationToken token)
    {
        while (true)
        {
            token.ThrowIfCancellationRequested();
            try { if (condition()) return; }
            catch (Exception exception) when (exception is InvalidOperationException or HttpRequestException or IOException or IndexOutOfRangeException) { }
            await Task.Delay(100, token);
        }
    }

    private static async Task Serve(TcpListener listener, CancellationToken token)
    {
        var clients = new List<Task>();
        try
        {
            while (!token.IsCancellationRequested)
            {
                clients.Add(Respond(await listener.AcceptTcpClientAsync(token), token));
            }
        }
        finally
        {
            await Task.WhenAll(clients);
        }
    }

    private static async Task Respond(TcpClient client, CancellationToken token)
    {
        using var connection = client;
        try
        {
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            if (await reader.ReadLineAsync(token) is not { } request) return;
            var path = request.Split(' ').ElementAtOrDefault(1) ?? "/";
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync(token))) { }
            var secret = path.StartsWith("/secret", StringComparison.Ordinal);
            var body = secret ? "<input type=password value=secret><button type=button>Unsafe</button>"
                : "<title>Grid isolated browser test</title><button type=button onclick=\"this.textContent='Count '+(++window.count)\">Count 0</button><script>window.count=0</script>";
            var redirect = path == "/redirect";
            var bytes = Encoding.UTF8.GetBytes(body);
            var headers = Encoding.ASCII.GetBytes($"HTTP/1.1 {(redirect ? "302 Found" : "200 OK")}\r\n{(redirect ? "Location: /secret\r\n" : "")}Content-Type: text/html; charset=utf-8\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(headers, token);
            await stream.WriteAsync(bytes, token);
        }
        catch (IOException error) when (error.InnerException is SocketException { SocketErrorCode: SocketError.ConnectionAborted or SocketError.ConnectionReset })
        {
            // Chromium cancels speculative connections as soon as it commits a navigation.
        }
    }
}
