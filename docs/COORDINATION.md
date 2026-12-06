# Parallel development contract

Main is the known-good source baseline. All agents start from the same tagged commit. Each agent uses its OWN worktree and branch, not the original demo or playtest scratch directories. Only the release integrator may merge main, install into the shared live game, change the production VPS, tag, or publish releases. No force push, no resetting others' work, no shared game restarts without the owner/integrator coordinating a test slot.

Every agent reads README, ROADMAP and its own handoff, checks git status, documents changed files, runs tests and submits a PR with build evidence, limitations and rollback. Use feature flags and backward-compatible protocol fields. Unknown optional fields must not disconnect old clients. Keep relay JSON frame limits; separate chat/voice traffic from pose and asset traffic. Client identity must be assigned by server; no arbitrary remote commands or URLs, no credentials in repo. No bypass of Steam or official service auth.

Shared integration files: src/multiplayer/PortAdapter.cs, Multiplayer.cs, PlaytestSessionBrowser.cs, relay/room.py, release manifests. Ownership is assigned in each handoff; other agents propose hooks in their own new files and provide a patch request rather than editing shared files. Integrator applies hooks in merge order. Test on local isolated port or synthetic clients; no independent VPS deployment.

PR sequence: launcher skeleton and protocol contracts; text chat/lifecycle; graphics; multiplayer quality; UI; voice prototype (opt-in); release candidate. A single integration agent resolves overlaps and runs real two-player tests. Branches are feature branches, not independent distributions.

Baseline limitations: no native chat bridge yet; no verified proximity voice, all native other-player options, auto-update EXE or clean-machine install. User reported current multiplayer works; not a claim of universal cosmetic compatibility.
