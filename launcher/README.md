# AI A — launcher integration handoff

**Development candidate, not a distributable release.** Scope: launcher/ and release/ only. Existing beta scripts, multiplayer, graphics and relay sources remain untouched. No demo changes, live installation, game restart, VPS changes or release publishing.

## Build and test

Windows x64, .NET 8 SDK (tested 8.0.412/10.0.403 installed on development PC). From repo root:

```powershell
.\release\Test-Launcher.ps1
.\release\Build-Launcher.ps1 -Development
```

The test script fetches the official pinned upstream archive into ignored launcher/bin and verifies SHA256. Optional -ReadOnlyExistingPlaytest accepts the actual Steam Playtest directory for a read-only compatibility audit; no live writes or game launch. The default fixture tests use fake Steam directories and synthetic DLL content, not game data. EXE output: launcher/bin/publish/JibbersPlaytestModStudio.exe. Run with --probe for a non-GUI read-only startup probe. No .NET runtime install needed for the self-contained EXE, but the real clean-Windows check remains pending.

## What is implemented

- WinForms desktop GUI, Steam library autodetection/browse, app 4397910/build 26701377 verification, Steam URI launch only.
- Explicit stable/beta channels; managed installs check for signed suite updates at launcher startup when game is closed; manual install/update/repair; explicit channel-switch confirmation.
- RSA-3072+ SHA256/PSS detached signature over exact manifest bytes, embedded public key, pinned upstream loader hash, fixed repository/asset names, HTTPS redirect host allowlist, bounded downloads and path/archive validation.
- Staged verified downloads, per-file same-volume atomic replacement, journal-backed transaction recovery and rollback; game process guard and file lock. No full-directory atomic swap, no game binaries distributed, no scripts executed from manifests.
- Uninstall reverses launcher transactions, restores preexisting beta files, retains player config, generated interop, unrelated mods/saves and journal backups. If a file was modified outside the launcher, recovery refuses to overwrite it. Clean loader uninstall can disable unrelated mods that depend on that loader without deleting them.
- First-install player name and baseline pinned public relay config created only when absent. Existing config stays untouched. Player config initialization happens after file commit; a failure is reported and repair can retry. Baseline plugin F7 behavior is unchanged.
- Rollback pauses automatic updates until an explicit successful install/update. Local diagnostics JSON exports build, channel, hashes, presence and OS version; no paths, names, tokens, game logs or secrets.

## Release integrator contract (blocking public release)

1. Review actual third-party loader provenance, dependency licenses/notices and the .NET self-contained distribution obligations. No binary redistribution is authorized by this branch. Official loader is fetched directly from BepInEx build 793, not bundled; see https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html and https://builds.bepinex.dev/projects/bepinex_be. Archive SHA256: 5B63D7D0E92A2448CCD13B738FF95FF1CC1026C6D718555D4DF8E6C824953AC4. Existing license files are not a complete dependency review.
2. Approve/audit the exact baseline profile. The local Playtest installation has three modified Il2CppInterop DLLs (HarmonySupport, Runtime, Common), all other upstream files match except the intentionally preserved doorstop config. Exact candidate hashes in Release.cs. Only a signed manifest with allowBaselineInterop=true permits the full observed profile; no arbitrary mix of mismatched files, and no replacement of these existing DLLs. Provenance and clean-install compatibility are unresolved.
3. Test a genuine authorized clean Steam Playtest build and locally generated interop. Official upstream bootstrap is gated by allowFreshBootstrap=false in the draft until verified. If upstream does not work, prepare a separately audited pinned upstream/patch profile and revise this launcher; do not copy generated interop or game binaries into releases.
4. Generate/hold a release RSA 3072-bit or stronger private key outside repo; put ONLY public SubjectPublicKeyInfo PEM into launcher/ReleasePublicKey.txt. Build without -Development. Placeholder key intentionally disables installs and updates. This branch has no signing or publishing authority.
5. Build the two owned plugins using the compatible local interop per main README; stage just the two DLLs. Prepare unsigned JSON with release/Prepare-Manifest.ps1; review fields against release/manifest.draft.json. Set the two approval flags only after corresponding audits/tests. Sequence increments per channel. Sign the exact UTF-8 manifest bytes with RSA-PSS SHA256 (salt length digest size), output raw binary manifest.sig. No private keys in Git.
6. Release coordinator only: expose manifest.json, manifest.sig, JibbersPlaytestDemoPort.dll and JibbersPlaytestSkybox.dll as updater assets under GitHub release tags stable and beta in this Playtest repo. These assets are machine-consumed; player-facing download is one EXE. No GitHub release has been created by AI A. If a future integrated graphics plugin is folded into the multiplayer assembly, update the manifest/path contract and tests before release.
7. Run signed HTTPS end-to-end update, offline/recovery, GUI usability, real Steam launch, clean VM and two-player tests in coordinated slots. Only after owner signoff publish. No restart of the shared game by launcher agent.

## Evidence (2026-12-06)

- Local fixture harness: 49 PASS with optional read-only live profile audit and the live-game guard exercised while Jibbers was running. Includes wrong Steam build, seven unsafe paths, invalid signature, signed wrong build/channel/path/unpinned loader, zip traversal, archive hash, clean loader installation/uninstall in fixtures, first-install name and preservation, different loader, cancelled download/unapproved host, failure injection/rollback, sequence conflict/replay, rollback pause/resume, modified file preservation and existing settings/other mods preservation.
- Read-only existing Steam install confirmed build 26701377 and exact baseline profile match; without the approval flag it is rejected.
- .NET build: 0 warnings, 0 errors. Single EXE publish succeeded; final size 161,770,632 bytes; --probe exited 0. No real game launch, clean Windows VM, interactive GUI test or actual signed release delivery was performed.
- Test harness signs with ephemeral in-memory RSA; no production key generated or saved.

## Limitations / rollback

No launcher executable self-replacement yet (the single EXE auto-updates the installed suite, not itself). No real download from signed GitHub channel yet, no power-loss/kill-process fault test, no clean VM test, no Authenticode signing. .NET extraction/runtime footprint and full notice review remain. Per-file atomic operations with journal recovery are not an atomic full-suite directory swap; external Steam launch during a narrow file operation cannot be fully excluded. Same active channel sequence checks are not a globally persistent anti-replay log across channel switches/explicit rollbacks. Backups accumulate intentionally; retention/cleanup policy pending. Existing unofficial beta scripts remain usable as a fallback.

Close game, click Rollback to restore previous journal state; auto-updates pause. Click Uninstall to reverse all transactions and restore pre-launcher beta. If recovery reports external modification, do not delete journal; preserve .jibbers-playtest-studio and contact integrator. Existing player settings remain. To revert source after merge, integrator reverts the AI A merge commit; no main changes currently. Do not remove or overwrite the shared Steam install manually.
