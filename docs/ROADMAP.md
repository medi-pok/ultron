# ULTRON Roadmap

Status: Done means committed to this repository; Planned means not implemented or verified.

## Foundation
- [x] Dedicated private repository and initial project layout.
- [x] Godot .NET desktop project and engine-independent Core library.
- [x] Six initial agent role definitions.
- [x] Explicit task lifecycle and transition rules.
- [x] Balanced-autonomy configuration defaults.
- [x] In-memory task coordinator and inference-provider interface.
- [x] Initial 2D world rendering prototype.
- [x] Initial task-state unit tests and cross-platform CI workflow.
- [x] Configure a dedicated CircleCI Windows Server 2022 validation job.
- [x] Run and record a successful Windows solution build and Core test run (24/24 passed; CircleCI pipeline #62).
- [x] Validate Godot editor import/build and headless scene startup on Windows (pipeline #62; artifacts uploaded).
- [ ] Perform visual GUI rendering acceptance testing on Windows.

## Simulation and orchestration
- [x] Bounded asynchronous task execution engine with role-based handlers.
- [x] Add pause/resume dispatch control and a latched emergency stop that signals cancellation to active handlers.
- [x] Inference-backed handler contract for agent work.
- [x] Publish immutable task lifecycle snapshots to event subscribers.
- [x] Handle cancellation while queued for an execution slot.
- [x] Implement a loopback-only llama.cpp HTTP inference adapter.
- [x] Connect the Researcher handler to the adapter through local environment configuration.
- [x] Add automated tests for endpoint restrictions, request/response parsing and server errors.
- [ ] Run a real GGUF model end-to-end on the Windows desktop.
- [x] Register visible agents as Core profiles and display real task assignments.
- [x] Bind assigned, running, waiting and approval states to visible agent movement and labels.
- [x] Add task board, selected-agent inspector and live Core activity feed.
- [x] Add task cancellation for assigned, running, waiting and approval-blocked work.
- [x] Add basic assignment-driven movement toward role workstations.
- [ ] Add pathfinding, collision avoidance and building occupancy.
- [x] Add pause/resume dispatch controls and cooperative emergency stop (restart required to recover from the latched stop).
- [ ] Add persisted task/event history.

## AI and model management
- [x] Implement llama.cpp HTTP adapter for a locally running GGUF server.
- [ ] Validate end-to-end GGUF inference on the target Windows PC.
- [ ] Inspect model metadata, quantization and compatibility.
- [ ] Implement model routing and shared inference scheduling.
- [ ] Add resource-aware load/unload and measured concurrency.
- [ ] Benchmark model combinations against the 14B total-library target.

## Storage and tools
- [ ] Add SQLite persistence and versioned migrations.
- [ ] Add artifact manager and bounded workspace file tools.
- [ ] Add approval queue, audit log and permission enforcement.
- [ ] Add local document indexing and retrieval.

## Productization
- [ ] First-run setup and hardware detection.
- [ ] Windows installer and uninstaller.
- [ ] Diagnostics, backup/restore and crash recovery.
- [ ] End-to-end acceptance tests and release checklist.

## Release gate

ULTRON is not a functional release until real offline inference, persisted tasks, real tool execution, truthful world state, permission checks and clean Windows installation have been tested on a Windows machine.
