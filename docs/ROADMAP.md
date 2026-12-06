# Playtest Mod Studio roadmap

Goal: a single Windows EXE to install, launch and update a separate Playtest mod suite, with one in-game hub, native-style multiplayer, graphics/performance controls and optional voice.

## P0 — known-good baseline
Preserve v0.2.3 networking, cosmetic manifests, rendering and working skybox/Potato Mode. Separate repo, releases and VPS service from demo. Freeze compatible app/build; capture baseline metrics and two-player test evidence.

## P1 — parallel implementation
A Release & launcher: self-contained Windows EXE, Steam library autodetection, compatible loader bootstrap, verified signed/pinned update manifest, staged atomic updates, rollback, explicit channel, repair/uninstall, no game redistribution. Launch normally via Steam.
B Text chat & presence: native chat input and display adapter, room-scoped messages, server-generated join/leave lines, bounded history and spam controls, safe fallback panel. Preserve native chat when not connected.
C Graphics & performance: combine Sky Studio, filters, warm lighting and Potato Mode into suite; safe presets, reversible overrides, measured frame times, no effect on other players.
D Multiplayer quality: reliability, reconnect, stock/custom outfits and accessories, missing-mod status and safe budgets, player list, map room switching and safe teleport. Native settings audit: opacity, blocker/away opacity, clothes/distance/layering, shadow/detail, carve, audio, drones, streaming and join wait. Implement only real controls; mark unsupported ones.
E Unified in-game menu: discoverable F7 hub, sessions/players/chat/graphics/performance/settings/diagnostics, keyboard/mouse/controller focus, consistent responsive UI. Own navigation, not underlying implementations.
F Proximity voice: explicit opt-in, push-to-talk default, mute/deafen, spatial attenuation and privacy controls. Separate voice channel/service, Opus/WebRTC or other maintained stack after comparison, bandwidth/capacity limits and no recordings by default. Prototype locally; no production deployment until integration tests.
G QA and integration: test fixtures, versioned contracts, merge order, clean-machine install/rollback, 2-8 players, movement, stock/missing cosmetics, chat/spam/leave, graphics, voice, logs redaction; owner signoff before release.

## P2 — integrate and beta
Merge independently tested PRs behind flags. Produce one EXE, no separate player-facing ZIP. Stable and beta channels distinct; existing demo updater untouched. Release manifest integrity, game build check, offline/failed update handling, rollback, uninstall preserves saves and unrelated mods. Two genuine testers and a clean Windows VM/machine verify before release.

## P3 — hardening
Long sessions under latency/jitter, 8 players, bandwidth and memory budgets, native controls parity where possible, accessibility, moderation and reporting, automated smoke checks, operational docs, compatibility matrix and support diagnostics.
