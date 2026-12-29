# Codex Computer Run MCP Server

<!-- mcp-name: io.github.chrispulman/codex-computer-run-mcp-server -->

Codex Computer Run MCP Server gives Codex and other MCP-capable agents direct control over a signed-in desktop session.
It exposes focused tools for screenshots, mouse movement, clicks, scrolling, keyboard shortcuts, Unicode text entry, metadata-based window targeting, bounded filesystem organization, and local Git workflows, plus a bundled Codex Skill for safe desktop-use workflows.

It is implemented in C# on `net10.0` using `ModelContextProtocol` `2.5.0`.
Package versions are calculated by MinVer from `v`-prefixed Git tags, with a `1.2` minimum major/minor version. Release builds stamp the MCP manifest with the package version.
The package targets plain `net10.0` so it can be distributed as a .NET tool. Windows uses native Win32 APIs; Linux and macOS use best-effort command-backed adapters.

## Restricted application testing

AgentGrid starts a private local stdio process with `--agentgrid-testing` for each review or approved action. Publishing with `-p:ComputerRunEmbedded=true` makes this the only allowed mode and omits skill installation assets. Regular standalone launches retain their usual tools.

The restricted profile registers only `testing_windows`, `testing_window_capture`, `testing_window_invoke`, `testing_tabs`, `testing_tab_capture` and `testing_tab_invoke`. It provides no shell, filesystem, Git, arbitrary script, global input or process-management tools. The client owns approval and must keep the pipe private.

Windows review requires an interactive desktop. Windows builds include a self-contained C# helper. The server sends one bounded JSON request over standard input to an isolated child process. No PowerShell or SDK is needed at runtime. To test the source with a .NET 10 SDK on Windows, pipe the JSON object `{"Operation":"list"}` to `dotnet run --file src/CodexComputerRunMCPServer/WindowsTestingHelper.cs`. The response includes local window titles, so keep it private. The selected process, window and semantic button must still match at invocation. Browser review uses a dedicated Chromium debugging port and loopback HTTP(S) test pages. It rejects editable pages and frames. Only supported named buttons are eligible. Keep debug ports private and inspect pixels and text for secrets before sharing.

To include the isolated browser test, set `GRID_BROWSER_SMOKE=1` and point `GRID_CHROMIUM_PATH` at a Chromium executable before testing. It creates a disposable profile and a local fixture.

## Quick Install

Click to install in your preferred environment:

