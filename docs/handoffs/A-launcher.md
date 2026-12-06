# A-launcher — agent handoff

Branch: `feature/launcher`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\A-launcher`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
launcher/; release/ (installer, update manifest, packaging)

## Assignment
Build single Windows self-contained EXE with GUI, install/launch/repair/update/uninstall. Detect Steam libraries and app 4397910, require compatible build, fetch pinned upstream loader with hashes/complete notices; generate interop locally. Never bundle game data. Use staged downloads, manifest signature validation with embedded public key, atomic replace/rollback; refuse updates while game runs, preserve names and settings. Separate stable/beta release channels and repo. No auto-update arbitrary URLs or scripts. Expose version/status and diagnostic export. Only integrator holds signing/release authority.

## Acceptance tests
Clean Windows installation, existing compatible BepInEx, wrong build rejection, offline/failed update, malicious manifest/path, rollback, uninstall preservation, game launch. Deliver source + reproducible build + draft manifest, no publishing.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
