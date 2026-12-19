# ULTRON

**ULTRON** is an offline-first Windows desktop command center for coordinating specialist AI work through a native Godot .NET interface and a C#/.NET core.

> The world is the interface. The orchestration engine is the brain. Local models provide intelligence.

## Current development branch

This branch, `feat/isometric-ai-civilization`, develops the interactive isometric office world while preserving the existing command center. It is a work-in-progress feature branch, not a release candidate.

- Native Godot 4.8 .NET desktop application targeting Windows x64.
- C# / .NET 10 Core for agent profiles, task lifecycle, bounded execution, delegation, event publication and policy checks.
- Godot command center with Overview, World, Agents, Tasks, Models, Activity and Settings pages.
- Procedural modern-office blockout: reception, open work area, meeting room, director nook, archive and lounge.
- Six friendly AI persona placeholders with status indicators synchronized from the Core orchestrator's task snapshot.
- Ambient persona movement is visual decoration only; it is not presented as real task progress.
- Director planning through an injected inference provider; specialist tasks are bounded by policy and routed to Inspector review.
- Optional local llama.cpp OpenAI-compatible server adapter, restricted to loopback HTTP.
- Emergency stop, pause/resume dispatch and cancellation controls.
- Local inference endpoint configuration is distinct from verified server connectivity.

## Repository layout

- `src/Ultron.Core` — engine-independent domain, task orchestration, execution and event contracts.
- `src/Ultron.Desktop` — Godot .NET desktop application, command-center UI and 3D office scene.
- `src/Ultron.Inference.LlamaCpp` — loopback-only llama.cpp server adapter.
- `tests/Ultron.Core.Tests` — Core and inference-adapter unit tests.
- `config` — safe example configuration.
- `docs` — architecture, agent roles, quality gates, decisions and roadmap.
- `ci`, `.circleci`, `.github/workflows` — build and validation scripts.
- `models`, `data`, `workspace` — local runtime directories; user data, model weights and generated databases are not committed.

## Requirements

- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) build and matching export templates for desktop builds.
- Optional: a separately started local llama.cpp server exposing the OpenAI-compatible chat-completions endpoint.

## Build and test

Run Core tests:

```powershell
dotnet test .\tests\Ultron.Core.Tests\Ultron.Core.Tests.csproj
```

Open `src/Ultron.Desktop/project.godot` with the Godot 4.8 .NET editor to run the desktop application from source.

The Windows export script is `ci/build-windows.ps1`. GitHub Actions validation workflows are under `.github/workflows/`.

## Implemented versus not yet verified

**Implemented in source:**
- Agent and task domain models with guarded state transitions.
- Bounded task execution, cancellation, pause/resume and latched emergency stop.
- Director plan parsing and validation against registered specialist IDs and policy limits.
- Specialist delegation followed by Inspector review.
- Process-local event publication with subscriber-failure diagnostics.
- Loopback-only llama.cpp HTTP adapter.
- Native Godot command-center UI and procedural office scene.
- Persona status indicators driven by actual orchestrator task snapshots.

**Not yet proven by a successful end-to-end runtime test on this branch:**
- Windows graphical launch, resize behavior and interactive acceptance of every UI control.
- Godot headless C# build and Windows x64 export for the latest commit.
- Successful connection to a real local llama.cpp server and real GGUF inference.
- Real task-event-driven persona navigation, seating and collaboration; current persona movement remains ambient.
- Theme/persona customization and persistent settings.
- Imported third-party office assets, persistent SQLite task history, durable agent memory, independent specialist model processes, model download/management and autonomous computer control.

Six specialist roles are profiles routed through the configured inference provider; they are not six independent model processes. A configured endpoint does not prove that a model server is running or reachable.

## Safety boundaries

- The llama.cpp adapter accepts loopback HTTP only; it does not start processes or download models.
- Unrestricted shell execution is disabled by default.
- External network access, software installation and destructive file operations require approval under policy.
- Keep credentials, tokens, private datasets and personal data out of Git, prompts, logs and event payloads.
- File operations must remain inside the explicitly approved ULTRON workspace.

## Documentation

- [Agent instructions](AGENTS.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Agent team](docs/AGENT_TEAM.md)
- [Agent Command Center](docs/AGENT_COMMAND_CENTER.md)
- [Isometric world art plan](docs/ISOMETRIC_WORLD_ART_PLAN.md)
- [Asset attribution](ASSET_ATTRIBUTION.md)
- [Quality gates](docs/ULTRON-UI-QUALITY-GATES.md)
- [Roadmap](docs/ROADMAP.md)
- [Current audit](docs/AUDIT-2026-12-11.md)

## License

MIT. See [LICENSE](LICENSE).
