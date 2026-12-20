# ULTRON Architecture

## Product goal

ULTRON is an offline-first Windows desktop command center for six specialist AI roles. Its long-term target is a truthful operational interface, local inference, bounded collaboration, durable memory and a 3D office. The orchestration layer—not the simulation or language model—is the source of truth.

The current migration branch, `rewrite/unity-6-migration`, contains a Unity 6.7 project shell pinned to Editor `6000.7.1f1` and portable Domain/Application assemblies. The committed production desktop remains Godot 4.8 .NET. Unity Editor compilation, player build and runtime composition are not yet verified.

## Architectural boundaries

- **Portable Domain:** agent/task models and lifecycle rules, targeting `netstandard2.1` / C# 9 with no Unity or Godot dependency.
- **Portable Application:** orchestration, authorization and use-case contracts, targeting `netstandard2.1` / C# 9 and referencing Domain.
- **Infrastructure:** SQLite event-journal adapter and provider packages, separated from Domain/Application. Runtime composition and atomic task/event persistence are not verified.
- **Desktop:** current Godot 4.8 .NET application; future Unity 6.7 UI, rendering, input, navigation and operator controls.
- **Inference adapter:** llama.cpp HTTP adapter behind `IInferenceProvider`. The desktop validates loopback HTTP endpoints; the adapter's default-owned client disables redirects. Its public injected-`HttpClient` constructor is a trusted seam and can weaken that boundary, so do not inject untrusted clients.
- **Storage adapter (planned):** SQLite persistence, event history, approvals, settings, artifact metadata and memory retrieval.
- **Tool adapters (planned):** registered capabilities with capability-based allowlists, workspace scope, risk tiers and approval checks.
- **Host/installer (planned):** Windows packaging, first-run setup, diagnostics and updates.

Keep dependencies pointed inward. Core must not depend on an engine, storage implementation, model runtime or UI types.

## Runtime roles and engineering roles

The application defines six runtime specialist roles: Director, Researcher, Engineer, Analyst, Inspector and Archivist. The 12 engineering/workforce roles in [AGENT_TEAM.md](AGENT_TEAM.md) describe project responsibilities; they are not 12 runtime agents or active processes.

The six runtime profiles currently share the configured inference-provider architecture. They are not six independent model processes.

## Model and hardware policy

The product target is a 14B total-parameter model library, not a requirement to load 14B parameters simultaneously. Model files and user data remain outside the application install directory and Git.

The example configuration file documents conservative targets for an 8 GB VRAM GPU: one active model, one concurrent inference request and bounded system/GPU memory. It is a template and is not loaded by the current desktop; actual runtime limits come from `AutonomyPolicy` defaults (currently up to two active tasks). These are not measured performance claims. Benchmark actual model, context/KV cache, RAM, VRAM, CPU/GPU offload and queue depth before changing concurrency.

## Bounded autonomy and security

Current Core source supports bounded in-process task execution, planning/delegation, pause, cancellation and a latched emergency stop. It does **not** contain production file/network/shell tool adapters.

For future tools:
- Require explicit capability registration and per-agent allowlists.
- Validate all paths and enforce the operator-approved workspace.
- Require approval by default for external network access, software installation, destructive file operations and capabilities not explicitly allowlisted.
- Log actor, task, capability, scope, approval and outcome without logging secrets.
- Support cancellation and distinguish requested actions from verified completion.
- Keep unrestricted shell execution disabled.

A model-generated plan is untrusted input. It cannot grant its own permissions or create new capabilities.

## Truthful operational state

- **Working** means a real executor/inference request is active.
- **Waiting** means a recorded dependency or resource wait exists.
- **Needs approval** means a concrete approval decision is pending.
- **Idle** means no active task is assigned.
- **Unknown/Offline** is used when no trustworthy worker status exists.
- **Success** is recorded only after an executor returns a result.

Decorative movement, sample data and role definitions must never be presented as real work. The current Godot personas move ambiently; their status indicators are updated from the current in-memory orchestrator snapshot. They do not yet navigate between stations based on tasks.

## Event architecture — current implementation

