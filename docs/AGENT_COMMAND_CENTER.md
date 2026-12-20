# Agent Command Center — Activity + Animated Office

**Current status:** partial implementation. The Godot desktop UI reads the in-memory orchestrator snapshot for task/agent cards and office status indicators. It listens to the legacy `TaskChanged` notification for UI refresh/activity messages. It is **not** subscribed to the versioned `IUltronEventPublisher`; its activity list is in-memory and limited to ten entries. There are no persistent workers, cross-process event transport, durable history or live Kaggle sessions.

## Goal

Present real ULTRON work in synchronized views:
1. **Office view:** show agent status and, eventually, purposeful movement between work areas.
2. **Activity view:** show timestamped task, approval, tool, test and error events.

The orchestration state is authoritative. Animation is a projection and must never invent work.

## What exists

Core currently provides:
- Version-1 `UltronEvent` envelope: ID, schema version, UTC timestamp, event type, source, summary and optional agent/task/status fields.
- Four event types: `AgentRegistered`, `TaskSubmitted`, `TaskAssigned` and `TaskStatusChanged`.
- `IUltronEventPublisher` and synchronous, process-local `InMemoryUltronEventPublisher`.
- Orchestrator publication after agent registration, task submission, assignment and task status transitions.
- Serialized orchestrator mutations/publication, subscriber-by-subscriber exception isolation, bounded diagnostics and event-type payload validation.

The publisher is not durable and has no replay cursor, broker, authentication or cross-process transport.

The Godot UI:
- Displays six registered specialist profiles.
- Reads the current in-memory task snapshot for cards, task list and 3D status labels.
- Queues task-change/activity messages for main-thread UI refresh.
- Shows endpoint configuration separately from a real connectivity check.
- Has pause, emergency-stop and cancel-latest controls.
- Keeps the activity feed only in memory (latest ten entries).

The office personas still move with ambient sine-wave offsets. Their status labels reflect current task state, but their movement is not task-driven navigation, seating or collaboration.

## Current event contract

Fields:
- `eventId`: unique GUID.
- `schemaVersion`: currently 1.
- `occurredAtUtc`: UTC source timestamp.
- `eventType`: one of the four event types above.
- `source`: publisher/source identifier.
- `summary`: short human-readable description.
- Optional `agentId`, `taskId`, `status` and `previousStatus`.

Future proposals—not implemented fields—include run/correlation/causation IDs, redacted structured metadata, approval/tool lifecycle events, worker heartbeats and artifact references.

## Status semantics

| State | Meaning |
|---|---|
| Offline / Unknown | No trustworthy worker or heartbeat is available. |
| Idle | No active task is assigned. |
| Assigned | Task is assigned but execution has not begun. |
| Working | A real handler is executing. |
| Waiting | A recorded dependency/resource wait exists. |
| Approval needed | A concrete operator approval is pending. |
| Failed / Cancelled | The task reached the corresponding terminal state. |
| Succeeded | The executor returned a non-empty result summary and Core recorded success. |

A role profile is not a worker process. Never label a role as independently running without a real worker heartbeat.

## Architecture boundaries

- **Core:** event envelope, publisher and task lifecycle publication — implemented.
- **Desktop:** currently reads task snapshots and legacy task-change notifications; versioned publisher subscription — not implemented.
- **Workers:** independent worker processes, heartbeats and authenticated event delivery — not implemented.
- **Persistence:** SQLite task/event history and replay — not implemented.
- **Kaggle:** adapter and session events — design only.

## Reliability and safety requirements

- Deduplicate events by ID and preserve per-task commit order when transport/replay is added.
- Show stale/unknown status when heartbeats stop.
- Redact secrets, tokens, environment values and sensitive file contents before events reach UI/logs.
- Keep approval-required work paused until a human decision.
- Keep the first external-tool dashboard read-only until tool permissions and worker cancellation are enforced.
- Stop/cancel controls must report requested versus confirmed cancellation accurately.

## Review status

The earlier PR #2 findings about subscriber isolation, mutation failure after commit, event ordering and event payload validation were addressed in the current Core source and have regression coverage. GitHub Actions Core CI run [50570972051](https://github.com/medi-pok/ultron/actions/runs/50570972051) passed 54 tests on commit `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`. This does not validate Unity, desktop runtime or persistent event delivery.

## Delivery milestones

1. **Core event foundation:** implemented; the latest recorded Core CI run passed 54 tests (named run above).
2. **Desktop event facade:** connect the UI to the versioned event contract or a documented application facade.
3. **Worker adapter:** real worker acceptance, heartbeats, logs, outputs and cancellation.
4. **Persistence/replay:** SQLite event history, snapshots, filtering and recovery.
5. **Task-driven office:** navigation and animation derived from verified task/handoff events.
6. **External execution:** add Kaggle only after a dedicated adapter, approvals and cancellation gates are tested.

## Acceptance criteria

- One real state change updates task board, agent status, activity and office consistently.
- Demo data is visibly labelled.
- No heartbeat means Offline/Unknown, not Working.
- Duplicate/replayed events do not duplicate records or corrupt state.
- Per-task event order is preserved.
- Subscriber failures cannot roll back committed mutations or block unrelated subscribers.
- Invalid event envelopes are rejected.
- Failure, waiting and approval states show clear reasons.
- No credentials or secret values appear in events/logs.
- Core behavior is unit-tested; desktop behavior is verified in a real Godot/Unity runtime before claiming completion.
