# AI E: unified Playtest hub
Scope: navigation only, v0.2.3 baseline f0631a4. No relay, game assets, Steam authentication, production deployment or other worktree changes.

## Controls
F7 opens/closes the hub in the loaded Main scene. Mouse selects actionable rows; Tab/arrows or XInput D-pad cycles focus, Enter/A selects, Escape/B backs out of Settings then closes the hub. F7 always closes. Page Up/Down, previous/next, and mouse wheel (where legacy Input is available) paginate lists of five. Focusable rows are only those with a real action; unavailable integrations appear as plain information. Losing foreground closes the hub and restores captured cursor state. Main-scene exit and plugin unload call existing ClearBrowser.
Settings reuses D-owned visual settings page and original persistence; no new settings semantics. Sessions reuse validated endpoint config, refresh, join current map and leave methods. A room on a different map is informational only until D delivers verified switching; no arbitrary download. Players are baseline peer names without teleport until D registers a provider. Chat remains independent. Graphics and Performance point to existing F8 Sky Studio until C supplies a provider. Diagnostics shows local connection status, map, player count, resolution and baseline; no credentials or chat logs.
An 800x600 design with 50 logical units of outer clearance scales to the smaller screen dimension and centers in ultrawide. UI labels containing player/map/provider data disable rich text, limit lengths, and wrap/truncate rather than expanding. The hub is read-only for unsupported functions.

## Provider contract (B, C, D, G)
Main-thread only; this is an optional navigation adapter, not networking, game control, or a shared protocol change.
The public global type PlaytestHubBridge accepts:
- Register(string page, Func<IReadOnlyList<PlaytestHubBridge.Row>> provider), returns bool.
- Unregister(string page, same delegate), safe if replaced.
- Row(string Title, string Detail, Action? Activate = null): null means informational, not clickable.
- RegisterExternal(string page, Func<(string Title, string Detail, Action? Activate)[]> provider) returns IDisposable?; dispose on unload. Uses only CLR types, allowing C's independent assembly to discover PlaytestHubBridge in loaded JibbersPlaytestDemoPort assembly and invoke through reflection without hard dependency. If absent, retain F8 legacy UI.
- IsOpen and CloseForExternalOverlay() (main thread) let native chat / Sky Studio coordinate focus; close hub BEFORE opening their overlay, not after. No change to native input patches in E.
Allowed pages: Players, Chat, Graphics, Performance, Diagnostics. One provider per page; cap 100 rows. Read at most every 250ms while selected; return cached local data, never block on network/asset I/O. Keep actions safe/idempotent, revalidate current player/map/connection and settings before execution, use stable row titles where possible, return status rows after action. Do not display secrets or raw untrusted rich text. Provider exceptions produce informational unavailable row, action exceptions report generic failure. Unregister before provider unload. If integrated settings need additional rows, D owns PlaytestVisualSettings; coordinate scroll/layout with E/G. B retains native chat behavior when disconnected; provider may expose a real open-chat action only after native or fallback overlay is verified. C retains F8 until merge. D owns teleport/maps and actual settings. The integrator should not wire unsupported actions.

## Release gate / test evidence
Build target: net6.0, .NET SDK available on Windows; compatible locally generated BepInEx interop for Steam app 4397910 build 26701377. Build command (read-only reference to Playtest BepInEx):
    dotnet build src/multiplayer/DemoPort.csproj -c Release "/p:BepInExPath=$env:JIBBERS_BEPINEX_PATH"
Build: succeeded, zero errors; 17 pre-existing unused-field warnings in baseline files. No game installation performed.
Isolated pure layout/pagination/focus smoke (net8.0):
    dotnet run --project docs/ui/smoke/HubSmoke.csproj -c Release
47 assertions pass: panel fit, centering, minimum scaled label size at 1280x720, 1920x1080, 3440x1440, 2560x1080 and 800x600; empty/full/partial pages, shrink bounds, focus wrap.
These calculations do NOT validate Unity rendering, long-text legibility, physical controller behavior, or cursor/input focus in-game. XInput only (not all controllers), and legacy Unity mouse wheel can be unavailable. This implementation deliberately does not patch gameplay input; native game may still observe same buttons while hub is open. G/B/C need verified native input/focus gating; do not claim no stuck inputs until tested. No in-game screenshots or multiplayer runtime testing due to coordinated shared-game restriction.

## Integrator coordinated test checklist
- Capture baseline F7 and new F7 at 720p, 1080p, 3440x1440 and 2560x1080. Inspect tabs, longest map/player names, disconnected errors and settings +/- controls, pagination, no clipping.
- Open/close repeatedly with mouse, keyboard and XInput; hold buttons on open, Escape/B back, alt-tab, map/scene change, unload and F8/native chat transitions. Confirm cursor restores exactly and no unintended skiing/menu actions. Test non-XInput controller separately.
- Two approved clients: refresh, join same map, leave, reconnect, full/mismatched map status, >5 rooms, >5 players, settings save after restart, provider registration/unregister, provider exceptions. Never restart shared game independently; no production VPS.
- Verify old F7 via fallback flag and verify all B/C/D actions against real owners before enabling integration. Verify normal Steam login and stock game behavior.
- Collect screenshots and runtime acceptance results in G's test report, redacted of private information.

## Rollback
Create an empty JibbersPlaytestHub.legacy file in the Playtest BepInEx/config directory BEFORE launching (or before rebuilding the browser after scene unload) to choose the original F7 session layout; delete flag to return to new hub. This does not touch user settings. The original layout shares safe lifecycle changes, not a byte-identical old DLL. Flag selection is per browser lifetime. For full rollback, revert E's commit and rebuild against same compatible interop, restore only approved Playtest multiplayer plugin through integrator; no game binaries, config, saves or other mods altered. Do not deploy independently.
