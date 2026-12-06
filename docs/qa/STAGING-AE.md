# A–E local integration staging — 2026-12-06

Owner requested next integration step. Dedicated branch integration/qa-ae, separate local worktree. Baseline f0631a4, G dcbac69. Staged exact reviewed heads: A 9f85af1, B b8eca86, C b80e73f, D 534f100, E 4c3fc66. Merge checkpoints ef745af, 382dd2c, 3fde90f, 2be331c, 0944eff. No merge conflicts. F excluded. Main and feature branches unchanged.

## Evidence
- Each checkpoint: multiplayer Release build PASS (17 baseline warnings, zero errors), graphics Release PASS (zero warnings/errors); relay 34 before B, 38 after B; G integration fixtures six PASS each.
- A launcher fixture harness 48 PASS, live-game guard SKIP (game not running); read-only actual Playtest loader profile audit PASS, approved profile required. Development self-contained EXE publish PASS, --probe exit 0. Placeholder key means no signed public update; clean Windows and genuine install not tested.
- C pure graphics tests 12 PASS, D pure quality 32 PASS, E pure layout 47 PASS. After integration adapter changes: both plugin builds PASS, relay 38, G 6, C 12, D 32, E 47 all PASS; A unchanged. Aggregate 183 passing checks, one skipped, not 183 runtime tests.
- Staging adapter uses optional loaded GraphicsApi v1 reflection; external registered providers retain priority. Main-thread graphics actions, no plugin hard dependency. F8 handoff closes hub first; readback/status only. Player status cached 2 s except roster changes; auto-rejoin existing persistence. Chat status is read-only, F10 instructions only, no duplicate tick or native interception. Chat overlay availability resets on unload/failure. No game/runtime, account, production endpoint or relay configuration changes.
- Adapter source compiled, not exercised in Unity; reflection invocation, focus/cursor, settings readback, old/new client behavior and visual fidelity remain NOT TESTED. Unsupported teleport/auto map switch remain absent.

## Local build artifacts (not distributed)
| Relative file | Bytes | SHA256 |
|---|---:|---|
| launcher/bin/publish/JibbersPlaytestModStudio.exe | 161787016 | 668ACAE5061CF95FD0A0876D7F42FAAE869A0EBB5D83614FD9B0820F0585CBA2 |
| src/multiplayer/bin/Release/net6.0/JibbersPlaytestDemoPort.dll | 368128 | BAEF5282E16CE17DB89833A62768FFD2CD053739262DF2225AA3A1BB8456D4DD |
| src/graphics/bin/Release/net6.0/JibbersPlaytestSkybox.dll | 16039424 | 65D8C22AAF2DC3B4AFEEEF76A278A6B90FA1A8E0DA0017D32480C9C6F74B0A01 |

Hashes are local build evidence, not signed release manifest. Keep all binaries/logs out of Git. Rebuild if sources change.

## Coordinated next slot
Owner/integrator confirms A–F done with shared game, two authorized Steam PCs and isolated TLS relay endpoint. Back up owned DLLs/config, record baseline metrics and hashes, deploy only approved Playtest plugins in test installation, then launch normally through Steam. Chat off initially; enable on isolated relay and client only for G08. Test F7/F8/F10, native controls, same-map movement, outfits, leave/rejoin and graphics restore; use RELEASE-GATES.md G01/G05–G10/G12. Do not use production VPS or bypass auth. No slot acquired yet. Clean-machine, signing, notices, native input, eight-player soak and voice remain release blockers. Revert adapter commit in staging or restore known-good Playtest-only DLLs via approved backup; never modify demo.
