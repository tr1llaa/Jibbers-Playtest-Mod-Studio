# B-text-chat — agent handoff

Branch: `feature/text-chat`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\B-text-chat`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
src/multiplayer/PlaytestChat*.cs; relay/chat.py; relay/test_chat.py; relay/room.py (only text/presence integration via minimal additive hooks)

## Assignment
Inspect native ChatLineEvent and qm.Message in authorized local interop; identify actual UI submit and append hooks by logging, don't guess obfuscated methods. Route only community-session chat to our relay; never submit to official services while bridged. Restore original behavior when disconnected. If native hooks unstable use local fallback chat. Separate chat polling/side stream or versioned multiplexing compatible with old snapshot decoder; server derives names/room from live session asset identity, not peer input. Server-generated joined/left events exactly once, room scoped, bounded history, dedup message IDs, rate limits and length caps, rich-text escape, no command execution. Avoid printing chat contents in diagnostics by default.

## Acceptance tests
Two genuine or synthetic clients see messages, join/leave including abrupt disconnect, no cross-room leakage, spam throttling, safe markup, no duplicate events, native text focus/Escape works. Old client still joins and moves. Document exact protocol and hook points.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
