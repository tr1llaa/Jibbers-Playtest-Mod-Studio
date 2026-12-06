# D-multiplayer-quality — agent handoff

Branch: `feature/multiplayer-quality`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\D-multiplayer-quality`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
src/multiplayer/Multiplayer*.cs, PlaytestAppearance.cs, PlaytestMod*.cs, PlaytestStockCloth.cs, PlaytestRemoteGear.cs, PlaytestVisualSettings.cs; tests/quality/**

## Assignment
Preserve v0.2.3 movement and verified fix. Harden snapshot/pose validation and reconnection without changing core relay unilaterally. Test stock/modded clothes, asset lifecycle, missing/failed downloads, default materials, skin/gear sync, skier/boarder, sustained play, FPS. Implement player list/teleport and map selection using existing verified maps; no silent downloads of arbitrary URLs. Audit screenshot native other-player settings: opacity/blocker/away, clothes toggle/distance, cloth sims/substeps/layering, shadows, distance detail, carving, audio, drones, streaming budgets, join wait. Only wire verified semantics; independent renderer cannot simply use native sim sliders. Request shared UI/relay hook changes via integrator.

## Acceptance tests
2-8 players, latency/jitter, reconnect, leave, 10+ minute sessions, stock and different custom outfits, no white fallback, mod budget enforcement, teleport safe ground, map mismatch, frame-time profiling. Document controls actually functional versus pending.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
