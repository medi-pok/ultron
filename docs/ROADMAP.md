# ULTRON Roadmap

Status key: **Implemented** means source exists; **Tested** means a named check actually passed; **Planned** means not implemented; **Blocked** means a specific dependency or gate remains.

**Current branch:** `rewrite/unity-6-migration`  
**Current branch head at this status update:** `8d4d662cecca909a1c7bcdfaa581816d5f0e0c0b`  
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
- [x] Core regression suite: 53 tests passed in GitHub Actions on code/test commit `6a1644e3a5944b9de95f354898225cb4735b3d2b` (run [50570822728](https://github.com/medi-pok/ultron/actions/runs/50570822728)).

The 53-test result covers the .NET 10 Core/test project only. It does not prove Godot GUI behavior, Windows export, real GGUF inference or Unity compatibility.

## Current migration: Godot foundation → Unity 6.7

- [x] Dedicated migration branch created from preserved baseline.
- [x] Repository/source inventory for Core, inference adapter, tests and desktop entry points.
- [x] Unity 6.7 LTS profile and language constraints researched.
- [x] First and second-pass source compatibility audit recorded.
- [ ] Choose and pin an exact installed Unity 6.7 patch.
- [ ] Create a minimal Unity project and prove a Windows Mono player can launch.
- [ ] Port portable Domain/Application code to a verified Unity-compatible target (likely .NET Standard 2.1 / C# 9).
- [ ] Replace unsupported C# 11/12 syntax and newer .NET APIs without weakening validation.
- [ ] Add parity tests for task lifecycle, cancellation, concurrency, delegation, events and safety.
- [ ] Compile the portable assemblies inside the exact Unity editor.
- [ ] Only then build the Unity UI, office scene and persona interactions.

Known blockers are listed in [UNITY_COMPATIBILITY_AUDIT.md](UNITY_COMPATIBILITY_AUDIT.md). Current Core and inference projects still target `net10.0`; no Unity project or Unity build is verified.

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
