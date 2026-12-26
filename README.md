# ULTRON

**ULTRON** is an offline-first Windows desktop command center for coordinating six specialist AI roles through a truthful, event-driven workspace. The long-term product combines a native desktop interface, local inference, bounded agent collaboration, durable memory and an interactive 3D office.

> The orchestration engine is the source of truth. Models reason over supplied context. The interface shows only work supported by real events.

## Current development status

The active implementation is the **Godot 4.8 .NET (Mono) desktop application** on `fix/desktop-persistent-orchestration`. Unity migration is deferred; the existing Unity project shell and migration documents are retained as exploratory work, not as the active runtime target.

- The desktop, Core and llama.cpp adapter currently target **.NET 10**.
- Domain and Application contracts target **.NET Standard 2.1 / C# 9**.
- The latest verified Godot/Windows validation run is [51158356870](https://github.com/medi-pok/ultron/actions/runs/51158356870); Core CI is [51158356713](https://github.com/medi-pok/ultron/actions/runs/51158356713). Both passed on commit `69a8f527`; subsequent changes require fresh CI.
- Windows graphical acceptance and real GGUF inference on the user's PC remain unverified.

See [the implementation plan](docs/IMPLEMENTATION_PLAN_2026-12-22.md) for active sequencing and acceptance gates.

## Product vision

ULTRON has six runtime specialist roles:

| Role | Responsibility |
|---|---|
| Director | Plans goals, decomposes work and coordinates specialists. |
| Researcher | Evaluates supplied sources and technical evidence. |
| Engineer | Designs and implements approved technical changes. |
| Analyst | Evaluates data, trade-offs and measurable outcomes. |
| Inspector | Independently reviews results, tests and risks. |
| Archivist | Maintains traceable documentation and durable knowledge. |

The next intelligence milestone is a **Luna-level product target**, not a claim about current capability. It means measurable improvements in reasoning, planning, memory, retrieval with provenance, bounded collaboration, self-audit and recovery. The intended control loop is:

`observe → reason → plan → request permission → execute → verify → reflect`

Every action and progress claim must be backed by a real execution event, log or test result. ULTRON must not fabricate browsing, file access, tool use, agent activity or successful outcomes.

The intended desktop sections are Overview, World, Agents, Tasks, Models, Activity and Settings. The office should be a comfortable, human-scale contemporary workspace rather than a cyberpunk or spaceship environment. Persona movement and animation must be driven by real task state, not decorative timers.

## Current repository layout

- `src/Ultron.Domain` — portable task and agent domain contracts.
- `src/Ultron.Application` — portable orchestration, authorization and use-case contracts.
- `src/Ultron.Infrastructure` — SQLite infrastructure adapters; runtime composition remains unverified.
- `src/Ultron.Core` — existing .NET 10 engine-independent agent, task, execution, policy and event contracts.
- `src/Ultron.Inference.LlamaCpp` — local llama.cpp OpenAI-compatible HTTP adapter.
- `src/Ultron.Desktop` — existing Godot .NET desktop UI and isometric office prototype.
- `Unity/ULTRON.Unity` — deferred Unity 6.7 exploration shell; not the active desktop runtime.
- `tests/Ultron.Core.Tests` — Core and inference-adapter unit tests.
- `config` — example configuration template (not currently loaded by the desktop application).
- `docs` — architecture, migration, compatibility, quality gates and roadmap.
- `ci`, `.circleci`, `.github/workflows` — build and validation automation.
- `models`, `data`, `workspace` — local runtime directories; model weights, databases and user data are not committed.

## Requirements for the existing Godot application

- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) editor and matching export templates.
- Optional: a separately started local llama.cpp server exposing an OpenAI-compatible chat-completions endpoint.

**These are requirements for the current Godot project, not for a Unity build.** The Unity migration requires a verified Unity-compatible portable Core before any .NET 10 assemblies can be consumed by Unity.

## Build and test the existing Core

