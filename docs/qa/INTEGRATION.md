# Integration plan and versioned contract register (revision 1)

AI G plans only. Owner-designated integrator alone merges, deploys or schedules shared installs. Feature PRs observed 2026-12-06 (not independently built by G):
| Order | PR | Head at inspection | Status/required action |
|---|---|---|---|
| 0 | G QA | this branch | Bring QA fixtures into integration staging; preserve baseline |
| 1 | A #3 | 9f85af1 | Draft; loader provenance, release key, clean bootstrap and signed updates |
| 2 | B #5 | b8eca86 | Draft; opt-in side chat, native bridge unverified |
| 3 | C #1 | b80e73f | Ready for review, runtime graphics pending |
| 4 | D #4 | 534f100 | Draft; no safe teleport/automatic map switch, native parity partial |
| 5 | E #2 | 4c3fc66 | Draft; provider registration/focus not verified |
| 6 | F #6 | 595fc73 | Draft; loopback voice prototype only, exclude from player release |
Recheck current PR heads, review, CI and author acceptance before integrating. PR numbers/heads are a snapshot; draft does not mean approved. No merge into main performed. Keep an isolated integration branch/worktree designated by owner; stage sequentially, rebuild both plugins and run all suites after each merge, stop on regression; record exact SHA and feature flags. Never resolve overlaps by blindly taking either side. Baseline DLLs and signed rollback manifest retained offline by integrator, not committed.

## Interface register
- Movement v1: JSON newline framing, max request 8192 B, response 49152 B, server-owned 12-hex session ID, 8 peers/room. Legacy join/pose/snapshot remains valid. Optional capabilities negotiated; never require new client fields. Existing pose/asset token not a Steam identity.
- B chat v1: opt-in JIBBERS_PLAYTEST_CHAT=1 plus client Enabled; separate TLS chat-poll/chat-send with live id/asset_key/token; chat-events, chat-ack/chat-wait. Server owns room/name; max 240 code points, 64 events, 8 per page, message ID dedup. No content logging. Preserve old snapshot decoder. F10 fallback, native probe only until verified.
- C GraphicsApi.Version=1: optional main-thread bridge, IsAvailable, SkyPresets/Filters, SetSky/SetFilter/SetWarm/SetPreset, Snapshot/ResetBenchmark/OpenStudio. Native default; retain F8; close hub before overlay. No network settings.
- D client quality: preserve manifest ordering and chat tick lifecycle; reconnect flag only, no unsafe teleport/auto map switch. Do not expose installed dependencies as visual fidelity. D owns visual settings and actual player operations.
- E PlaytestHubBridge: optional main-thread Register/Unregister/RegisterExternal providers, one per page, actions only when real; IsOpen/CloseForExternalOverlay, 250 ms polling. Adapter for B/C/D is an integration request, not completed by QA. Retain legacy F7 flag and F8/F10; verify input isolation and cursor state.
- F voice_v1 proposal: opt-in separate transport, one-time server ticket bound to live room/session, validated positions from pose path, revoke on leave/switch/disable. Never use asset token or official credentials. Current voice transport loopback plaintext TCP; no public binding or distribution. Needs audited encrypted transport, lifecycle/menu wiring, device and dependency tests before voice release.
- A signed manifest: stable/beta separate, RSA-PSS SHA256 pinned public key, exact bytes, sequence, build/channel checks, only two owned plugin DLLs. Fresh bootstrap disabled until genuine clean machine test; modified baseline interop provenance outstanding. EXE updates suite, not itself. No key or generated interop in repo.

## Staging gates
Run existing relay, G fixtures, A launcher tests/build, B relay chat tests, C graphics harness, D quality harness, E hub smoke, F voice tests/smoke if prototype included. Commands in each PR. A/B/C/D/E/F results are author-reported until rerun on integrated SHA. Validate both capabilities off and on, including old client against new relay, new client against old relay. Inspect license notices, secret scans and artifact allowlist; do not distribute game binaries, generated interop or unrelated files. No production change until owner signs off; F remains off/excluded until dedicated secure voice release gate. If unsupported controls are missing, hide/label them rather than pretend functional.
