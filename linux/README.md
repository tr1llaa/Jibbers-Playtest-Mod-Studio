# Jibbers Playtest Linux / Proton (experimental)
Linux-native Python terminal launcher for Arch x86-64 and compatible distros. Uses the existing Windows plugins under Steam Proton and the Windows v0.3.0 signed beta channel. No chat or voice.

## Requirements
- Authorized Steam Playtest app 4397910, build 26701377; Windows game files via Proton.
- Python 3.11+, OpenSSL, CA certificates, xdg-utils. Run as the normal Steam user, never root.
- An **existing working compatible Windows BepInEx IL2CPP loader**, with interop generated locally under Proton. The signed release does not allow fresh bootstrap; original stock be.793 previously crashed on this Unity build. Do not copy generated interop or game binaries from another PC.

## Steps
1. Steam > Jibbers Playtest > Properties > Compatibility > Force a specific Steam Play compatibility tool.
2. General > Launch Options: add `WINEDLLOVERRIDES="winhttp=n,b" %command%` (preserve other required options). Official BepInEx guidance: https://docs.bepinex.dev/master/articles/advanced/steam_interop.html
3. Confirm the compatible loader starts and generates local interop; close the game.
4. Run `python3 JibbersPlaytestLinux.py` from its download directory. Select 1 to install/update, then 2 to update and play.
5. Load a mountain and test F7/F8. Use option 2 in future for signed automatic plugin updates before normal Steam launch.

Commands: `status`, `update --name "Arch Friend"`, `play`, `rollback`, `recover`, `verify`. Append `--game "/mnt/games/SteamLibrary/steamapps/common/Jibbers Playtest"` for a custom library. Standard native and Flatpak Steam libraries are autodetected. Existing player configuration is kept.

## Safety and limitations
Pinned RSA-3072 PSS signature, SHA256, app/build/channel, bounded HTTPS downloads, exact loader audit, exclusive lock, backups, transaction journal, atomic plugin replacement, rollback and persistent sequence checks. Only the two owned plugin files are updated. No loader or Steam prefix installation, no system changes, no Steam authentication changes. Rollback pauses updates; explicit update resumes. Do not mix Windows and Linux managed updater journals. Close the game completely before updates. A concurrent Steam start cannot be fully excluded.

The launcher itself is not self-updating. This is an experimental existing-install updater, not a fresh installer or native Linux game port. Actual Proton/IL2CPP startup, F7/F8, graphics, mod streaming and multiplayer require a real Arch tester. Synthetic tests do not exercise game runtime.
