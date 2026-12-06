# E-unified-menu — agent handoff

Branch: `feature/unified-menu`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\E-unified-menu`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
src/multiplayer/PlaytestSessionBrowser.cs; src/multiplayer/PlaytestHub*.cs; docs/ui/**

## Assignment
Build cohesive F7 Playtest hub with Sessions, Players, Chat, Graphics, Performance, Settings and Diagnostics. Work against interface stubs/mock data until other branches merge; don't copy or reimplement their underlying networking or graphics. Preserve native game input and hotkeys, keyboard/controller/mouse focus, safe UI lifecycle, resolution scaling, scroll and status. Native chat overlay should remain independent from hub; coordinate B. Request a minimal graphics bridge from C; do not edit graphics project.

## Acceptance tests
At 720p, 1080p, ultrawide: readable, no clipped controls, no input stuck, consistent back/close, settings save, join/leave, disconnected state and errors. Provide screenshots and interface contract; no fake operational buttons.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
