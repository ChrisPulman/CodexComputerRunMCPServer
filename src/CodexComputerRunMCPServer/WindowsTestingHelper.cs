#:property TargetFramework=net10.0-windows
#:property EnableWindowsTargeting=true
#:property UseWPF=true
#:property UseWindowsForms=true
#:property ImplicitUsings=disable
#:property PublishAot=false
#:property PublishTrimmed=false
#:property PublishReadyToRun=false
#:property OutputType=Exe
#:property DisableWinExeOutputInference=true
// Adapted from AgentGridComputer WindowsDesktopHelper.ps1.
// MIT License
//
// Copyright (c) 2019-2026 Chris Pulman and contributors
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using System.Text.Json;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;


// One request on stdin, one reply on stdout. Never echo untrusted window content on failure.
internal static class WindowsTestingHelper
{
    private const int RequestLimit = 320 * 1024;

    [MTAThread]
    public static int Main()
    {
        try
        {
            var input = new char[RequestLimit + 1];
            int count = Console.In.ReadBlock(input, 0, input.Length);
            if (count > RequestLimit)
                throw new InvalidDataException();
            using var data = JsonDocument.Parse(input.AsMemory(0, count), new() { MaxDepth = 2 });
            object result = Dispatch(data.RootElement);
            JsonSerializer.Serialize(Console.OpenStandardOutput(), result, new JsonSerializerOptions { IncludeFields = true });
            return 0;
        }
        catch
        {
            Console.Error.Write("The window could not be inspected or acted on safely.");
            return 1;
        }
    }

    private static object Dispatch(JsonElement request)
    {
        string Required(string key) => request.GetProperty(key).GetString() ?? throw new InvalidDataException();
        var operation = Required("Operation");
        if (operation == "list")
            return new { Targets = AgentGridDesktop.List() };
        var handle = request.GetProperty("Handle").GetInt64();
        var pid = request.GetProperty("ProcessId").GetInt32();
        var started = request.GetProperty("Started").GetInt64();
        var name = Required("Name");
        var title = Required("Title");
        if (operation == "capture")
            return AgentGridDesktop.Capture(handle, pid, started, name, title);
        if (operation != "invoke")
            throw new InvalidDataException();
        AgentGridDesktop.Invoke(handle, pid, started, name, title, Required("Identity"), Required("ButtonName"));
        return new { Ok = true };
    }
}

