# Playtest v0.3.0 beta - existing installations only

Owner-approved community beta. Steam app 4397910, build 26701377, Windows x64. Requires authorized Steam Playtest and an already working compatible beta mod loader with locally generated interop. No game files, generated interop, loader binaries, downloaded mods, accounts or server secrets are shipped. Demo project and production relay are unchanged.

## Included
- Unified purple demo-style F7 hub: Sessions, Players, Graphics, Performance, Settings, Diagnostics; scrolling, rounded cards, original studio artwork.
- F8 Visual Studio and exclusive F7/F8 ownership. Sky presets, filters, performance modes and benchmarking.
- Baseline community multiplayer and quality improvements; preserves existing player config, other mods and saves.
- Signed single-EXE launcher; first adoption requires Install / update / repair on the beta channel. Later launches check for signed suite updates while game is closed. The launcher EXE itself does not self-update.
- Text chat and proximity voice are excluded. No chat plugin type or relay chat handler is compiled/shipped.

## Loader decision
The three modified Il2CppInterop files recognized by the existing-loader allowlist exactly match all three entries in the previously distributed v0.2.2 beta archive and the retained coherent Unity 6.3 loader repair candidate. The repair notes document rolling back mixed Cpp2IL/AsmResolver dependencies and disabling Unity log forwarding. The old upstream build had crashed; a current source checkout (d4535df0840963916a6bd2df2d935453e035b9eb) does not reproduce these exact binaries. Therefore the release allows preservation of the exact known working existing profile only; it does not distribute it, claim reproducible loader provenance, or allow fresh bootstrap. A clean install requires separate upstream loader compatibility and provenance work. Upstream BepInEx 793 archive is pinned and used for read-only compatibility verification.

## Evidence
The owner accepted the integrated in-game design on bfbbb2a with chat disabled. The release branch removes the chat component and relay code, retains protocol version 1, changes display version to 0.3.0, builds both plugins (17 existing multiplayer warnings; no errors; graphics no warnings/errors). Launcher 48 fixture checks pass (running-game guard skipped on this run; existing exact profile read-only audit passes), 34 relay tests, 6 integration fixtures, 12 graphics, 32 multiplayer quality, 109 UI/layout/ownership/resource tests pass. Signed release EXE accepts exact manifest and plugins, rejects modified manifest. Genuine clean-machine installation, two-player/8-player soak, real Steam runtime with exact final binary and real update application are not yet verified. Not a stable/general-availability release.

## Trust and distribution
RSA-3072/PSS SHA256 manifest, beta sequence 1. Public key in launcher/ReleasePublicKey.txt. Per-user Windows DPAPI encrypted private key under LocalAppData/JibbersPlaytestReleaseSigning, owner/SYSTEM ACL; never commit, upload or reveal private key. Future releases must keep the same trust root; loss of the Windows user profile/key requires a new trusted launcher. Back up securely using an owner-controlled key recovery plan. The EXE is not Authenticode signed. Runtime pinned to .NET 8.0.33; runtime/desktop notices and licenses embedded in launcher, separate notices asset provided. Other notices and sky credits are in source.

Publishing: build release with signing trust root; Prepare-Manifest.ps1, review exact hashes, approve existing profile only (allowFreshBootstrap=false), sign with release/Sign-Release.py, verify via launcher --verify-bundle <asset-directory> beta, publish complete assets as beta release, verify via --verify-channel beta. Increment sequence per update, preserve public key; never clobber currently available release with incomplete uploads. Source commit/tag should match shipped build. Rollback button restores managed prior suite and pauses updates; close game first. Do not change Steam authentication or touch demo.
