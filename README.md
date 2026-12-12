# ULTRON

**ULTRON** is an offline-first Windows desktop environment for coordinating specialized AI agents inside a living 2D simulation.

> The world is the interface. The orchestration engine is the brain. Local models provide intelligence.

## Product direction

- Native Windows x64 desktop application.
- 2D simulation built with Godot .NET.
- C# / .NET core for task orchestration and policy contracts.
- Local inference through llama.cpp and GGUF models.
- SQLite-backed persistent tasks, events and agent memory (planned).
- Balanced autonomy with explicit approval boundaries.
- 14B total-parameter model-library target; not a simultaneous-loaded-parameter target.

## Repository layout

- src/Ultron.Core — engine-independent domain and orchestration logic.
- src/Ultron.Desktop — Godot .NET simulation client.
- src/Ultron.Inference.LlamaCpp — loopback-only llama.cpp HTTP adapter.
- tests/Ultron.Core.Tests — Core and inference-adapter tests.
- docs — architecture, decisions, local inference setup and roadmap.
- models — local model storage placeholder; model weights are excluded from Git.
- workspace — local user project workspace placeholder.
- .circleci — CI configuration.

## Quick start

Prerequisites:
- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) build.

Run automated tests:

    dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj

Open src/Ultron.Desktop/project.godot with the Godot 4.8 .NET editor to inspect the desktop world.

To enable local Researcher inference, start a trusted llama.cpp server on 127.0.0.1 and set ULTRON_LLAMACPP_URL and ULTRON_LLAMACPP_MODEL before launching ULTRON. See [Local Inference Setup](docs/LOCAL-INFERENCE.md).

## Current status

Implemented:
- Core task lifecycle and bounded role-based task execution.
- Task lifecycle event notifications.
- Six Core-backed agent profiles in the Godot control room.
- Task board, agent inspector, live activity feed and task cancellation.
- Provider-neutral inference contract and a llama.cpp adapter for local OpenAI-compatible chat completions.
- Loopback-only endpoint validation, cancellation support and adapter tests.
- Historical CircleCI Windows Server 2022 pipeline #62 passed: full solution restore/build, 24/24 Core tests, Godot 4.8 .NET editor import/build and headless scene startup. This is a recorded past result, not a claim that the current commit has passed Windows validation.

Still planned or requiring validation:
- Re-run full Windows validation on the current development commit. The ChatGPT execution container cannot provide a Windows host or KVM; GitHub hosted Windows runs are manual to avoid unexpected private-repository charges, CircleCI Windows capacity is currently unavailable due credits, and GitLab SaaS Windows is gated by account identity verification.
- Run a real GGUF model end-to-end on the Windows desktop.
- Model catalog, metadata/quantization inspection and resource-aware loading.
- SQLite persistence and migrations.
- Permission-enforcing workspace tools and a complete approval queue.
- Pathfinding, collision avoidance and building occupancy.
- Windows graphical rendering acceptance testing and release packaging.

This is an active engineering project, not a finished product. A Windows headless smoke test verifies startup, not visible GUI rendering; Windows GUI acceptance testing remains outstanding.

See [Architecture](docs/ARCHITECTURE.md), [Roadmap](docs/ROADMAP.md) and [Local Inference Setup](docs/LOCAL-INFERENCE.md).

## Safety and privacy

- Model weights and local user data are not committed.
- The first inference adapter only accepts loopback HTTP; do not expose llama.cpp to a network.
- ULTRON does not launch arbitrary processes or download models.
- Unrestricted shell execution is disabled by default.
- External network, software installation and destructive file operations require approval by default.
- Do not put API keys, credentials or private datasets in this repository.

## License

MIT. See [LICENSE](LICENSE).