Run the Core test suite from the repository root:

```powershell
dotnet test .\tests\Ultron.Core.Tests\Ultron.Core.Tests.csproj
```

Open `src/Ultron.Desktop/project.godot` with Godot 4.8 .NET to run the current desktop prototype. The Windows export script is `ci/build-windows.ps1`. CI workflows are under `.github/workflows/`.

## Implemented in source

- Agent role profiles and task domain models.
- Explicit task lifecycle transitions.
- Bounded in-process task execution with pause, cancellation and latched emergency stop.
- Director planning through an injected provider, constrained JSON parsing and registered-specialist validation.
- Bounded specialist delegation followed by Inspector review.
- Provider-neutral inference contracts.
- A llama.cpp HTTP adapter whose default-owned client is configured for loopback-only HTTP with redirects disabled; it does not start processes or download models. The public injected-`HttpClient` seam is trusted and can weaken that boundary.
- A process-local Core event publisher with subscriber-failure diagnostics and task lifecycle events.
- A Godot command-center prototype and procedural office blockout.

These are source-level statements. They do not imply every feature has been validated in an end-to-end Windows runtime.

## Not yet implemented or not yet verified

- Unity 6.7 Editor compilation, Windows player build/launch and runtime composition (Unity migration is deferred; the shell is not an active release target).
- Durable event replay, schema-versioned migrations, persistent agent memory and retrieval with provenance. The existing Godot runtime does persist task snapshots and corresponding task audit events transactionally in SQLite; this is not yet a complete replayable event store.
- Production tool adapters with capability-based allowlists, approval records and enforced workspace boundaries.
- Independent worker processes, authenticated cross-process event transport and durable event replay.
- Real task-event-driven persona navigation and collaboration in the desktop world.
- A successful end-to-end connection to a real local llama.cpp server and GGUF model on Windows.
- Windows graphical acceptance, reproducible packaged player, installer and uninstaller.
- Measured model routing, resource scheduling, benchmarks and recovery evaluations.

The six roles currently share the configured inference-provider architecture; they are not six independent model processes. A configured endpoint does not prove that a server is running or reachable. Ambient character movement in the current Godot prototype is decorative and must not be interpreted as task progress.

## Safety and trust boundaries

- The desktop accepts loopback HTTP only. The adapter's default-owned client disables redirects; its public injected-`HttpClient` constructor is a trusted seam and can weaken the boundary, so do not inject untrusted clients.
- The adapter does not launch processes, download models or contact remote hosts.
- Unrestricted shell execution is disabled by default.
- External network access, software installation and destructive file operations require approval under the intended policy.
- File operations must remain inside an explicitly approved ULTRON workspace.
- Keep credentials, tokens, private datasets and personal data out of Git, prompts, logs and event payloads.
- A documented role or planned feature is not a running worker. Report only actions supported by evidence.

## Documentation

- [Agent instructions](AGENTS.md)
- [Architecture](docs/ARCHITECTURE.md)
- [Agent team](docs/AGENT_TEAM.md)
- [Agent Command Center](docs/AGENT_COMMAND_CENTER.md)
- [Unity migration plan](docs/UNITY_MIGRATION_PLAN.md)
- [Unity compatibility audit](docs/UNITY_COMPATIBILITY_AUDIT.md)
- [Repository audit — 2026-12-20](docs/REPOSITORY_AUDIT_2026-12-20.md)
- [Unity migration decision (ADR 0002)](docs/DECISIONS/0002-unity-6-migration.md)
- [Isometric world art plan](docs/ISOMETRIC_WORLD_ART_PLAN.md)
- [Asset attribution](ASSET_ATTRIBUTION.md)
- [UI quality gates](docs/ULTRON-UI-QUALITY-GATES.md)
- [Roadmap](docs/ROADMAP.md)
- [Historical audit](docs/AUDIT-2026-12-11.md)

## License

MIT. See [LICENSE](LICENSE).
