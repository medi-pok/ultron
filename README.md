# ULTRON

**ULTRON** is an offline-first Windows desktop environment for coordinating specialized AI agents inside a living 2D simulation.

> The world is the interface. The orchestration engine is the brain. Local models provide intelligence.

## Product direction

- Native Windows x64 desktop application.
- 2D isometric world built with Godot .NET.
- C# / .NET core for task orchestration and policy enforcement.
- Local inference through llama.cpp and GGUF models.
- SQLite-backed persistent tasks, events and agent memory (planned).
- Balanced autonomy with explicit approval boundaries.
- 14B total-parameter model-library target; not a simultaneous-loaded-parameter target.

## Repository layout

- src/Ultron.Core — engine-independent domain and orchestration logic.
- src/Ultron.Desktop — Godot .NET simulation client.
- tests/Ultron.Core.Tests — unit tests for core invariants.
- config — safe example configuration.
- docs — architecture, decisions and delivery roadmap.
- models — local model storage placeholder; model weights are excluded from Git.
- workspace — local user project workspace placeholder.
- .circleci — alternate CI configuration for Core validation.

## Quick start

Prerequisites:
- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) build.

Run core tests:

    dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj

Open src/Ultron.Desktop/project.godot with the Godot 4.8 .NET editor to inspect the initial world scene.

## Continuous integration

GitHub Actions is configured in .github/workflows/core-ci.yml. The recorded runs on 2026-12-11 failed before a runner was assigned (GitHub reported runner_id 0 and no executed steps); this does not establish a source compilation failure.

A CircleCI alternative is now prepared in .circleci/config.yml. To activate it, the repository owner must connect/enable this GitHub repository in CircleCI. The first CircleCI run will provide the first independent restore/build/test result. Until then, CI is not verified.

## Current status

This is the **project foundation**, not a finished product. The repository currently contains domain types, task lifecycle rules, an in-memory coordinator, a provider-neutral inference interface, a first Godot world-rendering prototype, example configuration, tests and CI configuration.

The visible characters are placeholders and their movement is currently decorative. They are not yet connected to real tasks or inference. Real GGUF inference, SQLite persistence, tool execution, approval UI, task-driven navigation, installer and full Windows acceptance testing remain planned.

See [Architecture](docs/ARCHITECTURE.md) and [Roadmap](docs/ROADMAP.md).

## Safety and privacy

- Model weights and local user data are not committed.
- Unrestricted shell execution is disabled by default.
- External network, software installation and destructive file operations require approval by default.
- Do not put API keys, credentials or private datasets in this repository.

## License

MIT. See [LICENSE](LICENSE).

## Project knowledge and AI contributors

- [AI coding-agent instructions](AGENTS.md)
- [Current project status](docs/ULTRON_STATUS.md)
- [Engineering knowledge workflow (Graphify + Markdown)](docs/ENGINEERING_KNOWLEDGE.md)
