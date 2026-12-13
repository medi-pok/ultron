# ULTRON

**ULTRON** is an offline-first Windows desktop environment for coordinating specialized AI agents inside a living 2D simulation.

> The world is the interface. The orchestration engine is the brain. Local models provide intelligence.

## Product direction

- Native Windows x64 desktop application.
- 2D isometric world built with Godot .NET.
- C# / .NET 10 core for task orchestration, event publication and policy enforcement.
- Local inference target: llama.cpp with GGUF models. End-to-end model execution is not yet verified on this branch.
- SQLite-backed tasks, events and agent memory are planned.
- Bounded autonomy with explicit approval boundaries.
- 14B total-parameter model-library target; this is not a simultaneous-loaded-parameter target.

## Repository layout

- `src/Ultron.Core` — engine-independent domain, task lifecycle, orchestration and process-local events.
- `src/Ultron.Desktop` — Godot .NET simulation client.
- `tests/Ultron.Core.Tests` — Core unit tests.
- `config` — safe example configuration.
- `docs` — architecture, audit, decisions, agent workflow and delivery roadmap.
- `models` — local model storage placeholder; model weights are excluded from Git.
- `workspace` — local user project workspace placeholder.
- `.circleci` and `.github/workflows` — CI configurations.

## Quick start

Prerequisites:

- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) build.

Run Core tests:

    dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj

Open `src/Ultron.Desktop/project.godot` with the Godot 4.8 .NET editor to inspect the current visual prototype.

## Current verified state — 2026-12-13

The latest Core implementation commit is d58eb34fc9217c01c448f2633eb793193514d4ba on branch feature/agent-team-kaggle; subsequent commits synchronize documentation. [PR #2](https://github.com/medi-pok/ultron/pull/2) remains open, Ready for Review, and unmerged.

- **Implemented:** Core agent/task domain, lifecycle orchestration, version-1 event envelope, process-local publisher, serialized mutation/event publication, subscriber isolation, bounded failure diagnostics, event payload validation and backward-compatible parameterless orchestrator construction.
- **Tested:** CircleCI core-tests passed for the latest PR #2 head (job #317). This is a Core test result, not Windows desktop validation.
- **Review:** All eight inline Graphify review threads have been resolved with code changes and regression tests. A fresh Graphify re-review is pending.
- **Not yet connected:** The Godot scene still renders six decorative agents; it is not subscribed to Core events and does not display real task execution.
- **Not implemented/verified:** SQLite persistence, real worker processes, tool adapters, approval UI, a Kaggle adapter/session, real GGUF inference on Windows, installer and Windows graphical acceptance.

A separate open draft [PR #1](https://github.com/medi-pok/ultron/pull/1) on branch `circleci-project-setup` contains additional Core/inference work. It is not merged into this branch; do not assume its files are present here. Its CircleCI Core and desktop-smoke checks passed on that PR's own head, which does not prove Windows GUI behavior or end-to-end local inference.

## Agent and Kaggle status

The 12 roles in [AGENT_TEAM.md](docs/AGENT_TEAM.md) are documented work roles, not 12 running autonomous processes. No independent worker runtime is connected. The Kaggle Operator in [KAGGLE_OPERATOR.md](docs/KAGGLE_OPERATOR.md) is a design only; no Kaggle session has been started.

The [Agent Command Center](docs/AGENT_COMMAND_CENTER.md) is specified, but a live feed and synchronized world view are not yet implemented.

## Continuous integration

- CircleCI core-tests succeeded for PR #2 head d58eb34 (job #317).
- GitHub Actions core-tests failed for the same head before runner allocation (runner_id 0, empty runner name and no steps). This is not evidence of a source test failure; the exact runner-side cause remains unknown.
- Graphify's fresh review is pending; the eight existing inline review threads are resolved.
- No result above is a Windows interactive GUI test.

## Safety and privacy

- Model weights and local user data are not committed.
- Unrestricted shell execution is disabled by default.
- External network access, software installation, destructive file operations and unapproved capabilities require explicit user approval.
- Keep credentials, tokens, private datasets and sensitive local data out of Git, prompts, logs and event payloads.
- All file operations must remain inside the explicitly approved ULTRON workspace.

## Documentation

- [Agent instructions](AGENTS.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Roadmap](docs/ROADMAP.md)
- [Agent team](docs/AGENT_TEAM.md)
- [Agent Command Center](docs/AGENT_COMMAND_CENTER.md)
- [Kaggle Operator](docs/KAGGLE_OPERATOR.md)
- [Audit and current blockers](docs/AUDIT-2026-12-11.md)

## License

MIT. See [LICENSE](LICENSE).
