# Agent Command Center — Live Text + Animated View

Status: **design plus partial Core event foundation**. Core now has a version-1 event envelope, process-local ordered publisher, subscriber isolation, bounded failure diagnostics, event validation and serialized orchestrator mutations. CircleCI Core tests passed for PR #2 head d58eb34 (job #317). The Godot UI is not connected to those events. No autonomous workers, cross-process event transport, persistent event history or Kaggle sessions are running.

## Goal

Provide one live operational view of ULTRON's real work in two synchronized presentations:

1. **Animated simulation** — the 2D world shows agents moving between work areas and collaborating.
2. **Text activity stream** — a timestamped, searchable feed shows the underlying events, task changes, tool activity, test results and errors.

Both views must consume the same event stream. The animation is a visualization of recorded state, never a source of truth.

## Current implementation — what exists

Core currently includes:

- `UltronEvent`: a version-1 envelope with event ID, UTC timestamp, event type, source, summary and optional agent/task/status fields.
- Four event types: `AgentRegistered`, `TaskSubmitted`, `TaskAssigned` and `TaskStatusChanged`.
- `IUltronEventPublisher` and `InMemoryUltronEventPublisher`, which publish within the current process only.
- `TaskOrchestrator` publication after successful agent registration, task submission, assignment and status transition.
- Unit tests for lifecycle publication, invalid transitions and event metadata.

The publisher is not a message broker, durable queue, cross-process transport or worker runtime.

The current Godot `Main.cs` still labels the app a visual prototype. Six placeholder characters move from elapsed-time trigonometric offsets. They do not represent active tasks, do not subscribe to Core events and must not be described as live agents.

## Main screen target

- **World view:** 12 role stations grouped into Coordination, Engineering, and Quality & Delivery zones. Each runtime agent has a stable identity, role, current task and status.
- **Activity feed:** newest events first; filter by agent, task, event type and severity.
- **Task board:** queued, assigned, running, waiting-for-approval, blocked, failed and completed.
- **Details panel:** selected agent/task, current step, start time, elapsed time, latest output, changed files and linked run/PR.
- **Runtime panel:** worker availability, event-stream connection, heartbeat age, queue depth and Kaggle session state only when a real Kaggle adapter exists.

The 12 engineering roles documented in [AGENT_TEAM.md](AGENT_TEAM.md) are not automatically 12 runtime agents. Keep those concepts separate.

## Agent states and visual language

| State | Text label | World presentation |
|---|---|---|
| Offline | Offline | Station dimmed; no movement |
| Unknown | Unknown | No trustworthy worker state; stale/unknown indicator |
| Idle | Idle | At home station; subtle idle animation |
| Queued | Queued | Task marker waiting at station |
| Running | Working | Agent travels to the relevant work area only while a real task is running |
| WaitingApproval | Approval needed | Paused at approval desk; amber indicator |
| Blocked | Blocked | Station marker with blocker indicator |
| Failed | Failed | Red status marker; animation stops |
| Completed | Completed | Returns to station; completion marker |

Movement should be short, readable and non-distracting. Do not animate fake typing, fake tool calls or fabricated collaboration. A path/connection between agents appears only when an event records an actual handoff or dependency.

## Event contract

The current envelope is intentionally smaller than the final dashboard contract. Current fields are:

- `eventId`: unique GUID for deduplication.
- `schemaVersion`: currently version 1.
- `occurredAtUtc`: source timestamp.
- `eventType`: currently one of the four Core event types listed above.
- `source`: publisher/source identifier.
- `summary`: short human-readable message.
- Optional `agentId`, `taskId`, `status` and `previousStatus`.

Future contract extensions may add run IDs, correlation/causation IDs, structured redacted metadata, approval events, tool lifecycle events, heartbeats and artifact references. These are proposals, not current fields or implemented event types.

The UI must eventually tolerate reconnects, duplicate events, out-of-order delivery and missing heartbeats. The current process-local publisher does not yet provide these guarantees.

## Architecture boundaries

- **Core:** event envelope, publisher interface, in-memory publisher and task lifecycle publication are implemented.
- **Worker adapters:** publish authenticated events from real worker lifecycle and tool execution. Not implemented.
- **Desktop:** subscribe to Core events and update both text feed and world state on the UI thread. Not implemented.
- **Persistence:** later store event history and task/agent snapshots in SQLite; the UI must not depend directly on SQLite. Not implemented.
- **Kaggle adapter:** later publish confirmed submission/session/log/artifact/cancellation events. Not implemented.

## Reliability, safety and open review findings

- Clearly distinguish **planned**, **connected**, **running**, **stale**, **failed** and **unknown** runtime states.
- Show a stale-data banner when heartbeats stop; never leave an agent appearing active indefinitely.
- Redact secrets, tokens, environment values and sensitive file contents before events reach the UI or logs.
- Approval-required operations remain paused until a human approves them.
- The first dashboard milestone is read-only. Stop/cancel controls require a real worker adapter and explicit confirmation.
- Empty worker registry means configured roles exist but no workers are running.

The PR #2 event implementation has four open independent review findings: subscriber exceptions can stop later handlers and escape callers; concurrent transitions can publish out of commit order; a subscriber exception can make an already-committed mutation look failed to the caller; and event construction does not validate required fields per event type. Resolve these with regression tests before treating the event stream as a reliable UI contract or merging the PR.

## Delivery milestones

1. **M1 — Core event foundation:** version-1 envelope, process-local publisher, and lifecycle publication implemented; CircleCI Core tests passed on PR #2 head. Review findings remain open.
2. **M2 — Desktop event connection:** subscribe the Godot client; show truthful task changes in the feed and 2D world. Not started.
3. **M3 — Worker adapter:** consume real worker heartbeats, task events, logs and completion reports; implement reconnect/stale detection. Not started.
4. **M4 — Persistence and replay:** SQLite event history, snapshots, filters and replay. Not started.
5. **M5 — Kaggle integration:** show real Kaggle submission/session/log/artifact/cancellation events after a dedicated adapter is implemented and verified. Not started.

## Acceptance criteria

- One real event updates the feed, agent status, task board and animated world consistently.
- Demo/sample events are visibly labelled and cannot be confused with real work.
- No worker heartbeat means the UI shows Offline or Unknown, not Working.
- Reconnect and duplicate events do not duplicate feed entries or corrupt state.
- Events for each task are applied in commit order.
- A failing subscriber cannot silently prevent unrelated subscribers from receiving an event or make a committed task mutation appear to have failed.
- Invalid event envelopes are rejected before publication.
- A failed/blocked/approval-required task is visibly distinct and has a readable explanation.
- Logs and event payloads contain no credentials or secret values.
- Core state mapping is unit-tested; desktop behavior is manually verified in Godot before claiming completion.
