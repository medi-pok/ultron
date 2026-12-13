# Agent Command Center — Live Text + Animated View

Status: M1 Core event contract and process-local publisher implemented on `feature/core-agent-event-system`; automated tests added but not yet executed. No autonomous workers, cross-process event transport, persistence, or Kaggle sessions are running.

## Goal

Provide one live operational view of ULTRON's real work in two synchronized presentations:

1. **Animated simulation** — the 2D world shows agents moving between work areas and collaborating.
2. **Text activity stream** — a timestamped, searchable feed shows the underlying events, task changes, tool activity, test results, and errors.

Both views must consume the same event stream. The animation is a visualization of recorded state, never a source of truth.

## Main screen

- **World view:** 12 role stations grouped into Coordination, Engineering, and Quality & Delivery zones. Each agent has a stable identity, role, current task, and status.
- **Activity feed:** newest events first; filter by agent, task, event type, and severity.
- **Task board:** queued, assigned, running, waiting-for-approval, blocked, failed, and completed.
- **Details panel:** selected agent/task, current step, start time, elapsed time, latest output, changed files, and linked run/PR.
- **Runtime panel:** worker availability, event-stream connection, heartbeat age, queue depth, and Kaggle session state when a real Kaggle adapter exists.

## Agent states and visual language

| State | Text label | World presentation |
|---|---|---|
| Offline | Offline | Station dimmed; no movement |
| Idle | Idle | At home station; subtle idle animation |
| Queued | Queued | Task marker waiting at station |
| Running | Working | Agent travels to the relevant work area; active task marker |
| WaitingApproval | Approval needed | Paused at approval desk; amber indicator |
| Blocked | Blocked | Station marker with blocker indicator |
| Failed | Failed | Red status marker; animation stops |
| Completed | Completed | Returns to station; completion marker |

Movement should be short, readable, and non-distracting. Do not animate fake typing, fake tool calls, or fabricated collaboration. A path/connection between agents appears only when an event records an actual handoff or dependency.

## Shared event contract

Implement a versioned, provider-neutral event envelope in Core. Suggested fields:

- `eventId`: unique identifier for deduplication.
- `schemaVersion`: event schema version.
- `occurredAtUtc`: source timestamp.
- `agentId`, `taskId`, and optional `runId`.
- `eventType`: stable enum/string such as `AgentStatusChanged`, `TaskAssigned`, `TaskProgress`, `ApprovalRequested`, `ToolStarted`, `ToolFinished`, `FileChanged`, `TestFinished`, `RunLog`, `RunFinished`, or `AgentHeartbeat`.
- `status`: optional normalized status.
- `summary`: short human-readable message.
- `details`: bounded structured metadata; never credentials or unrestricted private content.
- `source`: worker/provider identifier.

The Core event stream is the source of truth. Persist events when the storage layer is implemented; the UI should recover current state from a snapshot plus events after the snapshot cursor. The UI must tolerate reconnects, duplicate events, out-of-order timestamps, and missing heartbeats.

## Architecture boundaries

- **Core:** versioned event envelope, event publisher interface, process-local publisher, and task/agent lifecycle publication are implemented on the feature branch. Persistence abstraction and cross-process transport remain planned.
- **Worker adapters:** publish real events from worker lifecycle and tool execution. Each event must identify its source.
- **Desktop:** subscribe to Core events and update both text feed and world state on the UI thread.
- **Persistence:** later store event history and task/agent snapshots in SQLite; do not make the UI depend on SQLite directly.
- **Kaggle adapter:** later publish submitted/running/cancelled states, logs, artifact metadata, and run IDs. Do not show a Kaggle session as active unless the provider confirms it.

## Reliability and safety

- Clearly distinguish **planned**, **connected**, **running**, **stale**, **failed**, and **unknown** runtime states.
- Show a stale-data banner when heartbeats stop; never leave an agent appearing active indefinitely.
- Record event timestamps and source IDs. Keep a bounded local event history and provide export only through an explicit user action.
- Redact secrets, tokens, environment values, and sensitive file contents before events reach the UI or logs.
- Approval-required operations remain paused until a human approves them.
- The dashboard is read-only for observation in its first milestone; stop/cancel controls can be added only when backed by a real worker adapter and explicit confirmation.
- Do not imply that the 12 documented roles are active processes. Empty worker registry means all agents are configured roles but not running.

## Delivery milestones

1. **M1 — Core contract:** event envelope, publisher interface, process-local publisher, and lifecycle events are implemented on `feature/core-agent-event-system`; unit tests are added but await CI execution. The static Command Center UI and state-mapping tests remain outstanding.
2. **M2 — Real in-process events:** connect existing coordinator/task lifecycle to the event publisher; show truthful task changes in the feed and 2D world.
3. **M3 — Worker adapter:** consume authenticated worker heartbeats, task events, logs, and completion reports; implement reconnect/stale detection.
4. **M4 — Persistence and replay:** SQLite event history, snapshots, filters, and replay.
5. **M5 — Kaggle integration:** show real Kaggle submission/session/log/artifact/cancellation events after the dedicated adapter is implemented and verified.

## Acceptance criteria

- A single event updates the feed, agent status, task board, and animated world consistently.
- Demo/sample events are visibly labelled and cannot be confused with real work.
- No worker heartbeat means the UI shows Offline or Unknown, not Working.
- Reconnect and duplicate events do not duplicate feed entries or corrupt state.
- A failed/blocked/approval-required task is visibly distinct and has a readable explanation.
- Logs and event payloads contain no credentials or secret values.
- Core state mapping is unit-tested; desktop behavior is manually verified in Godot before claiming completion.
