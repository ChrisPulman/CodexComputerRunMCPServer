using System.Net;
using System.Text.Json;

namespace CodexComputerRunMCPServer;

/// <summary>Restricted, one-shot inspection of explicitly selected local test pages.</summary>
internal static class BrowserTesting
{
    public static string List(int port) => JsonSerializer.Serialize(new
    {
        Targets = BrowserService.GetTabs(port).Where(t => t.Type == "page" && IsTestUrl(t.Url))
            .Select(t => new { t.Id, t.Title, t.Url }).ToArray(),
    });

    public static string Capture(int port, string targetId, string url)
    {
        var target = Select(port, targetId, url);
        var loader = Document(target, port, url);
        var buttons = Buttons(target, port, url, loader);
        var screenshot = Send(target, port, "Page.captureScreenshot", new { format = "png", captureBeyondViewport = false });
        Select(port, targetId, url);
        if (Document(target, port, url) != loader) throw new InvalidOperationException("Page changed during capture.");
        var context = new Uri(url).GetLeftPart(UriPartial.Authority) + "\n" + string.Join("\n", buttons.Select(b => $"{b.Id}: button {b.Name}"));
        return JsonSerializer.Serialize(new { Png = screenshot.GetProperty("data").GetString(), Context = context, Buttons = buttons });
    }

    public static string Invoke(int port, string targetId, string url, string identity, string name)
    {
        var target = Select(port, targetId, url);
        var loader = Document(target, port, url);
        var button = Buttons(target, port, url, loader).SingleOrDefault(b => b.Identity == identity && b.Name == name)
            ?? throw new InvalidOperationException("Button is stale or belongs to another page.");
        Select(port, targetId, url);
        if (Document(target, port, url) != loader) throw new InvalidOperationException("Page changed before action.");
        // Fixed code only. No expressions or function bodies are accepted from callers.
        var action = CdpClient.Send(target.WebSocketDebuggerUrl!, "DOM.resolveNode", new { backendNodeId = button.Id }, 10_000, port,
            resolved => ("Runtime.callFunctionOn", new
        {
            objectId = resolved.GetProperty("object").GetProperty("objectId").GetString(),
            functionDeclaration = "function(expectedUrl, expectedName) { const name = (this.getAttribute('aria-label') || this.innerText || '').trim().replace(/\\s+/g, ' '); if (location.href !== expectedUrl || name !== expectedName || !this.isConnected || this.tagName !== 'BUTTON' || this.type !== 'button' || this.disabled || this.closest('form') || document.querySelector('input,textarea,[contenteditable],iframe,frame')) throw Error('Unsafe or stale button'); this.click(); return true; }",
            arguments = new[] { new { value = url }, new { value = name } },
            returnByValue = true,
        }));
        if (action.TryGetProperty("exceptionDetails", out _)) throw new InvalidOperationException("Button action was refused.");
        return "{\"Ok\":true}";
    }

    internal static bool IsTestUrl(string url) => Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo)
        && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || IPAddress.TryParse(uri.Host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));

    private static BrowserService.BrowserTab Select(int port, string id, string url)
    {
        if (!IsTestUrl(url)) throw new ArgumentException("Only loopback HTTP(S) test pages are allowed.", nameof(url));
        var target = BrowserService.FindPage(port, id);
        if (target.Id != id || target.Url != url) throw new InvalidOperationException("Exact target and URL no longer match.");
        var ws = new Uri(target.WebSocketDebuggerUrl!);
        CdpClient.ValidateWebSocketUrl(ws.AbsoluteUri, port);
        if (ws.AbsolutePath != "/devtools/page/" + id) throw new InvalidOperationException("Debugger target does not match.");
        return target;
    }

    private static string Document(BrowserService.BrowserTab target, int port, string url)
    {
        var frame = Send(target, port, "Page.getFrameTree", null).GetProperty("frameTree");
        if (frame.TryGetProperty("childFrames", out var children) && children.GetArrayLength() != 0)
            throw new InvalidOperationException("Frames are not supported in restricted testing.");
        var root = frame.GetProperty("frame");
        if (root.GetProperty("url").GetString() != url) throw new InvalidOperationException("Page navigated.");
        var dom = Send(target, port, "DOM.getDocument", new { depth = -1, pierce = true }).GetProperty("root");
        RejectFields(dom);
        return root.GetProperty("loaderId").GetString() ?? throw new InvalidOperationException("Missing document identity.");
    }

    private static void RejectFields(JsonElement node)
    {
        var tag = node.TryGetProperty("nodeName", out var n) ? n.GetString() : null;
        if (tag is "INPUT" or "TEXTAREA" or "IFRAME" or "FRAME") throw new InvalidOperationException("Pages with input fields or frames are not supported.");
        if (node.TryGetProperty("attributes", out var attrs))
        {
            var values = attrs.EnumerateArray().ToArray();
            for (var i = 0; i + 1 < values.Length; i += 2)
                if (values[i].GetString()?.Equals("contenteditable", StringComparison.OrdinalIgnoreCase) == true)
                    throw new InvalidOperationException("Editable pages are not supported.");
        }
        foreach (var key in new[] { "children", "shadowRoots" })
            if (node.TryGetProperty(key, out var children)) foreach (var child in children.EnumerateArray()) RejectFields(child);
    }

    private static Button[] Buttons(BrowserService.BrowserTab target, int port, string url, string loader)
    {
        var nodes = Send(target, port, "Accessibility.getFullAXTree", new { depth = 100 }).GetProperty("nodes");
        var buttons = new List<Button>();
        foreach (var node in nodes.EnumerateArray())
        {
            if (node.TryGetProperty("ignored", out var ignored) && ignored.ValueKind == JsonValueKind.True) continue;
            if (!node.TryGetProperty("role", out var role) || role.GetProperty("value").GetString() != "button") continue;
            if (!node.TryGetProperty("backendDOMNodeId", out var backend) || !backend.TryGetInt32(out var id)) continue;
            var name = node.GetProperty("name").GetProperty("value").GetString();
            if (string.IsNullOrWhiteSpace(name) || name.Length > 256) continue;
            var dom = Send(target, port, "DOM.describeNode", new { backendNodeId = id }).GetProperty("node");
            if (dom.GetProperty("nodeName").GetString() != "BUTTON" || !IsPlainButton(dom)) continue;
            var identity = Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(new { Port = port, target.Id, Url = url, Loader = loader, Backend = id }));
            buttons.Add(new Button(id, name, identity));
            if (buttons.Count >= 100) break;
        }
        return buttons.ToArray();
    }

    private static bool IsPlainButton(JsonElement node)
    {
        if (!node.TryGetProperty("attributes", out var attributes)) return false;
        var values = attributes.EnumerateArray().Select(v => v.GetString()).ToArray();
        var plain = false;
        for (var i = 0; i + 1 < values.Length; i += 2)
        {
            if (values[i] is "disabled" or "form" or "formaction") return false;
            if (values[i] == "type") plain = string.Equals(values[i + 1], "button", StringComparison.OrdinalIgnoreCase);
        }
        return plain;
    }

    private static JsonElement Send(BrowserService.BrowserTab target, int port, string method, object? args)
        => CdpClient.Send(target.WebSocketDebuggerUrl!, method, args, 10_000, port);

    private sealed record Button(int Id, string Name, string Identity);
}
