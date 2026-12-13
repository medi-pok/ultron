# ULTRON Roadmap

Status key:

- **Implemented** — code exists in the current branch.
- **Tested** — the named check actually ran and passed.
- **Planned** — not implemented yet.
- **Blocked** — progress depends on a missing capability, fix or approval.

Current working branch: `feature/agent-team-kaggle`, PR #2, latest documentation commit `d37c87478434f4c30bb5a758c3c519ee9d549e4c`. The event-system code reviewed here is from source commit `44f4a25934d0e6f281b25d791ab739e060466aea`. PR #2 is open and not merged.

## Foundation

- [x] Private repository and initial project layout.
- [x] Godot .NET desktop project and engine-independent Core library.
- [x] Six initial runtime agent role definitions.
- [x] Explicit task lifecycle and transition rules.
- [x] Balanced-autonomy configuration defaults.
- [x] In-memory task coordinator and provider-neutral inference interface.
- [x] Initial 2D world rendering prototype.
- [x] Core task-state unit tests.
- [x] Version-1 Core event envelope and process-local event publisher.
- [x] Event publication for agent registration, task submission, assignment and task status changes.
- [x] Event publisher regression tests added.
- [x] CircleCI Core test job passed for PR #2 head.
- [ ] Resolve the three P2 and one P3 event-system review findings before merging PR #2.
- [ ] Investigate the separate GitHub Actions Core check failure for PR #2 head.

## Simulation and Command Center

- [ ] Connect the Godot client to Core events.
- [ ] Replace decorative timer-based movement with task-driven agent navigation.
- [ ] Implement synchronized live text feed, task board, agent inspector and runtime panel.
- [ ] Add event reconnect, duplicate handling, ordering and stale-heartbeat behavior.
- [ ] Add pause, resume, cancellation and recovery controls backed by real workers.
- [ ] Keep demo data visibly labelled until real events are connected.

## AI and model management

- [ ] Implement and verify llama.cpp adapter and real GGUF inference on Windows.
- [ ] Inspect model metadata, quantization and compatibility.
- [ ] Implement model routing and shared inference scheduling.
- [ ] Add resource-aware load/unload and measured concurrency.
- [ ] Benchmark model combinations against the 14B total-library target.

Note: a loopback llama.cpp adapter exists in the separate, unmerged PR #1 branch. It is not part of the current PR #2 branch and has not been validated end-to-end with a real GGUF model on Windows.

## Storage and tools

- [ ] Add SQLite persistence and versioned migrations.
- [ ] Add artifact manager and bounded workspace file tools.
- [ ] Add approval queue, durable audit log and enforced permission checks.
- [ ] Add local document indexing and retrieval.
- [ ] Add worker adapters and a bounded task queue.

## Kaggle and external execution

- [ ] Select and connect an approved Kaggle API/MCP/CLI worker runtime.
- [ ] Store credentials only in an approved secret store.
- [ ] Verify read-only authentication and quota visibility.
- [ ] Run an explicitly approved harmless CPU smoke test.
- [ ] Verify polling, logs, artifact retrieval, timeout and cancellation.
- [ ] Enable ULTRON task dispatch only after the above gates pass.

No Kaggle session or autonomous worker is currently running.

## Productization and Windows release

- [ ] First-run setup and hardware detection.
- [ ] Reproducible Godot .NET Windows export.
- [ ] Windows installer and uninstaller.
- [ ] Diagnostics, backup/restore and crash recovery.
- [ ] Windows graphical acceptance and end-to-end local inference tests.
- [ ] Release checklist and signed/verified release artifacts.

## Merge and release gates

PR #2 must not be merged until the event-system review findings have regression coverage and are resolved. A functional release additionally requires real worker execution, truthful task-driven world state, persisted tasks/events, enforced permissions, local inference, and a clean Windows installation tested on Windows.
