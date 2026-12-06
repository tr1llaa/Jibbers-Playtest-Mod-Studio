# G-qa-integration — agent handoff

Branch: `feature/qa-integration`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\G-qa-integration`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
tests/** (except quality), docs/qa/**; integration planning only

## Assignment
Coordinate branch baselines, contract tests, release gates and test slots. Own integration plan; do not merge main or deploy without owner-designated release integrator. Capture v0.2.3 baseline; add synthetic client and clean-machine smoke tests, test 2-8 players, compatibility, chat abuse, voice opt-in, settings, failure/recovery, Windows updater integrity and rollback. Redact logs and keep secrets out. Keep demo project and service separate.

## Acceptance tests
Evidence matrix for every feature, reproducible test steps, PASS/FAIL/NOT TESTED, PR dependency order, risks, rollback steps. Release only after owner signoff and real two-player/clean machine validation.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
