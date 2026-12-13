# ULTRON Architecture

## Product goal

ULTRON is a standalone Windows desktop application that visualizes and coordinates specialized AI agents. The 2D world is intended to be a truthful operational view: agent positions and animations must be derived from actual task, inference, waiting and approval states.

## Architectural boundaries

- **Desktop / Godot .NET:** rendering, input, world navigation, HUD and operator controls.
- **Core / .NET 10:** domain models, task lifecycle, orchestration contracts, process-local events and policy definitions.
- **AI adapters:** local inference providers (target: llama.cpp with GGUF), model catalog, resource-aware loading and scheduling.
- **Storage adapters:** SQLite persistence, event history, artifact metadata and retrieval.
- **Tools:** explicitly registered capabilities with per-agent allowlists and permission checks.
- **Installer / host:** Windows packaging, first-run setup, diagnostics and updates.

Core must not depend on Godot, llama.cpp, SQLite or UI types. Adapters depend inward on Core contracts.

## Agent identity: two separate concepts

The application Core currently defines six simulated agent roles: Director, Researcher, Engineer, Analyst, Inspector and Archivist. The 12 roles in [AGENT_TEAM.md](AGENT_TEAM.md) are engineering/workforce responsibilities for building and reviewing ULTRON. They are not 12 runtime agents and do not imply 12 active processes or models.

Agent identities do not imply six simultaneously loaded models. A future model router may serve multiple roles through one shared inference scheduler.

## Model library and resource policy

The product target is a 14B total-parameter model library (sum of parameter counts of installed models), not a requirement to load 14B parameters simultaneously. Model files live outside the application install directory. Runtime resource tracking must account for model weights, context/KV cache, RAM, VRAM, CPU/GPU offload and request queue depth.

Initial example settings are conservative for an 8GB VRAM GPU: one active model and one inference request at a time. These are starting settings, not validated performance claims. Actual concurrency must be selected after hardware benchmarks.

## Bounded autonomy and security

Automatic behavior may include planning, delegation, bounded retries, approved workspace reads/writes and status reporting once those capabilities are implemented and explicitly allowlisted.

Approval is required by default for external network access, software installation, destructive file operations and capabilities not explicitly allowlisted. Unrestricted shell execution is disabled.

Every tool adapter must validate paths, enforce workspace boundaries, log actions, support cancellation and distinguish a requested action from a completed action. A stop request must prevent new dispatch; cancellation of active work is cooperative unless the worker can confirm termination.

## Truthful simulation

- **Working** means a real executor or inference request is active and has a current heartbeat.
- **Waiting** means a recorded dependency or resource wait exists.
- **Needs approval** means a concrete approval request is pending.
- **Idle** means no active task is assigned.
- **Offline / Unknown** is shown when no worker or trustworthy heartbeat is available.
- **Success** is recorded only after an executor returns a verified result.

Decorative movement, demo events and role definitions must never be presented as real work.

## Event architecture — current implementation

Core currently contains:

- A version-1 `UltronEvent` envelope with event ID, UTC timestamp, event type, source, summary and optional agent/task/status fields.
- Four event types: agent registered, task submitted, task assigned and task status changed.
- An `IUltronEventPublisher` interface and process-local `InMemoryUltronEventPublisher`.
- `TaskOrchestrator` publication after successful agent/task mutations.
- Unit tests for lifecycle event publication, invalid transitions and envelope metadata.

Current limitations:

- Events are in memory only; there is no durable event store, replay cursor or cross-process transport.
- Event subscribers are invoked synchronously. The current implementation has open review findings for subscriber exceptions and concurrent publication ordering; see the audit before extending consumers.
- Event creation does not yet enforce all required fields for each event type.
- The Godot client is not subscribed to this event publisher. Its current character movement remains decorative.

Do not treat this as a completed live Command Center.

## Persistence

SQLite is planned for agents, tasks, events, approvals, model metadata, settings and artifact indexes. Model weights and user artifacts are stored separately. Versioned schema migrations and backup/restore checks are required before persistent release.

## Current implementation status

**Implemented in the current PR #2 branch:**

- Core agent and task domain types.
- Explicit task lifecycle transition rules.
- In-memory task/agent coordinator.
- Provider-neutral inference interface.
- Balanced-autonomy configuration defaults.
- Version-1 Core event envelope and process-local publisher.
- Task lifecycle event publication.
- Initial Godot world scene with six visual placeholders.
- Core unit tests, including event publisher tests.

**Separate, unmerged work:**

- PR #1 on `circleci-project-setup` contains additional Core execution and a loopback llama.cpp HTTP adapter. It remains an open draft and is not part of this branch until merged.

**Not implemented or not verified:**

- Production llama.cpp/GGUF loading and end-to-end local inference on Windows.
- SQLite persistence and migrations.
- Model catalog discovery, resource-aware routing and scheduling.
- Real worker processes and cross-process event transport.
- Task-driven Godot navigation, live text feed and synchronized Command Center.
- Tool execution adapters, approval queue and enforced workspace permissions.
- Kaggle integration.
- Installer, first-run wizard and Windows graphical acceptance.

## Build prerequisites

- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) editor/runtime for the desktop project.
- Visual Studio 2022 or newer with .NET desktop development workload (optional; Rider or CLI are also possible).

Open the desktop project with the .NET edition of Godot. Core tests can be run with:

    dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj
