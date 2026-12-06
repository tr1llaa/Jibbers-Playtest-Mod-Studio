# Jibbers Playtest Mod Studio

Unofficial community mod tools for **Jibbers Playtest**, separate from the demo Jibbers Mod Studio. Requires an authorized Steam Playtest installation; launch the game through Steam normally. No game binaries, generated interop, downloaded mods, account data or server secrets are included.

## Current baseline
- Multiplayer v0.2.3: independent riders, session browser (F7), mod.io outfit manifest and cosmetic streaming, network recovery, nameplates and visual settings. User confirmed the latest multiplayer fix works.
- Graphics: existing Playtest Sky Studio, skybox gallery, visual filters and Potato Mode, retained as a separate plugin for now.
- Relay: Python 3.11+ source, deployed separately from the demo. The beta is open; display names are not authenticated.
- This is a source baseline, **not an EXE release**. The one-click auto-updating launcher is the next release gate.

## Build
On Windows, with .NET 6 SDK and the compatible locally generated BepInEx interop for Steam app 4397910/build 26701377:
```powershell
dotnet build src/multiplayer/DemoPort.csproj -c Release "/p:BepInExPath=$env:JIBBERS_BEPINEX_PATH"
dotnet build src/graphics/PlaytestSkybox.csproj -c Release "/p:BepInExPath=$env:JIBBERS_BEPINEX_PATH"
cd relay
py -m unittest discover -p "test_*.py" -q
```
Set JIBBERS_BEPINEX_PATH to your own compatible Playtest BepInEx directory first. Deploy only the two owned plugin DLLs to an approved test installation, not copied interop dependencies. Existing beta users can use their existing compatible loader until the installer is ready.

Read [roadmap](docs/ROADMAP.md), [agent coordination](docs/COORDINATION.md), and the individual handoffs before editing. No affiliation with Jibbers, Valve or mod.io. Respect playtest rules and third-party mod permissions. Sky art credits: src/graphics/SkyPresets/CREDITS.md. Third-party notices in licenses are retained; complete release dependency/license review is required before binary distribution.
