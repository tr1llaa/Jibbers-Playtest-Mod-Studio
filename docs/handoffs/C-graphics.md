# C-graphics — agent handoff

Branch: `feature/graphics`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\C-graphics`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
src/graphics/**

## Assignment
Retain Sky Studio, preset art credits, custom skyboxes, filters, warm lighting and Potato Mode. Consolidate graphics/performance options and add an API for unified hub; keep legacy hotkey until UI merge. No edits in multiplayer/relay. Reversible Unity quality, shadows, post processing, render scale where supported; restore exact settings on disable/scene unload. Benchmark frame times and memory, test scene transitions, UI and conflicts; no shared test install without coordination.

## Acceptance tests
Sky change, return to default, filters, Potato Mode on/off, warm toggle, scene transitions, FPS/frame time comparison, no persistent overrides or player appearance regressions. Report unsupported native effects.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