[![VS Code - Install Codex Computer Run MCP](https://img.shields.io/badge/VS_Code-Install_Codex_Computer_Run_MCP-0098FF?style=flat-square&logo=visualstudiocode&logoColor=white)](https://vscode.dev/redirect/mcp/install?name=codex-computer-run-mcp-server&config=%7B%22type%22%3A%22stdio%22%2C%22command%22%3A%22dnx%22%2C%22args%22%3A%5B%22CP.CodexComputerRun.Mcp.Server%401.%2A%22%2C%22--yes%22%5D%7D)
[![VS Code Insiders - Install Codex Computer Run MCP](https://img.shields.io/badge/VS_Code_Insiders-Install_Codex_Computer_Run_MCP-24bfa5?style=flat-square&logo=visualstudiocode&logoColor=white)](https://insiders.vscode.dev/redirect/mcp/install?name=codex-computer-run-mcp-server&config=%7B%22type%22%3A%22stdio%22%2C%22command%22%3A%22dnx%22%2C%22args%22%3A%5B%22CP.CodexComputerRun.Mcp.Server%401.%2A%22%2C%22--yes%22%5D%7D&quality=insiders)
[![Visual Studio - Install Codex Computer Run MCP](https://img.shields.io/badge/Visual_Studio-Install_Codex_Computer_Run_MCP-5C2D91?style=flat-square&logo=visualstudio&logoColor=white)](https://vs-open.link/mcp-install?%7B%22name%22%3A%22CP.CodexComputerRun.Mcp.Server%22%2C%22type%22%3A%22stdio%22%2C%22command%22%3A%22dnx%22%2C%22args%22%3A%5B%22CP.CodexComputerRun.Mcp.Server%401.%2A%22%2C%22--yes%22%5D%7D)

Note:
- These install links are prepared for the intended NuGet package identity `CP.CodexComputerRun.Mcp.Server`.
- If the latest package has not been published yet, use the manual source-build or published-executable configuration below.
- Run the server from the signed-in desktop session you want to control. Windows desktop automation must be launched from Windows, not WSL.
- Linux X11 sessions use `xdotool` and `wmctrl` where available. Wayland sessions use [`wdotool`](https://github.com/cushycush/wdotool) for pointer, keyboard, and window actions, plus a compositor-compatible screenshot command such as `grim`, `gnome-screenshot`, or KDE's `spectacle`. Install the command-line tools in the same signed-in graphical session as the MCP server.
- macOS support uses `screencapture`, `pbcopy`, and `osascript`; pointer actions require `cliclick`. Screen Recording and Accessibility permissions may be required by macOS.

## What Codex Computer Run Helps With

Codex Computer Run gives an agent a minimal, fast desktop-control layer for:

- **Observe** the full desktop via PNG screenshots with an optional red cursor halo on Windows.
- **Point** the real cursor at absolute virtual-screen coordinates, instantly or along a visible timed path.
- **Click** left, right, or middle mouse buttons where supported, including repeated clicks. The built-in macOS adapter supports left and right clicks.
- **Scroll** the wheel at the current cursor position or supplied coordinates.
- **Press** single keys and keyboard shortcuts such as `ctrl+l` or `ctrl+shift+escape`.
- **Enter** Unicode text through the platform's preferred text-entry path.
- **Inspect** cursor position and visible top-level windows.

The server is designed for Codex computer-use workflows where the MCP client controls the active desktop.

## Platform Support

Windows remains the primary implementation. Linux and macOS support keeps the same MCP tool surface but depends on external desktop commands that must be available inside the active graphical session.

| Area | Current behavior |
|------|------------------|
| Version | MinVer from Git tags (minimum major/minor `1.2`) |
| Target framework | `net10.0` |
| Windows | Native Win32 implementation with virtual-screen capture, a red cursor halo in screenshots, direct Unicode `SendInput`, cursor position, and visible top-level window enumeration |
| Linux | Command-backed adapter using `xdotool`/`wmctrl` on X11 or `wdotool` on Wayland, with compositor-compatible screenshot commands |
| macOS | Command-backed adapter using `screencapture`, `pbcopy`, `osascript`, and `cliclick`; macOS middle-click automation is not supported by the built-in adapter |
| Unsupported OS | Deterministic unsupported-platform errors instead of silent no-ops |
| Session requirement | Signed-in interactive desktop session |
| Transport | MCP stdio |

Do not run this server from WSL to control a Windows desktop. Building from WSL through Windows `dotnet.exe` can work, but the MCP server itself must be launched by a Windows MCP client or Windows PowerShell session.

### Linux Wayland

Wayland sessions are detected from `XDG_SESSION_TYPE=wayland` or `WAYLAND_DISPLAY`. Install `wdotool` for desktop input and window actions, and install a screenshot utility supported by the compositor (for example, `grim` on wlroots compositors, `gnome-screenshot` on GNOME, or `spectacle` on KDE Plasma). The MCP server must inherit the graphical session environment.

Compositors control which desktop information they expose. `cursor_position` reports an actionable unsupported error when the compositor does not provide the global pointer position; `move_mouse` still moves to its target and falls back to a direct move when it cannot query a starting point. On GNOME, `wdotool` window discovery and other window controls require its companion Shell extension; its portal input backend may show a first-use permission prompt. Screenshot bounds are derived from the captured PNG when compositor geometry is unavailable. Exact rectangular screenshots require `grim`; GNOME Screenshot and Spectacle are used for full-desktop capture. Multi-monitor Wayland coordinate layouts have not been verified; screenshot bounds are currently reported from image size at origin `(0, 0)`.

Some Wayland backends do not expose a process ID for each window. In that case, window discovery, title matching, activation, and closing still work; process-name filters cannot match those windows.

## Codex Protocol

When this server is active, agents should follow this operating protocol:

1. Call `screenshot` first when visual context matters.
2. Use `cursor_position` before relative manual reasoning about the current pointer location.
3. Use `list_windows` to identify visible applications before focusing or interacting with them.
4. Use `move_mouse`, `click`, `scroll`, `press_key`, `hotkey`, and `type_text` only when the intended foreground application is known.
5. Prefer `type_text` for text entry because Windows uses direct Unicode input without changing the clipboard; Linux/macOS use their available native text-entry fallback.
6. Keep screenshots small in conversation by setting `include_image` to `false` when only dimensions, platform metadata, or a saved path are needed.

## Codex Skill

The repository and NuGet package include a Codex Skill at `skills/codex-computer-run`. The skill teaches Codex the observation-first workflow, safety rules, and exact MCP tool names for this server.

When the packaged server starts, it installs or refreshes the bundled skill in `CODEX_HOME/skills/codex-computer-run`, or `%USERPROFILE%\.codex\skills\codex-computer-run` when `CODEX_HOME` is unset. Automatic installation requires the Codex home directory to exist. Files supplied by the package are refreshed when their contents change, so updating the MCP server and starting it also updates the skill. Keep personal customizations in a separate skill because bundled files are managed by the server. Installation diagnostics go to standard error, and installation failures do not prevent MCP startup.

Manual install from a globally installed tool:

```powershell
dotnet tool install --global CP.CodexComputerRun.Mcp.Server --version 1.*
codex-computer-run-mcp-server --install-codex-skill
```

Manual install from source:

```powershell
dotnet run --project .\src\CodexComputerRunMCPServer\CodexComputerRunMCPServer.csproj -- --install-codex-skill
```

Set `CODEX_HOME` first if Codex uses a non-default location:

```powershell
$env:CODEX_HOME = "C:\Users\you\.codex"
codex-computer-run-mcp-server --install-codex-skill
```

The explicit installer preserves existing files unless you add `--force`. Normal MCP startup automatically refreshes the bundled files.

Use the skill in Codex by asking for it explicitly, for example:

```text
Use $codex-computer-run to list visible windows, take a screenshot, and confirm the active desktop state.
```

## Available MCP Tools

### `screenshot`

Captures the current desktop as PNG.

**Parameters:**
- `path` *(optional)* - output PNG path. If omitted, the image is returned in memory and no temporary file is created.
- `include_image` *(default: `true`)* - include PNG image data in the MCP tool result.
- `left`, `top`, `width`, `height` *(optional)* - capture only a screen-space region. Provide all four values together; `width` and `height` must be greater than zero.
- `highlight_cursor` *(default: `true`)* - draw a red halo at the live cursor position in the captured image on Windows. Set to `false` for an unmarked capture.

**Response:** The first content block is JSON metadata with `message`, `path`, `mimeType`, `platform`, `left`, `top`, `width`, and `height`. When `include_image` is `true`, a PNG image block is also returned.

When a region is supplied, the metadata bounds describe that region instead of the full virtual desktop. Region coordinates use the same virtual-desktop screen space as window bounds returned by `list_windows`.

**When to use:** Use before interacting with the desktop, after UI changes, or when the agent needs visual confirmation.

---

### `move_mouse`

Moves the cursor to absolute desktop coordinates.

**Parameters:**
- `x` - absolute X coordinate.
- `y` - absolute Y coordinate.
- `duration_ms` *(default: `350`)* - move along the path over 0–10000 milliseconds. Use `0` for an instant move.
- `delay` *(optional)* - seconds to wait after the action.

**When to use:** Use before a click or hover-sensitive action.

---

### `click`

Clicks at the current cursor position or at supplied absolute coordinates.

**Parameters:**
- `x` *(optional)* - absolute X coordinate.
- `y` *(optional)* - absolute Y coordinate.
- `button` *(default: `left`)* - `left`, `right`, or `middle`; `middle` is not supported by the built-in macOS adapter.
- `clicks` *(default: `1`)* - number of clicks.
- `interval` *(default: `0.08`)* - seconds between repeated clicks.
- `delay` *(optional)* - seconds to wait after the action.

**When to use:** Use for buttons, menus, tabs, context menus, and desktop UI selection.

---

### `scroll`

Scrolls the mouse wheel.

**Parameters:**
- `amount` *(default: `-3`)* - wheel notches. Positive scrolls up, negative scrolls down.
- `x` *(optional)* - absolute X coordinate to move to before scrolling.
- `y` *(optional)* - absolute Y coordinate to move to before scrolling.
- `delay` *(optional)* - seconds to wait after the action.

**When to use:** Use for lists, pages, combo boxes, and scrollable application panes.

---

### `press_key`

Presses one keyboard key. On Windows and Linux, named system media and volume keys can control the active media session without focusing its window.

**Parameters:**
- `key` - key name or single character, for example `enter`, `tab`, `escape`, `f5`, `a`, `A`, `?`, or `1`. Media keys: `media_play_pause`, `media_next_track`, `media_previous_track`, and `media_stop`. Volume keys: `volume_mute`, `volume_down`, and `volume_up`.
- `duration` *(default: `0.03`)* - seconds to hold the key.
- `delay` *(optional)* - seconds to wait after the action.

**When to use:** Use for navigation keys, function keys, confirm/cancel actions, and single-character shortcuts. For global media and volume controls, omit `target_handle`; Windows sends the system media key and Linux maps it to the corresponding `XF86Audio*` key. The built-in macOS adapter reports an explicit unsupported-platform error for these keys.

---

### `hotkey`

Presses a keyboard shortcut.

**Parameters:**
- `keys` - shortcut text using `+`, comma, or space separators, for example `ctrl+l`, `ctrl+shift+escape`, or `alt+tab`.
- `delay` *(optional)* - seconds to wait after the action.

**When to use:** Use for application shortcuts, browser address bar focus, task switching, command palettes, and system shortcuts.

---

### `type_text`

Enters Unicode text into the focused application. On Windows it emits Unicode keyboard events directly and does not modify the clipboard; other platforms use their available native fallback.

**Parameters:**
- `text` - text to enter.
- `delay` *(optional)* - seconds to wait after the action.

**When to use:** Use for text fields, editors, terminals, and any non-trivial text entry.

---

### `cursor_position`

Returns the current desktop cursor position as JSON.

**When to use:** Use before or after mouse actions when the agent needs exact coordinates.

---

### `list_windows`

Lists visible top-level desktop windows as JSON.

**Parameters:**
- `limit` *(default: `50`)* - maximum number of windows to return.

**When to use:** Use to identify visible applications and window titles before interacting with the desktop.

Each window entry also includes `isForeground`, `isMinimized`, and `bounds` when the platform can provide them. `bounds` contains `left`, `top`, `width`, and `height` in virtual-desktop screen coordinates. Use these fields to confirm the intended process and target window before relying on coordinates; a title match alone is not sufficient when multiple windows are open.

---

### `find_windows`

Finds visible top-level windows by optional process name, title substring, foreground state, and minimized state. Matching is case-insensitive for process names and title text.

**Parameters:**
- `process_name` *(optional)* - process name such as `Notepad` or `msedge`.
- `title_contains` *(optional)* - case-insensitive substring of the window title.
- `foreground_only` *(optional)* - return only windows reported as foreground.
- `include_minimized` *(optional)* - include minimized windows; defaults to `true`.
- `limit` *(optional)* - maximum number of matches; defaults to 50.

**When to use:** Prefer this when several windows are open and a process/title predicate is more reliable than choosing by screen coordinates. Re-check the returned handle immediately before a data-bearing action because window handles can become stale.

---

### `screenshot_window`

Captures the screen-space bounds of a visible window selected by native handle. It uses the bounds returned by `list_windows` or `find_windows`; it does not reveal pixels hidden behind another window.

**Parameters:**
- `handle` - native window handle returned by `list_windows` or `find_windows`.
- `path` *(optional)* - output PNG path.
- `include_image` *(optional)* - include PNG bytes in the MCP result; defaults to `true`.
- `highlight_cursor` *(default: `true`)* - draw the red cursor halo on Windows; set to `false` to omit it.

**When to use:** Use after targeting a window when the agent needs a focused visual observation or wants to avoid capturing the entire multi-monitor desktop.

---

### `verify_window`

Checks whether a native window handle still identifies the expected process, title, foreground state, and minimized state. It is observation-only and returns JSON with `ok`, `reason`, and current metadata.

**Parameters:**
- `handle` - native window handle returned by `list_windows` or `find_windows`.
- `process_name` *(optional)* - expected process name.
- `title_contains` *(optional)* - expected title substring.
- `require_foreground` *(optional)* - require current foreground focus.
- `allow_minimized` *(optional)* - allow a minimized match; defaults to `true`.

**When to use:** Call immediately before an input-changing action when a handle may have become stale, and after a meaningful transition when you need a machine-readable postcondition.

---

### `wait_for_window`

Waits for a visible window matching optional process, title, foreground, and minimized-state filters. It never sends input and is bounded to 30 seconds; a single failed window enumeration is retried because the query is idempotent.

**Parameters:**
- `process_name`, `title_contains`, `foreground_only`, `include_minimized` - same targeting filters as `find_windows`.
- `timeout_ms` *(optional)* - maximum wait from 0 to 30000 milliseconds; defaults to 5000.
- `poll_ms` *(optional)* - polling interval from 25 to 1000 milliseconds; defaults to 100.

**When to use:** Use after launching an identified application or waiting for a known window to return after a crash. Do not use a retry loop around clicks, keystrokes, or text entry because repeating those could duplicate a user action.

---

### `activate_window`

Brings a previously enumerated window to the foreground by its native handle.

**Parameters:**
- `handle` - native window handle returned by `list_windows`.
- `restore` *(default: `true`)* - restore the window first when it is minimized.

**When to use:** Call `list_windows` first, verify the process and title, then activate the exact handle before sending input. Windows uses the native window handle and waits until the OS reports that handle as foreground; Linux uses `wmctrl` or `xdotool`; the current macOS adapter reports a clear unsupported error because its window listing does not expose stable native handles.

---

### `close_window`

Requests a graceful close for one exact top-level window handle. The operation posts the platform's normal close request and then checks whether that handle disappeared. It never terminates the owning process. If the application presents a save dialog or rejects the request, the result contains `closed:false` and explains that the window is still present.

**Parameters:**
- `handle` - native window handle returned by `list_windows` or `find_windows`.
- `timeout_ms` *(optional)* - bounded wait from 0 to 5000 milliseconds; defaults to 1000.

**When to use:** Use only after identifying the exact window and confirming that closing it is intended. Prefer this over sending `alt+f4`, because a stale foreground can route a global shortcut to another application.

---

### Targeted desktop input

`move_mouse`, `click`, `scroll`, `press_key`, `hotkey`, and `type_text` accept an optional `target_handle`. When supplied, the server re-enumerates that exact window immediately before input and sends nothing if it is missing or minimized; clicks, scrolling, and keyboard input additionally require it to be foreground. This turns a focus race into a safe, actionable error. The recommended sequence is `find_windows` → `activate_window` → input with `target_handle`. Global media and volume keys intentionally act on the system's media session, so leave `target_handle` unset for those.

---

### Filesystem operations

The filesystem tools make the server useful for general desktop work such as organizing folders. `list_directory` is observation-only, uses an entry limit, and does not follow reparse points during recursive scans. `read_text_file` reads bounded UTF-8 content without changing the file. `create_directory`, `copy_path`, `move_path`, `delete_path`, and `write_text_file` default to `dry_run:true`, returning a normalized plan without changing anything. To apply a mutation, the caller must explicitly pass `dry_run:false` for the exact path that was inspected.

`copy_path` and `move_path` use an exact destination rather than silently treating it as a parent directory. Existing destination directories are never merged, and directories cannot be moved or copied into themselves. `delete_path` is permanent and requires `dry_run:false`; non-empty directories also require `recursive:true`. Dry-run plans do not claim the desktop-control lease, so several safe inspections/plans can run concurrently; the lease is acquired only when a mutation is actually applied. The skill still requires confirmation immediately before destructive deletion when the surrounding user task has not explicitly authorized that exact deletion.

### Semantic UI controls

`find_ui_elements` inspects one exact native window through Windows UI Automation and searches by accessible name, role, or `AutomationId`. It returns a runtime element id, accessible metadata, bounds, and supported patterns such as `invoke`, `toggle`, `select`, `value`, and `expandCollapse`. `invoke_ui_element` and `set_ui_value` re-resolve the element inside the same window immediately before acting, so a stale element id fails instead of being redirected to a different control. The adapter currently requires Windows UI Automation; non-Windows builds return an explicit unsupported-platform error.

### Browser-targeted controls

When a Chromium browser is started with a local `--remote-debugging-port`, `list_browser_tabs` returns exact page target ids, titles, URLs, and debugger endpoints. `wait_for_browser_navigation` waits for one target or URL/title condition with a bounded timeout. `inspect_browser_accessibility` uses CDP's accessibility tree and returns `ax:<nodeId>` ids with roles, names, values, relationships, and DOM mappings. `click_browser_element` and `set_browser_value` re-inspect the same target immediately before acting; setting a value dispatches `input`/`change` but does not press Enter or submit a form. `open_browser_devtools` returns the exact inspector URL and only opens it when `open:true` is supplied. The server accepts only loopback DevTools endpoints and refuses remote WebSocket URLs. Normal browser tabs that were not started with remote debugging remain available to the existing desktop/window tools but are not silently attached through CDP.

### Local Git operations

`git_status`, `git_init`, `git_clone`, `git_create_branch`, and `git_commit` provide bounded local repository workflows. `git_status` is observation-only. The other four default to `dry_run:true`; they return the exact repository, branch, destination, or commit plan and do not contact a remote until a caller explicitly applies the operation. Git arguments are passed directly to the process runner rather than through a shell, so spaces and punctuation in paths or commit messages stay data instead of becoming commands. There is intentionally no automatic push or remote repository deletion in this layer.

### Processes and browser entry points

`list_processes` and `wait_for_process` provide bounded observation for recovery workflows. `launch_application` accepts an executable plus an argument list without shell parsing and defaults to `dry_run:true`. When applied, its returned PID is best-effort: GUI launchers and browsers may reuse an existing process or hand work to another process. Use `wait_for_window` plus a specific title/process identity to find the window the user actually sees. `open_url` accepts only absolute `http` or `https` URLs and also defaults to `dry_run:true`; when explicitly applied, the operating system's default browser handles the URL and any returned PID is likewise best-effort. These tools do not terminate processes and do not implement a force-kill fallback.

## Performance And Integration Notes

- Screenshot capture avoids temporary files when `path` is omitted.
- `include_image:false` avoids PNG encoding unless a `path` is supplied.
- Windows mouse and keyboard actions use batched `SendInput` calls instead of legacy per-event APIs.
- Windows `hotkey` presses all keys down and releases them in reverse order in one batch.
- Windows text entry emits direct Unicode input and leaves the clipboard unchanged.
- Windows activation uses a bounded foreground-stabilization check; activation is reported as failed when the requested handle does not actually become foreground.
- Desktop input can be bound to an exact `target_handle`; a failed target check aborts before mouse or keyboard injection.
- `close_window` uses a graceful, handle-directed close request and verifies the postcondition instead of sending a global shortcut or terminating a process.
- Window enumeration uses at most one retry for observation-only queries; input-changing operations are never retried automatically.
- Windows visible window enumeration caches process names by PID during each call.
- Startup enables per-monitor DPI awareness on Windows for correct coordinate and screenshot behavior on mixed-DPI displays.
- Linux and macOS adapters fail with actionable dependency messages when required desktop commands are missing.
- Release publishing enables single-file and ReadyToRun output for faster Codex startup.
- Browser CDP calls are bound to an exact loopback target id and re-resolve accessibility nodes immediately before browser actions.

## Solution Layout

```text
CodexComputerRunMCPServer.slnx          # Root solution wrapper for CI and local pack commands

src/
|-- CodexComputerRunMCPServer/          # MCP host, tools, service layer, and platform adapters
|-- CodexComputerRunMCPServer.Tests/    # TUnit unit and MCP integration tests
`-- CodexComputerRunMCPServer.slnx      # Source solution file

.mcp/
|-- server.json                         # MCP registry/package metadata
`-- install.md                          # Manual MCP install snippets

skills/
`-- codex-computer-run/                 # Codex Skill bundled into the NuGet package
```

## Configuration

### Lifecycle Safeguards

The server allows multiple Codex sessions to start their own MCP server process so tool discovery remains available in each session. Input-changing tools still coordinate desktop control by taking an exclusive, renewable lease under the platform local application-data folder:

```text
CodexComputerRunMCPServer\control.lock
```

On Windows this is normally `%LOCALAPPDATA%\CodexComputerRunMCPServer\control.lock`. On Linux and macOS it follows .NET's local application-data location for the signed-in user, falling back to the temp directory if no local application-data path is available.

The control lease is acquired by `move_mouse`, `click`, `scroll`, `press_key`, `hotkey`, and `type_text`. If another Codex session currently owns the lease, the tool call fails with a busy message instead of allowing simultaneous mouse or keyboard input. Observation tools (`screenshot`, `cursor_position`, and `list_windows`) remain available from every session.

After the latest control action, the owning process keeps the lease briefly so follow-up clicks or keystrokes from the same session are not interleaved with another session. The lease is also released immediately when the owning MCP process exits.

Idle shutdown is disabled by default so long-lived Codex sessions can call the MCP tools later without finding a closed stdio transport. If you explicitly enable idle shutdown, every tool call updates activity state and active calls are never stopped mid-invocation.

Optional environment overrides:

| Variable | Default | Detail |
|----------|---------|--------|
| `CODEX_COMPUTER_RUN_CONTROL_LOCK` | `true` | Set `false` to disable cross-session desktop-control coordination. |
| `CODEX_COMPUTER_RUN_CONTROL_LEASE_SECONDS` | `60` | Seconds the owning session keeps desktop control after the latest input-changing action. Set `0` to release immediately after each action. |
| `CODEX_COMPUTER_RUN_IDLE_SHUTDOWN` | `false` | Set `true` to enable idle shutdown. |
| `CODEX_COMPUTER_RUN_IDLE_TIMEOUT_SECONDS` | `300` | Seconds without tool activity before shutdown when idle shutdown is enabled. Values `0` or lower disable idle shutdown. |
| `CODEX_COMPUTER_RUN_IDLE_CHECK_INTERVAL_SECONDS` | `10` | Seconds between idle checks. |

### JSONL Action Audit

Auditing is opt-in because desktop actions can involve private applications. Set `CODEX_COMPUTER_RUN_AUDIT=true` to append one JSON object per tool call. The default file is `%LOCALAPPDATA%\CodexComputerRunMCPServer\actions.jsonl` on Windows, or the current platform's local application-data directory. Override it with `CODEX_COMPUTER_RUN_AUDIT_PATH`.

Records include the UTC timestamp, tool name, safe argument metadata, duration, process ID, success state, and a summarized error when a call fails. Text content, screenshot bytes, and full filter values are intentionally omitted; `type_text` records only the character count. Audit write failures are ignored so a diagnostic log cannot break a desktop action or corrupt MCP stdout.

### Fast Codex Desktop Configuration

After publishing, Codex can launch the optimized executable directly. Use the runtime identifier that matches the OS running the signed-in desktop session.

Windows:

```toml
[mcp_servers.codex-computer-run]
command = "PathTo\\CodexComputerRunMCPServer\\artifacts\\publish\\win-x64\\CodexComputerRunMCPServer.exe"
args = []
```

Linux or macOS:

```toml
[mcp_servers.codex-computer-run]
command = "/path/to/CodexComputerRunMCPServer/artifacts/publish/linux-x64/CodexComputerRunMCPServer"
args = []
```

The checked-in `.codex/config.toml` uses the Windows fast published-executable path for this workspace.

### Manual MCP Client Configuration

Published executable:

Windows:

```json
{
  "mcpServers": {
    "codex-computer-run": {
      "command": "PathTo\\CodexComputerRunMCPServer\\artifacts\\publish\\win-x64\\CodexComputerRunMCPServer.exe",
      "args": []
    }
  }
}
```

Linux or macOS:

```json
{
  "mcpServers": {
    "codex-computer-run": {
      "command": "/path/to/CodexComputerRunMCPServer/artifacts/publish/linux-x64/CodexComputerRunMCPServer",
      "args": []
    }
  }
}
```

NuGet package through `dnx`:

```json
{
  "mcpServers": {
    "codex-computer-run": {
      "command": "dnx",
      "args": [
        "CP.CodexComputerRun.Mcp.Server@1.*",
        "--yes"
      ]
    }
  }
}
```

Development source run:

```json
{
  "mcpServers": {
    "codex-computer-run": {
      "command": "dotnet",
      "args": [
        "run",
        "--project",
        "PathTo\\CodexComputerRunMCPServer\\src\\CodexComputerRunMCPServer\\CodexComputerRunMCPServer.csproj",
        "--configuration",
        "Release",
        "--no-launch-profile"
      ]
    }
  }
}
```

Use forward slashes in the project path on Linux and macOS.

### Are `mcp-config.development.windows.json` And `mcp-config.windows.json` Required?

No. They are optional convenience snippets for MCP clients that import JSON config files manually.

Required or primary MCP/Codex files are:
- `.mcp/server.json` for MCP package metadata.
- `.mcp/install.md` for install notes.
- `skills/codex-computer-run` for the bundled Codex Skill.
- `.codex/config.toml` for this local Codex workspace.
- `.mcp.json` only if your client reads repository-local MCP JSON configuration.

## Build

Windows PowerShell:

```powershell
dotnet restore .\CodexComputerRunMCPServer.slnx
dotnet build .\CodexComputerRunMCPServer.slnx --configuration Release
```

Linux or macOS:

```bash
dotnet restore ./CodexComputerRunMCPServer.slnx
dotnet build ./CodexComputerRunMCPServer.slnx --configuration Release
```

If a running MCP server locks the default `bin\Release` output, build to a verification output path:

```powershell
dotnet build .\CodexComputerRunMCPServer.slnx --configuration Release --no-restore /p:OutputPath=D:\Projects\Github\chrispulman\CodexComputerRunMCPServer\artifacts\verify\bin\
```

## Test

Windows PowerShell:

```powershell
dotnet test --project .\src\CodexComputerRunMCPServer.Tests\CodexComputerRunMCPServer.Tests.csproj --configuration Release
```

Linux or macOS:

```bash
dotnet test --project ./src/CodexComputerRunMCPServer.Tests/CodexComputerRunMCPServer.Tests.csproj --configuration Release
```

Coverage with TUnit/Microsoft Testing Platform:

```powershell
dotnet test --project .\src\CodexComputerRunMCPServer.Tests\CodexComputerRunMCPServer.Tests.csproj --configuration Release -- --coverage --coverage-output coverage.cobertura.xml --coverage-output-format cobertura --results-directory .\artifacts\test-results
```

Release and skill verification (2026-10-04):
- 109 TUnit tests passed with .NET SDK 10.0.401; the solution builds with zero warnings and errors.
- The coverage MCP reports 100% line and branch coverage for `TryAutoInstall` and `FilesMatch`, and 91.67% line coverage for the installer class.
- Repository and package verification confirm `skills/codex-computer-run/SKILL.md` and `skills/codex-computer-run/agents/openai.yaml` are bundled.
- Local installation from the packed tool verified automatic skill refresh and an MCP handshake discovering all 40 tools.
- Native Win32 P/Invoke shims are excluded from coverage and verified through the service boundary plus live MCP tool discovery.

## Publish

### Signed NuGet releases

`BuildOnly.yml` builds and runs TUnit tests on Windows, Linux, and macOS for pushes and pull requests. Publishing is performed by the manually dispatched `BuildDeploy.yml`, following the UIInspect.MCP release setup: calculate the version, test and pack, sign with Certum SimplySign, verify the signer certificate, publish the signed artifact through NuGet trusted publishing, then create the GitHub release. Main-branch pushes run verification only.

Configure the GitHub `release` environment with these secrets:

| Secret | Value |
|--------|-------|
| `CERTUM_USER_ID` | SimplySign account user ID |
| `CERTUM_OTP_URI` | SimplySign TOTP URI |
| `CERTUM_CERT_FINGERPRINT` | Signing certificate SHA-256 fingerprint |
| `NUGET_USER` | NuGet.org profile name that owns or can publish the package |

Create a NuGet.org trusted publishing policy for repository owner `ChrisPulman`, repository `CodexComputerRunMCPServer`, workflow filename `BuildDeploy.yml`, and environment `release`, with scope for `CP.CodexComputerRun.Mcp.Server*` (the pointer package and six platform packages). See the [NuGet trusted publishing setup](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing). The workflow uses the same `ghcr.io/reactiveui/certum-signer:latest` image as UIInspect.MCP; the signing job requires that image to be accessible. Every platform package is published before the pointer package, following the [.NET tool publishing requirements](https://learn.microsoft.com/en-us/dotnet/core/tools/rid-specific-tools#publish-your-tool).

Dispatch **BuildDeploy** with a `patch`, `minor`, or `major` bump, and a `none` (stable), `alpha`, `beta`, or `rc` channel. Optionally choose a source Git ref. New releases use `v`-prefixed tags; existing unprefixed tags are retained. With no stable `v` tag, the version calculation starts at `1.2.0`, so the first patch release is `1.2.1`. Pre-release sequence numbers increment for the selected version and channel. The package, bundled MCP manifest, release tag, and GitHub release use the same calculated version.

To recover a partially published release, set **releaseVersion** to its exact version (for example `1.3.0`). This overrides the bump/channel calculation; an existing Git tag still prevents a completed release from being repeated. Already published platform packages are skipped, allowing the missing pointer package to be published at the same version. Packaged MCP metadata is checked for BOM-free UTF-8, valid JSON, package identity, and matching release versions before signing or publishing.

### Published executables

The helper script name is historical; it now accepts Windows, Linux, and macOS runtime identifiers.

```powershell
.\scripts\publish-windows.ps1 -Runtime win-x64
.\scripts\publish-windows.ps1 -Runtime linux-x64
.\scripts\publish-windows.ps1 -Runtime osx-arm64
```

Direct command:

```powershell
dotnet publish .\src\CodexComputerRunMCPServer\CodexComputerRunMCPServer.csproj --configuration Release --runtime win-x64 --self-contained false --output .\artifacts\publish\win-x64
```

## MCP Verification

The TUnit suite verifies MCP metadata, the bundled Codex Skill, platform adapters, lifecycle behavior, and the static tool facade. The published `win-x64` executable was also validated with an MCP stdio `initialize` and `tools/list` handshake. The server reports all 40 tools:

```text
activate_window, click, click_browser_element, close_window, copy_path, create_directory, cursor_position, delete_path, find_ui_elements, find_windows, git_clone, git_commit, git_create_branch, git_init, git_status, hotkey, inspect_browser_accessibility, invoke_ui_element, launch_application, list_browser_tabs, list_directory, list_processes, list_windows, move_mouse, move_path, open_browser_devtools, open_url, press_key, read_text_file, screenshot, screenshot_window, scroll, set_browser_value, set_ui_value, type_text, verify_window, wait_for_browser_navigation, wait_for_process, wait_for_window, write_text_file
```

Live Linux and macOS desktop behavior depends on the active graphical session, installed command dependencies, and OS-level permissions.

## Example Prompts For Your AI Assistant

Once configured, you can ask things like:

- "Call `screenshot` and describe the active window."
- "Call `find_windows` for `msedge` with a title containing `Discord`, activate the returned handle, then call `screenshot_window`."
- "Wait for the identified Notepad window, verify its handle and foreground state, then enter the requested text."
- "List visible windows and tell me which browser tabs or apps are available."
- "Move the mouse to `x=400`, `y=300`, click, then take another screenshot."
- "Press `ctrl+l`, type `https://example.com`, then press `enter`."
- "Enter this text into the focused editor using `type_text`."
- "Scroll down 5 notches and confirm what changed on screen."
- "Get the cursor position before clicking."

## Safety Notes

This server controls the active desktop. Mouse, keyboard, and clipboard actions affect the currently focused application. Use it only in a trusted desktop session and pair destructive UI actions with screenshots or window checks first.

### Interaction policy

The bundled Codex Skill distinguishes reversible interface maintenance from data-bearing or destructive actions. When a user explicitly asks to debug a named application, developer mode can continue through low-risk operations such as switching tabs, opening DevTools, reloading an identified page, dismissing a modal, or closing a confirmed empty tab after the target window has been identified. It should not require a separate confirmation for every click in a known sequence.

Developer mode does not remove target-window checks or authorize sending messages, submitting forms, joining calls, deleting data, making purchases, or changing account and security settings. It also must not assume that a tab is empty when it contains unsent text, an upload, an active call, recording, streaming, media playback, or another pending operation.