Core contains:
- A version-1 `UltronEvent` envelope with event ID, UTC timestamp, event type, source, summary and optional agent/task/status fields.
- Four event types: agent registered, task submitted, task assigned and task status changed.
- `IUltronEventPublisher` and process-local `InMemoryUltronEventPublisher`.
- Task lifecycle publication after successful orchestrator mutations.
- Subscriber isolation, serialized mutation/publication, bounded subscriber/publisher failure diagnostics and event-type payload validation.

The current publisher is synchronous and process-local. It is not a durable queue, event store, message broker or cross-process transport. The current Godot UI is **not subscribed to this publisher**: it listens to the legacy `TaskChanged` callback and reads orchestrator snapshots. Its activity list is an in-memory UI feed, not a durable event history.

## Persistence and memory

SQLite, schema migrations, backup/restore, durable task/event history and long-term memory are planned, not implemented. Model weights and user artifacts are stored separately from the database. Memory must have provenance, confidence, retention/deletion controls and must never store credentials or secrets.

## Intelligence target

“Luna-level intelligence” is a product aspiration, not a claim of current capability. The intended model-independent cognitive loop is:

`observe → reason → plan → request permission → execute → verify → reflect`

It should be evaluated through task completion, provenance/groundedness, tool-policy compliance, recovery, latency and memory precision/recall. No claim of AGI or guaranteed autonomy is implied.

## Current implementation and validation

**Implemented in source:**
- Agent profiles, task lifecycle and in-memory orchestrator.
- Provider-neutral inference interface.
- Bounded execution and operator pause/emergency-stop controls.
- Director plan parsing/validation, bounded specialist delegation and Inspector review.
- Loopback-only llama.cpp adapter source.
- Version-1 process-local event publisher.
- Godot command-center UI and procedural isometric office prototype.

**Test evidence:** GitHub Actions Core CI run [50614004880](https://github.com/medi-pok/ultron/actions/runs/50614004880) passed 55 Core tests and 25 portable Domain/Application/Infrastructure tests, with zero failures or skips. Unity Portable Integration run [50614004777](https://github.com/medi-pok/ultron/actions/runs/50614004777) passed assembly build/staging and bootstrap-reference checks. Unity Windows Player preflight [50614004850](https://github.com/medi-pok/ultron/actions/runs/50614004850) passed, but the license-gated player build and upload were skipped because `UNITY_LICENSE` was not configured.

**Not implemented or not verified:** Unity project/compile/player, SQLite, durable memory, tool execution, independent workers, cross-process events, task-driven persona navigation, real GGUF inference on Windows, Windows GUI acceptance, installer/uninstaller.

## Unity migration constraints

Core and the llama.cpp adapter still target `net10.0`; do not import those assemblies into Unity. Domain and Application have been ported to `netstandard2.1` / C# 9 and are staged by CI, but a real compile inside the exact pinned Unity Mono editor remains mandatory before treating compatibility as closed.

See [UNITY_MIGRATION_PLAN.md](UNITY_MIGRATION_PLAN.md) and [UNITY_COMPATIBILITY_AUDIT.md](UNITY_COMPATIBILITY_AUDIT.md).

## Existing Godot build prerequisites

- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) editor and matching export templates.

Run Core tests:

```powershell
dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj
```


## Migration follow-up — 2026-12-20

- Domain/Application/Infrastructure are registered in the solution with dependency direction Domain → Application → Infrastructure; Core references Domain for compatibility delegation.
- Core's legacy `WorkItem` record remains a compatibility DTO. Domain is the authoritative task policy/model target, but the duplicate representation has not yet been removed.
- Task assignment now requires a mandatory agent-directory lookup and rejects unknown IDs. The regression test is included in the 20-test portable suite.
- Typed workspace file arguments and a central authorization gateway are present. Static symlink/reparse-point rejection has regression coverage. Handle-based no-follow file operations are not implemented, so TOCTOU resistance is not claimed.
- Unity bootstrap loads/references portable types but explicitly reports runtime composition as not wired.
- The Unity Windows workflow now parses and runs its portable preflight. The actual player build is skipped until the repository has a valid `UNITY_LICENSE` secret. Agent identity is checked at assignment and again before execution; successful results require a non-empty summary, null executor results fail safely, and per-task gates serialize same-instance assignment/execution. Repository-level concurrency control across service instances remains required.
