# Coordinated runtime test sheet

Status vocabulary: PASS = evidence for this exact SHA and environment; FAIL = observed incorrect behavior; NOT TESTED = no relevant execution or skipped; BLOCKED = prerequisite missing, underlying test NOT TESTED. All candidate runtime rows below are NOT TESTED. Attach only sanitized summaries, never raw logs/tokens/player names/chat/audio/private paths. No slot reserved yet; owner/integrator must confirm one.

| Gate | Reproducible acceptance steps | Status |
|---|---|---|
| G01 baseline | Two authorized Steam players on stock same map; 10 min skiing/boarding, leave/rejoin; record p50/p95 frame ms, FPS, RAM and latency | NOT TESTED |
| G02 launcher clean | Genuine clean Windows VM/PC, authorized app/build, no .NET runtime requirement; install via signed EXE, generate interop locally, launch normally through Steam, F7 | NOT TESTED |
| G03 updater negative | Wrong app/build, bad signature/hash/path, wrong channel, replay, offline, truncated download, interrupt process during staged replacement; preserve old runnable suite and unrelated settings/saves | NOT TESTED |
| G04 rollback | Successful signed update, rollback previous DLL hashes, auto-update paused; uninstall/repair preserves preexisting loader, unrelated mods and settings; re-enable explicitly | NOT TESTED |
| G05 mixed versions | v0.2.3 and staged client both directions, flags off/on; no disconnect on unknown fields, join/leave/session counts | NOT TESTED (baseline synthetic PASS) |
| G06 2–8 players | Repeat stock and custom rooms at 2,4,8 players, 10+ min, both sports, moving/jumps, idle, join wait, explicit leave, abrupt network loss, reconnect/map switch | NOT TESTED (baseline synthetic PASS) |
| G07 cosmetic fidelity | Stock skier/boarder, custom top/pants/helmet/glasses/skis/board, missing mods, offline/failed import, budget caps; no unexplained white clothing, no hidden downloads | NOT TESTED |
| G08 chat | Enable both flags in isolated relay; two clients receive one message/one join/leave; spoof, markup, overlength, spam, disconnect, cross-room isolation, old clients still move; Enter/Escape and native offline behavior | NOT TESTED |
| G09 graphics | Same route/camera/resolution/player count, 30 s warmup + 30 s sample each Native/Balanced/Potato/restored Native; sky/default/custom, warm/filter, transition, repeat enable/disable, exact restore; record p95/FPS/RAM | NOT TESTED |
| G10 menu | 720p/1080p/ultrawide, longest labels, page >5, keyboard/mouse/controller, Escape/B, alt-tab/scene change, F7/F8/F10, provider errors; no clipping/input bleed/stuck cursor; save settings | NOT TESTED |
| G11 voice | Only after secure integration; explicit opt-in, no capture while off, PTT release on focus loss, near/far, both directions, mute/deafen, device unplug/permission, room switch/crash, no recording or secret logs; 2/8 latency and bandwidth | BLOCKED |
| G12 recovery | Isolated relay restart, 100 ms RTT/30 ms jitter/1% loss as proposed test profile; legacy + candidate; verify reconnect without loops or duplicate identities, explicit leave cancels | NOT TESTED |
| G13 release | All applicable gates PASS, no high severity defects, third-party notice audit, artifact/hash review, owner signoff. Unsupported features disabled and disclosed. | BLOCKED |

## Slot coordination
Owner/integrator chooses time and approves exact candidate SHA, backup and isolated relay endpoint. Proposed slots (not booked):
1. Baseline + integrated A–E on two genuine authorized PCs: 45–60 min, run G01 and G05–G10/G12; collect screenshots/metrics with consent. Only integrator handles one coordinated restart or rollback, notify A–F before start/end.
2. Clean Windows authorized installation and signed update failure/rollback: separate VM/PC, G02–G04; no test on shared live game.
3. Eight-player soak (or 2 real + 6 synthetic with limitations explicitly recorded): G06/G07/G12; voice separate only after secure integration. Never use production relay for QA.
Record exact SHA, plugin hashes, app/build, flags, GPU/CPU class, test count, anonymous tester IDs, steps, expected/observed, duration, p50/p95 frame ms, average FPS, RTT, bytes/sec, RAM, evidence location, status. Proposed performance gate: no more than 10% p95 regression vs matched baseline, no unexpected disconnects or growing memory/asset backlog in 10+ min. Owner must approve thresholds before release; no measured pass yet.

## Rollback and evidence hygiene
Stop on crash, Steam login change, unintended official chat, leaked credentials/audio, corrupted saves or wrong-build write. Integrator disables chat client/relay flags, voice off and listener closed, Native graphics or baseline DLL, auto-rejoin off, legacy hub flag. Restore approved Playtest-only previous suite via journal-backed launcher rollback, verify hashes and normal Steam launch; if restore conflict preserve journal and investigate. No demo, VPS or main changes by QA. Revert QA commit alone to remove fixtures/docs; no runtime effect.
Record allowlisted numeric metrics, test IDs, build/SHA and generic error category only. Never paste raw private logs, auth values, asset keys, voice tickets, chat, screenshots with account identifiers, full file paths or network addresses into Git/PR. For debugging keep private original locally with access restricted; manually inspect sanitized output before sharing. No automated raw-log redactor claimed.
