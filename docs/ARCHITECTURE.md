# ULTRON Architecture

## Product goal

ULTRON is a standalone Windows desktop application that visualizes and coordinates specialized AI agents. The 2D world is a truthful operational view: agent positions and animations are derived from actual task, inference, waiting and approval states.

## Architectural boundaries

- Desktop / Godot .NET: rendering, input, world navigation, HUD and operator controls.
- Core / .NET: domain models, task lifecycle, policies, orchestration contracts, execution engine and events.
- AI adapters: local inference providers (initial target: llama.cpp with GGUF), model catalog, resource-aware loading and scheduling.
- Storage adapters: SQLite persistence, event history, artifact metadata and retrieval.
- Tools: explicitly registered capabilities with per-agent allowlists and permission checks.
- Installer / host: Windows packaging, first-run setup, diagnostics and updates.

Core must not depend on Godot, llama.cpp, SQLite or UI types. Adapters depend inward on Core contracts.

## Initial agent roles

| Agent | Responsibility |
|---|---|
| Director | Break objectives into tasks, delegate and report |
| Researcher | Search approved local sources and synthesize evidence |
| Engineer | Create and modify files inside approved workspaces |
| Analyst | Analyze structured data using deterministic tools |
| Inspector | Verify outputs and run permitted tests |
| Archivist | Store decisions, artifacts and project history |

Agent identities do not imply six simultaneously loaded models. A model router may serve multiple agents through one shared inference scheduler.

## Model library and resource policy

The product target is a 14B total-parameter model library (sum of parameter counts of installed models), not a requirement to load 14B parameters simultaneously. Model files live outside the application install directory. Runtime resource tracking must account for model weights, context/KV cache, RAM, VRAM, CPU/GPU offload and request queue depth.

Initial example settings are conservative for an 8GB VRAM GPU: one active model and one inference request at a time. These are starting settings, not validated performance claims. Actual concurrency must be selected after hardware benchmarks.

## Balanced autonomy

Automatic: planning, delegation, agent-to-agent task messages, bounded retries, approved workspace reads/writes and status reporting.

Approval required by default: external network access, software installation, destructive file operations and any capability not explicitly allowlisted.

Unrestricted shell execution is disabled. Tool adapters must validate paths, enforce workspace boundaries, log actions and support cancellation.

## Task execution contract

- Only assigned tasks can enter the execution engine.
- A role handler must be explicitly registered before that role can execute work.
- Active execution slots are bounded by AutonomyPolicy.MaxActiveTasks.
- Handlers return one explicit outcome: succeeded, waiting, needs approval or failed.
- Success requires a non-empty result summary; exceptions and cancellation are recorded as task state changes.
- Cancellation while waiting for an execution slot now transitions an assigned task to Cancelled instead of leaving it stuck.
- The inference-backed handler uses the provider-neutral IInferenceProvider contract. The first concrete adapter, Ultron.Inference.LlamaCpp, calls a local llama.cpp OpenAI-compatible chat-completions endpoint.
- The current engine does not expose shell, network, or arbitrary file capabilities. Those require separately reviewed, permission-enforcing adapters.

## Truthful simulation

- Walking means the agent has a real destination derived from an assignment or workflow.
- Working means an executor or inference request is active.
- Waiting means a recorded dependency or resource wait exists.
- Needs approval means a concrete approval request is pending.
- Idle means no active task is assigned.
- Success is recorded only after an executor returns a non-empty result; independent verification is a separate Inspector workflow.
- TaskOrchestrator publishes immutable task snapshots after creation, assignment and lifecycle transitions. Subscribers are notified outside the coordinator lock.
- The Godot control room consumes these events for its activity feed and reads Core task snapshots for agent movement, state labels, task board and agent inspector.
- The Researcher uses the llama.cpp adapter when ULTRON_LLAMACPP_URL is configured; otherwise it records Waiting with a configuration explanation. The adapter accepts loopback HTTP only, disables redirects in its owned HTTP client, supports cancellation and does not start processes or download models.
- The desktop control room includes operator cancellation for assigned, running, waiting and approval-blocked tasks. Pause/resume and emergency stop remain planned.

## Persistence

SQLite is planned for agents, tasks, events, approvals, model metadata, settings and artifact indexes. Model weights and user artifacts are stored separately. Schema migrations are required before the first persistent release.

## Current implementation status

Implemented in this foundation:
- Core agent and task domain types.
- Explicit task lifecycle transition rules.
- In-memory task/agent coordinator with lookup and result recording.
- Task lifecycle event notifications with immutable snapshots.
- Bounded asynchronous task execution engine with role-based handlers.
- Cancellation handling before an execution slot is acquired.
- Inference-backed handler using the provider-neutral inference contract.
- A local llama.cpp HTTP adapter restricted to loopback endpoints.
- Non-streaming chat-completion request/response parsing, token usage extraction and cancellation propagation.
- Unit tests for loopback restrictions, request shape, response parsing and server errors.
- Unit tests for task execution outcomes, cancellation and lifecycle event notifications.
- Balanced-autonomy configuration defaults.
- Godot world scene with six Core-backed agent profiles.
- Task creation connected to the real execution engine; unavailable inference is reported as Waiting.
- State-driven agent movement and status labels.
- Task board, selected-agent inspector, live activity feed and task cancellation control.

Not implemented yet:
- End-to-end execution against an actual installed llama.cpp server and GGUF model has not yet been run on Windows.
- GGUF metadata/quantization inspection, model catalog and resource-aware model loading.
- SQLite persistence and migrations.
- Model catalog discovery and downloads.
- Pathfinding, collision avoidance and building occupancy.
- Model-backed planning and delegation.
- Permission-enforcing tool adapters and approval UI.
- Pause/resume and emergency stop.
- Installer, first-run wizard, telemetry and release packaging.
- Windows graphical validation on a real Windows desktop.

## Build prerequisites

- Windows 10/11 x64.
- .NET 10 SDK.
- Godot 4.8 .NET (Mono) editor/runtime for the desktop project.
- Visual Studio 2022 or newer with .NET desktop development workload (optional; Rider or CLI also possible).

Open the desktop project with the .NET edition of Godot. Core tests can be run with: `dotnet test tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj`
