# ULTRON Roadmap

Status key: **Implemented** means source exists; **Tested** means a named check actually passed; **Planned** means not implemented; **Blocked** means a specific dependency or gate remains.

**Current branch:** `rewrite/unity-6-migration`  
**Latest verified source/test commit:** `4a72dd205c4017fdc44370fe30e5cadd9a396e7a`  
**Main:** preserved; do not modify without explicit approval.

## Current baseline

- [x] Godot 4.8 .NET desktop prototype.
- [x] Engine-independent .NET 10 Core project.
- [x] Six runtime role profiles: Director, Researcher, Engineer, Analyst, Inspector and Archivist.
- [x] Task lifecycle state machine and in-memory orchestrator.
- [x] Provider-neutral inference contract.
- [x] Bounded task execution, pause, cancellation and latched emergency stop.
- [x] Director planning, specialist delegation and Inspector review in Core.
- [x] Loopback-only llama.cpp HTTP adapter source.
- [x] Process-local event envelope/publisher, lifecycle publication and bounded failure diagnostics.
- [x] Godot command-center pages and procedural office blockout.
- [x] Task/agent status cards and office indicators reflect the current in-memory orchestrator snapshot.
- [x] Core regression suite: 55 Core tests and 25 portable Domain/Application/Infrastructure tests passed with zero failures/skips on commit `4a72dd205c4017fdc44370fe30e5cadd9a396e7a` (run [50614004880](https://github.com/medi-pok/ultron/actions/runs/50614004880)).

These tests do not prove Godot GUI behavior, Windows export, real GGUF inference, Unity Editor compilation or a Unity player runtime.

## Current migration: Godot foundation → Unity 6.7

- [x] Dedicated migration branch created from preserved baseline.
- [x] Repository/source inventory for Core, inference adapter, tests and desktop entry points.
- [x] Unity 6.7 LTS profile and language constraints researched.
- [x] Unity project shell created and exact editor version pinned to `6000.7.1f1`.
- [x] Portable Domain and Application projects target `netstandard2.1` / C# 9.
- [x] SQLite dependencies isolated in Infrastructure, outside Domain/Application.
- [x] Solution graph registers Domain, Application, Infrastructure, Core, Desktop, inference adapter and test projects.
- [x] Core compatibility state-machine/factory delegates task policy to Domain.
- [x] Dedicated Unity portable-integration workflow builds/stages Domain and Application DLLs and verifies bootstrap references.
- [x] Unity Windows workflow YAML repaired; portable preflight passed in run [50613637239](https://github.com/medi-pok/ultron/actions/runs/50613637239).
- [ ] Compile the assemblies inside the exact pinned Unity Editor/Mono environment.
- [ ] Run Unity EditMode/PlayMode tests and build/launch a Windows x64 player. The current workflow's license-gated build was skipped because `UNITY_LICENSE` was not configured.
- [ ] Wire actual Application runtime composition into Unity; bootstrap currently reports `Runtime composition: NOT YET WIRED`.
- [ ] Eliminate the duplicate Core `WorkItem` representation after migrating all legacy callers and compatibility contracts.
- [ ] Add atomic task/event persistence and verify recovery semantics.
- [ ] Replace path-check-plus-file-API access with OS-level handle-based no-follow operations and adversarial TOCTOU tests.
- [ ] Verify every tool execution route, approval ledger and emergency-stop/pause enforcement before enabling production adapters.
- [x] Revalidate registered agent identity before assignment and execution; reject unknown or removed agents.
- [x] Serialize task assignment/execution per task within one orchestration-service instance; cross-instance compare-and-swap remains required.
- [x] Reject undefined task status values, empty success summaries and null executor results; persist executor contract failures as failed tasks/events.

The Unity portable-integration workflow passing is not equivalent to a Unity Editor compile or Windows player build. Preserve the Godot 4.8 application as the existing runnable desktop until Unity runtime gates pass.

Known blockers and evidence are listed in [UNITY_COMPATIBILITY_AUDIT.md](UNITY_COMPATIBILITY_AUDIT.md) and [REPOSITORY_AUDIT_2026-12-20.md](REPOSITORY_AUDIT_2026-12-20.md).

## Intelligence target — Luna-level product aspiration

This is a design target, not a current capability claim.

- [ ] Define a model-independent cognitive runtime and provider contract.
- [ ] Implement an observe → reason → plan → permission → execute → verify → reflect loop.
- [ ] Add typed task context and durable memory with retention controls; never store secrets.
- [ ] Add retrieval with provenance, source references and confidence.
- [ ] Formalize bounded specialist delegation and explicit handoff contracts.
- [ ] Add a capability-based tool registry, workspace scopes, risk tiers and human approvals.
- [ ] Add self-audit/evaluation, regression and prompt-injection test harnesses.
- [ ] Measure groundedness, policy compliance, task completion, recovery, latency and memory precision/recall.
- [ ] Keep all progress claims tied to real events, logs and test evidence; no AGI or autonomy guarantees.

## Desktop and office

- [x] Seven command-center sections: Overview, World, Agents, Tasks, Models, Activity and Settings.
- [x] Pause dispatch, emergency stop and cancel-latest controls in the current Godot prototype.
- [x] Task/agent state snapshot reflected in cards and 3D status labels.
- [ ] Replace ambient movement with task-event-driven navigation, seating and collaboration.
- [ ] Connect the UI to the versioned Core event publisher (or a documented application event facade).
- [ ] Add durable activity history, reconnect/deduplication and stale-state handling.
- [ ] Add accessibility, resize and keyboard acceptance in a real Windows GUI run.

## Inference, memory and tools

- [x] Provider-neutral inference interface and loopback-only llama.cpp adapter source.
- [ ] Verify a real local GGUF inference session on Windows.
- [ ] Verify redirect/network boundary for all injected HTTP client configurations.
- [ ] Add model catalog, resource-aware scheduling and measured load/unload.
- [ ] Add SQLite persistence, schema migrations, backup and restore.
- [ ] Add long-term memory, local retrieval and provenance.
- [ ] Add tool adapters with capability allowlists, approval gates, workspace enforcement and audit logs.
- [ ] Add real worker processes, heartbeats and authenticated cross-process transport.

## External execution and productization

- [ ] Kaggle adapter and authenticated read-only status check.
- [ ] Explicitly approved harmless CPU smoke test, with logs/artifact/cancellation verification.
- [ ] Reproducible Windows x64 package and startup acceptance.
- [ ] Installer, easy uninstaller, first-run setup and diagnostics.
- [ ] Signed release artifacts and final security/privacy review.

No Kaggle session or autonomous worker is currently claimed as running.

## Release gates

Do not call ULTRON release-ready until all applicable checks pass on the pinned build: Core tests, Unity EditMode/PlayMode tests, Windows player build and graphical launch, task lifecycle and stop-control acceptance, real local inference, persistence/recovery, enforced permissions, installer/uninstaller and retained diagnostics.

Never merge to `main` without explicit approval.
