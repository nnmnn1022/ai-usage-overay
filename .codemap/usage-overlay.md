# Usage overlay map

- Scope: Windows desktop overlay for Codex and Claude Code subscription usage.
- Revision: uncommitted working tree.
- Entry point: `App.xaml` starts `MainWindow`.
- Window flow: `MainWindow.xaml` hosts `WebView2CompositionControl` (needs Windows-versioned TFM; enables translucent page); `MainWindow.xaml.cs` maps `ui/` to `https://usagefloat.local/` (real origin so `localStorage` persists), handles page messages, refreshes every five minutes. Page requests first refresh on load.
- Usage flow: `UsageReader.ReadAll` queries providers concurrently. Codex uses the installed `codex app-server`; Claude uses the local Claude Code OAuth credential and Anthropic usage endpoint. Credentials stay in their existing CLI stores.
- Tray: `MainWindow` owns a WinForms `NotifyIcon` (`UseWindowsForms`, its global usings removed in csproj). Left click / "표시" shows; "종료" closes the window and exits.
- UI messages: `refresh`, `close` (hides to tray), `drag` (Win32 `WM_NCLBUTTONDOWN` caption drag, not `DragMove`; `WM_MOVING` uses cursor monitor working area, snaps each axis within 16 px including corners, and clamps each axis so the window stays visible; moving inward releases the snap), `{type:"size",width,height}` (window fits bar; first placement top-center of work area, later keeps center or its snapped edge). Provider snapshots travel to the page as JSON; labels are `5H`/`1W` from `UsageReader`.
- UI: single top bar (`ui/index.html`), text only: per provider a name plus 2-row grid (`5H`/`1W` label, percent, reset time). Page reports measured width and height. CSS vars `--a` (opacity 95/85/65 toggle) and `data-theme` light/dark, both saved in `localStorage`. Composition control fires each click twice; page drops duplicate clicks within 300ms. Load failure logs to `%TEMP%\usagefloat-err.txt`.
- Install/autostart: `install.ps1` publishes to fixed `%LOCALAPPDATA%\UsageFloat\app\` and sets `HKCU\...\Run\UsageFloat` to that exe. Re-run after changes; `-Uninstall` removes both.
- Tests: `tests/ai-usage-overlay.Tests` (xUnit) covers `internal static` parsers `AddCodexWindow`, `AddClaudeWindow`, `RoutesToOpenAi` via `InternalsVisibleTo` in `AssemblyInfo.cs`. Root csproj excludes `tests/**`.
- Unverified: live provider responses and sign-in behavior.
