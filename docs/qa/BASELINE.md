# Baseline evidence — 2026-12-06 (AI G)

Scope: baseline-v0.2.3, f0631a4f3243f77aeedb3ea1a71d93088784f8cb, clean feature/qa-integration worktree before QA changes. Main matched this SHA at inspection. Steam app 4397910, build 26701377 confirmed from local manifest; compatible Playtest interop exists. No game started, stopped, installed or modified; no VPS contacted.

## Independent evidence
| Check | Result | Evidence |
|---|---|---|
| Multiplayer Release net6.0 | PASS | 0 errors, 17 unused-field warnings, exit 0 |
| Graphics Release net6.0 | PASS | 0 errors, 0 warnings, exit 0 |
| Existing relay | PASS | 34 tests, 2.627 s, exit 0 |
| QA integration fixtures | PASS | 6 tests, 1.021 s, exit 0 |
| Real two-player baseline | NOT TESTED | Owner previously reported working; no new slot |
| Baseline FPS/p95, latency, bandwidth, RAM | NOT TESTED | Capture paired route during slot |
| Real clean-machine install | NOT TESTED | Requires authorized Steam/Windows machine |

Commands from repository root (set JIBBERS_BEPINEX_PATH to compatible local Playtest BepInEx; never copy interop into Git):
```powershell
dotnet build src/multiplayer/DemoPort.csproj -c Release "/p:BepInExPath=$env:JIBBERS_BEPINEX_PATH"
dotnet build src/graphics/PlaytestSkybox.csproj -c Release "/p:BepInExPath=$env:JIBBERS_BEPINEX_PATH"
Push-Location relay
py -m unittest discover -p 'test_*.py' -q
Pop-Location
py -m unittest discover -s tests/integration -p 'test_*.py' -v
```
Use Python 3.11+; .NET SDK 8.0.412/9.0.306/10.0.403 and 3.1.426 present; local builds worked targeting net6.0. Run both commands on each staged candidate; capture exit codes and skipped tests separately.

Fixtures use loopback dynamic ports and synthetic payloads; no TLS/WAN, no Unity, no mod.io downloads. Eight clients in one room exchange positions, reject ninth admission (source limit or room full), count sessions; a legacy and negotiated peer exchange poses and manifest cache, unknown optional input ignored, abrupt disconnect/rejoin and room isolation work, oversize disconnect recovers. Windows fixtures use disposable dummy files, validate wrong build rejection, baseline update backup and manual restore, unrelated file hashes. They do not validate signed EXE, genuine clean install, automatic failure rollback, power loss or uninstall. Baseline scripts are not release candidate installers.
