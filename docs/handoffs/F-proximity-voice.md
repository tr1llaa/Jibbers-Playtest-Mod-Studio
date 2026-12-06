# F-proximity-voice — agent handoff

Branch: `feature/proximity-voice`
Workspace: `E:\Jibbers-Launcher\playtest-agent-worktrees\F-proximity-voice`

Read README.md, docs/ROADMAP.md and docs/COORDINATION.md first. Run git status and confirm the branch. Never work in the demo or original development directories. Use your own worktree; do not merge main, publish releases, alter VPS or restart the shared game without coordinating with the integrator.

## Owned files
src/voice/**; relay/voice/**; docs/voice/**

## Assignment
Research maintained Windows-compatible voice stack (Opus/WebRTC options), license, NAT/VPS needs, IL2CPP integration. Start local prototype with separate transport and service; no use of official chat credentials. Opt-in mic permission, push-to-talk default, per-player mute/deafen, proximity attenuation from authorized room positions, configurable distance/volume, no recordings or transcription by default. Server-bound room identity, no cross-room audio, bounded bitrates and packet size, abuse controls; no production VPS changes or public deploy. Coordinate identity contract with B/G.

## Acceptance tests
Two clients audible nearby and fade with distance, mute/deafen, PTT, device change, disconnect cleanup, no recording, room isolation, latency and bandwidth report. Provide fallback/off switch and cost/dependency/license analysis.

## Delivery
Commit only your scoped changes, push your feature branch, open a PR against main (or provide commit/patch if PR permissions unavailable). Include build/test output, changed-file list, dependencies/interface requests, blockers, known limitations, and rollback. No claim of completion for untested behavior. Avoid secrets, game assets, private logs and generated interop in commits. Maintain backward compatibility with v0.2.3 until a coordinated release.
