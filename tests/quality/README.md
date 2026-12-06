# AI D — multiplayer quality handoff (partial, integration candidate)

## Scope
Base f0631a4, v0.2.3. No protocol/relay changes, no authentication changes, no shared install or VPS changes. Build uses compatible locally generated Playtest interop, app 4397910 / build 26701377.

## Implemented
- Multiplayer.cs / MultiplayerQuality.cs: bounded membership, per-row legacy snapshot filtering, unique lowercase server IDs, finite vector and safe-integer checks. Negotiated manifest decoding remains strict and ordered. Bounded auto reconnect (1/2/4 seconds; at most three retry attempts per session) on transient TCP/sync failures, same map only; no retries on TLS/enrollment/join rejection. Explicit leave cancels; setting auto_reconnect (default true) can disable it.
- MultiplayerPresence.cs: stale sequence cannot replace last accepted pose; UI status distinguishes declared mods present from rendering fidelity.
- PlaytestModDownload.cs: bounded cosmetic status, size reservation based on larger archive/unpacked size, no arithmetic overflow. Keep pending native install handle on timeout/leave; catalog failure clears audit mode. Native SDK cannot be forcibly canceled here. No arbitrary URLs.
- PlaytestModRegistry.cs: reject reparse points on config ancestors beneath asset root and skin PNGs.
- PlaytestVisualSettings.cs: F7 > Settings > Players, read-only seven remote rider rows (valid poses, not all connected idle members), first missing dependency status, auto-rejoin toggle; paint every 2 seconds. No shared UI file edited.
- tests/quality: standalone .NET 8 console checks linked to actual pure quality and manifest code.

## Test evidence (local only)
- dotnet run --project tests/quality/QualityChecks.csproj -c Release: 32/32 checks passed.
- dotnet build src/multiplayer/DemoPort.csproj -c Release with verified local Playtest BepInExPath: 0 errors, 17 pre-existing warnings.
- relay: py -m unittest discover -p 'test_*.py' -q: 34 tests passed. No relay changes or deployment.
- git diff --check: no whitespace errors (Windows line ending warnings only).
- Pure tests cover 1–7 peer rows, malformed rows, duplicate IDs, sequence policy, manifest reset, retry delay, bounds and download budget. Not an actual 2–8 player game session.

## Native settings audit
| Control | Status |
|---|---|
| Distance detail, full-detail distance/player count, low-detail distance | Existing independent rig cadence control; source audited, not newly playtested |
| Shadow distance | Existing local remote-renderer shadow control; source audited |
| Nameplates | Existing local renderer option |
| Mod streaming / per-mod / total budget | Existing native catalog-only policy, budget arithmetic tested; actual import unverified |
| Auto rejoin | New client flag, bounded retry policy tested, live recovery pending |
| Opacity, blocker/away opacity, clothes toggle/distance | Unsupported/pending: no verified independent renderer semantics |
| Cloth sim/substeps/layering | Unsupported: independent renderer is not native cloth simulation |
| Carving, audio, drones, join wait | Unsupported/pending: no verified safe native binding |

## Integration requests
- AI E: retain or adapt Players subpage and QualityPlayerStatus(Peer); expose reconnect flag and clear empty-state. Do not treat installed dependencies as proof of rendered appearance. BrowserJoin already refuses map mismatches and requests native map load; retain it. Automatic native map switch is not implemented.
- AI B/integrator: MpReceiveSnapshot / MpConnect are shared touchpoints; preserve ordered manifest decoding, cancellation and existing chat dispatch/handshake hooks during merge.
- Integrator: coordinate a test slot; do not deploy until pass. Verify 2–8 clients, current and legacy clients, latency/jitter/disconnect, explicit leave during retry, map switch while connecting, 10+ min play, stock/custom gear/clothes and missing-mod failure, no white fallback, budget and FPS. Confirm F7 page layout, import timeout handling and config persistence.
- Safe teleport still stubbed: native ragdoll respawn/ground semantics not verified. Do not enable direct transform teleport without real game testing. Map mismatch protection exists but automated switching not ported. White fallback, full outfit fidelity and FPS remain unverified. No native screenshots were supplied in this handoff; settings audit uses handoff categories and current source.

## Rollback
Toggle Auto Rejoin off (or set auto_reconnect=false in the Playtest visual settings JSON) to disable retries. Revert this branch commit through the integrator if necessary and restore only the known-good Playtest plugin DLL using approved installer/test procedure. Existing settings are additive and old clients ignore the new field; no relay or account migration. No demo changes. Do not manually modify shared runtime or VPS.