public sealed class DesktopWindow
{
    public long Handle; public int ProcessId; public long Started; public required string Name; public required string Title;
}
public sealed class DesktopSemanticButton
{
    public int Id; public required string Name; public required string Identity;
}
public static class AgentGridDesktop
{
    private delegate bool EnumCallback(IntPtr hwnd, IntPtr state);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumCallback callback, IntPtr state);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int count);
    [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool PrintWindow(IntPtr hwnd, IntPtr dc, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern bool SetProcessDPIAware();
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
    private struct Rect { public int Left, Top, Right, Bottom; }
    private static readonly Regex Sensitive = new Regex("password|passphrase|secret|token|credential|credit.?card|security.?code|one.?time|verification.?code|private.?key", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string Title(IntPtr hwnd)
    {
        int length = GetWindowTextLength(hwnd);
        if (length < 1 || length > 4096) throw new InvalidOperationException();
        StringBuilder text = new StringBuilder(length + 1);
        if (GetWindowText(hwnd, text, text.Capacity) != length) throw new InvalidOperationException();
        return text.ToString();
    }
    private static DesktopWindow Read(IntPtr hwnd)
    {
        int cloaked;
        if (!IsWindow(hwnd) || !IsWindowVisible(hwnd) || IsIconic(hwnd) || GetAncestor(hwnd, 2) != hwnd || DwmGetWindowAttribute(hwnd, 14, out cloaked, 4) != 0 || cloaked != 0) throw new InvalidOperationException();
        uint pid;
        if (GetWindowThreadProcessId(hwnd, out pid) == 0) throw new InvalidOperationException();
        using (Process process = Process.GetProcessById((int)pid))
        {
            return new DesktopWindow { Handle = hwnd.ToInt64(), ProcessId = (int)pid, Started = process.StartTime.ToUniversalTime().Ticks, Name = process.ProcessName, Title = Title(hwnd) };
        }
    }
    public static DesktopWindow[] List()
    {
        List<DesktopWindow> windows = new List<DesktopWindow>();
        bool success = EnumWindows(delegate (IntPtr hwnd, IntPtr ignored)
        {
            try { windows.Add(Read(hwnd)); } catch { /* An inaccessible window is never offered. */ }
            return true;
        }, IntPtr.Zero);
        if (!success) throw new InvalidOperationException();
        return windows.ToArray();
    }
    public static void Validate(long handle, int pid, long started, string name, string title, bool foreground)
    {
        DesktopWindow current = Read(new IntPtr(handle));
        if (current.ProcessId != pid || current.Started != started || current.Name != name || current.Title != title || (foreground && GetForegroundWindow().ToInt64() != handle)) throw new InvalidOperationException();
    }
    private static string Identity(AutomationElement element)
    {
        AutomationElement.AutomationElementInformation current = element.Current;
        int[] runtime = element.GetRuntimeId();
        if (runtime == null || runtime.Length == 0) throw new InvalidOperationException();
        return String.Join(".", runtime) + "|" + current.ProcessId + "|" + current.NativeWindowHandle + "|" + current.AutomationId + "|" + current.ClassName + "|" + current.ControlType.Id;
    }
    private static List<AutomationElement> Inspect(long handle, int pid)
    {
        AutomationElement root = AutomationElement.FromHandle(new IntPtr(handle));
        if (root == null || root.Current.ProcessId != pid) throw new InvalidOperationException();
        List<AutomationElement> elements = new List<AutomationElement>();
        Stack<AutomationElement> pending = new Stack<AutomationElement>();
        pending.Push(root);
        while (pending.Count != 0)
        {
            AutomationElement item = pending.Pop();
            if (elements.Count >= 4096) throw new InvalidOperationException();
            AutomationElement.AutomationElementInformation current = item.Current;
            // Never read ValuePattern or TextPattern. Even an ordinary edit could contain a secret.
            if (current.ProcessId != pid || current.IsPassword || current.ControlType == ControlType.Edit || (current.Name ?? "").Length > 8192 || (current.AutomationId ?? "").Length > 8192 || Sensitive.IsMatch(current.Name ?? "") || Sensitive.IsMatch(current.AutomationId ?? "")) throw new InvalidOperationException();
            elements.Add(item);
            AutomationElement child = TreeWalker.RawViewWalker.GetFirstChild(item);
            while (child != null)
            {
                if (pending.Count + elements.Count >= 4096) throw new InvalidOperationException();
                pending.Push(child);
                child = TreeWalker.RawViewWalker.GetNextSibling(child);
            }
        }
        // An empty custom surface does not establish that its pixels are safe.
        if (elements.Count < 2) throw new InvalidOperationException();
        return elements;
    }
    private static bool IsButton(AutomationElement item, int pid)
    {
        AutomationElement.AutomationElementInformation current = item.Current;
        object pattern;
        System.Windows.Rect bounds = current.BoundingRectangle;
        return current.ProcessId == pid && current.ControlType == ControlType.Button && current.IsEnabled && !current.IsOffscreen && !bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0 && !String.IsNullOrWhiteSpace(current.Name) && item.TryGetCurrentPattern(InvokePattern.Pattern, out pattern);
    }
    private static DesktopSemanticButton[] Buttons(List<AutomationElement> elements, int pid)
    {
        List<DesktopSemanticButton> buttons = new List<DesktopSemanticButton>();
        foreach (AutomationElement item in elements)
        {
            if (IsButton(item, pid)) buttons.Add(new DesktopSemanticButton { Id = buttons.Count + 1, Name = item.Current.Name, Identity = Identity(item) });
        }
        return buttons.ToArray();
    }
    private static string Signature(List<AutomationElement> elements)
    {
        StringBuilder result = new StringBuilder();
        foreach (AutomationElement item in elements)
        {
            AutomationElement.AutomationElementInformation current = item.Current;
            result.Append(Identity(item)).Append(':').Append(current.Name).Append(':').Append(current.IsEnabled).Append(':').Append(current.IsOffscreen).Append(':').Append(current.BoundingRectangle).Append('\n');
        }
        return result.ToString();
    }
    private static string Png(long handle)
    {
        SetProcessDPIAware();
        IntPtr hwnd = new IntPtr(handle);
        Rect rect;
        if (!GetWindowRect(hwnd, out rect)) throw new InvalidOperationException();
        int width = rect.Right - rect.Left, height = rect.Bottom - rect.Top;
        if (width < 1 || height < 1 || width > 4096 || height > 4096 || (long)width * height > 12000000) throw new InvalidOperationException();
        using (Bitmap bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb))
        {
            using (Graphics graphics = Graphics.FromImage(bitmap))
            {
                graphics.Clear(Color.Magenta);
                IntPtr dc = graphics.GetHdc();
                try { if (!PrintWindow(hwnd, dc, 2)) throw new InvalidOperationException(); }
                finally { graphics.ReleaseHdc(dc); }
            }
            // A provider that leaves any sentinel pixel has not rendered a complete capture.
            bool different = false;
            int first = bitmap.GetPixel(0, 0).ToArgb() & 0x00ffffff;
            BitmapData data = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            try
            {
                int[] row = new int[width];
                for (int y = 0; y < height; y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, width);
                    foreach (int pixel in row)
                    {
                        if ((pixel & 0x00ffffff) == 0x00ff00ff) throw new InvalidOperationException();
                        if ((pixel & 0x00ffffff) != first) different = true;
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
            if (!different) throw new InvalidOperationException();
            Rect after;
            if (!GetWindowRect(hwnd, out after) || after.Left != rect.Left || after.Top != rect.Top || after.Right != rect.Right || after.Bottom != rect.Bottom) throw new InvalidOperationException();
            using (MemoryStream stream = new MemoryStream())
            {
                bitmap.Save(stream, ImageFormat.Png);
                return Convert.ToBase64String(stream.ToArray());
            }
        }
    }
    public static object Capture(long handle, int pid, long started, string name, string title)
    {
        Validate(handle, pid, started, name, title, false);
        List<AutomationElement> elements = Inspect(handle, pid);
        string before = Signature(elements);
        DesktopSemanticButton[] buttons = Buttons(elements, pid);
        string png = Png(handle);
        List<AutomationElement> after = Inspect(handle, pid);
        if (before != Signature(after)) throw new InvalidOperationException();
        Validate(handle, pid, started, name, title, false);
        StringBuilder context = new StringBuilder();
        foreach (AutomationElement item in after)
        {
            if (!item.Current.IsOffscreen && !String.IsNullOrWhiteSpace(item.Current.Name))
            {
                context.Append(item.Current.ControlType.ProgrammaticName).Append(": ").Append(item.Current.Name).Append('\n');
                if (context.Length > 32768) throw new InvalidOperationException();
            }
        }
        context.Append("\nAvailable semantic buttons (IDs apply only to this capture):\n");
        foreach (DesktopSemanticButton button in buttons)
        {
            context.Append("Button ").Append(button.Id).Append(": ").Append(button.Name).Append('\n');
            if (context.Length > 32768) throw new InvalidOperationException();
        }
        return new { Png = png, Context = context.ToString(), Buttons = buttons };
    }
    public static void Invoke(long handle, int pid, long started, string name, string title, string identity, string buttonName)
    {
        Validate(handle, pid, started, name, title, true);
        List<AutomationElement> elements = Inspect(handle, pid);
        AutomationElement? selected = null;
        foreach (AutomationElement item in elements)
        {
            if (Identity(item) == identity)
            {
                if (selected != null) throw new InvalidOperationException();
                selected = item;
            }
        }
        if (selected == null || !IsButton(selected, pid) || selected.Current.Name != buttonName) throw new InvalidOperationException();
        object pattern;
        if (!selected.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) throw new InvalidOperationException();
        // Re-read exact identity, action semantics and foreground ownership at the last possible point.
        if (Identity(selected) != identity || !IsButton(selected, pid) || selected.Current.Name != buttonName) throw new InvalidOperationException();
        Validate(handle, pid, started, name, title, true);
        ((InvokePattern)pattern).Invoke();
    }
}
