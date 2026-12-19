# ULTRON Unity 6 Migration Plan

**Branch:** `rewrite/unity-6-migration`  
**Baseline:** `0806fa1bd483e6343e8697a6fefea862f2a86fc2`  
**Status:** Architecture audit in progress. No Unity implementation or runtime has been verified.

## 1. Inspiration and product target

Rebuild ULTRON as a native Windows 11 x64 desktop command center with a polished, fully interactive 3D isometric office. The office is the visual workspace; the orchestration engine remains the source of truth.

The visual direction is a warm, comfortable contemporary technology office: light oak, warm off-white, soft grey, glass partitions, plants, ergonomic furniture, daylight and restrained muted-blue/teal accents. Avoid cyberpunk, neon-heavy or spaceship styling.

The six named specialist personas remain:
- Director — plans and coordinates work.
- Researcher — gathers and synthesizes information.
- Engineer — implements approved technical work.
- Analyst — evaluates evidence and options.
- Inspector — independently reviews results.
- Archivist — organizes durable records.

The application retains Overview, World, Agents, Tasks, Models, Activity and Settings. Persona animation and navigation must reflect actual orchestration events and must never invent task progress.

## 2. Unity version and runtime decision

Use **Unity 6.7 LTS (Editor 6000.6.x)** as the initial editor baseline. Unity announced 6.7 LTS on 2026-12-09 with two years of regular bug-fix and critical platform updates. Pin an exact editor patch in the project once the Unity project is generated; do not float CI to an unspecified editor.

For the first production-capable Windows build, use Unity's stable **Mono** backend. Unity documents CoreCLR as experimental in this Unity 6 generation and explicitly not suitable for production. Do not enable it merely to make existing .NET 10 code compile.

Important compatibility finding:
- Existing `Ultron.Core` and `Ultron.Inference.LlamaCpp` target `net10.0`.
- Unity 6.7's documented standard compatibility profiles are .NET Standard 2.1 and .NET Framework 4.8; .NET Core assemblies are not supported as managed plug-ins.
- Therefore the current .NET 10 assemblies must **not** be copied into Unity's Plugins folder or referenced as-is.
- The conservative migration target is a Unity-compatible `.NET Standard 2.1` domain/application layer, using the language/API subset supported by the pinned Unity editor. This requires an API and language audit: newer guard helpers, runtime-specific networking types, records/init support and modern C# syntax must be checked and adapted.
- Keep any Windows-only infrastructure outside the Unity-facing domain boundary. If a feature cannot be supported safely in-process, isolate it behind a narrow, authenticated local IPC contract and document the trade-offs.

References:
- Unity 6.7 LTS announcement: https://unity.com/blog/unity-6.7-lts-is-now-available
- Unity 6.7 .NET API compatibility: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support
- Unity 6.7 CoreCLR status: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/scripting-backends/coreclr
- Unity 6.7 Windows requirements: https://docs.unity.com/en-us/engine/6000.7/manual/platform-specific/windows/requirements-and-compatibility

## 3. Source audit: known reusable capabilities

The baseline repository contains an engine-independent Core layer with:
- Agent profiles and six specialist roles.
- Work-item state machine and in-memory task orchestration.
- Bounded task execution, cancellation, pause/resume and latched emergency stop.
- Autonomy policy and delegation depth/task-count limits.
- Director planning, specialist delegation and Inspector review.
- Provider-neutral inference contracts and a loopback-only llama.cpp adapter.
- Structured, bounded Core events and tests covering the orchestration foundation.

The current Godot presentation is not a release-ready application. It is a procedural blockout and command-center prototype. Its ambient persona bobbing is explicitly decorative, not task-driven. Treat it as a design/reference implementation, not as code to mechanically translate line-for-line.

## 4. Target architecture

Keep the layers separated:

1. **Ultron.Domain** — agent/task models, state transitions, policy contracts and event contracts. No Unity references, no file-system or network side effects.
2. **Ultron.Application** — orchestration, delegation, execution coordination, approval workflows and use cases. Depends on Domain and injected ports.
3. **Ultron.Infrastructure** — persistence, local inference transport, logging and workspace-scoped file operations. Each adapter has explicit boundaries and tests.
4. **Ultron.Unity** — Unity scenes, UI, 3D office, persona presentation, navigation, audio/animation and composition root. Unity APIs stay here.
5. **Tests** — fast domain/application tests plus Unity EditMode/PlayMode tests and packaged Windows acceptance tests.

Do not allow Unity MonoBehaviours to become the business-logic layer. Unity main-thread work is scheduled through a controlled dispatcher; background tasks never mutate Unity objects directly.

## 5. Safety and truthful state

Preserve these non-negotiable controls:
- Emergency Stop is latched for the current application session and cancels active work.
- Pause Dispatch prevents new work from acquiring an execution slot.
- Approval gates remain required for external network access, software installation and destructive file operations.
- File operations are restricted to the explicitly approved ULTRON workspace.
- Unrestricted shell execution remains disabled by default.
- Credentials and model weights are never committed or written into logs.
- Model configuration is not presented as proof of model connectivity.
- Persona movement, speech bubbles, animations and activity indicators are driven by real Core events/snapshots. No synthetic progress.

## 6. Migration sequence

### Phase 0 — Inspiration and audit
- Preserve the Godot implementation as a fallback reference.
- Inventory every Core, inference, persistence, configuration, test and UI responsibility.
- Build a compatibility matrix for each source file and dependency against the pinned Unity runtime.
- Record all behaviors and safety invariants before refactoring.

### Phase 1 — Unity project foundation
- Create a clean Unity 6.7 LTS project under `unity/Ultron.Unity`.
- Pin editor version, render pipeline, packages and project settings.
- Add deterministic project layout, assembly definitions and CI validation.
- Produce a minimal Windows x64 player and verify launch before feature migration.

### Phase 2 — Portable application core
- Extract/retarget Domain and Application to the verified Unity-compatible target.
- Replace unsupported APIs and syntax deliberately; do not weaken validation or safety behavior.
- Port the existing test suite and add parity tests for every state transition and safety control.
- Introduce explicit interfaces for persistence, inference, clock, file operations and event delivery.

### Phase 3 — Unity command center
- Implement the seven command-center pages and shared navigation.
- Wire task submission, assignment, status, pause, emergency stop and approval controls to the application layer.
- Add clear model/provider configuration and honest connection status.

### Phase 4 — 3D office and personas
- Build one connected isometric office with the ten documented zones.
- Use original procedural assets or individually license-verified free assets only.
- Add six recognizable, friendly personas with idle, walk, sit/work, inspect, collaborate and react states.
- Implement navigation and work-linked animation from actual task events.
- Add environment and persona customization with local persistence.

### Phase 5 — Infrastructure and persistence
- Integrate local llama.cpp through a loopback-only adapter; never silently launch processes or download model files.
- Add durable task/event history and settings persistence.
- Implement workspace-scoped file operations and approval records.
- Add structured local diagnostics with secret redaction.

### Phase 6 — Audit, test, package and release
- Run static/source audit, domain tests, Unity EditMode and PlayMode tests.
- Build Windows x64 from a pinned editor in CI.
- Verify a real graphical launch, resize, navigation, task lifecycle, pause and emergency stop on Windows.
- Profile frame time, memory, startup and scene rendering on the user's RTX 4060 / 8 GB VRAM PC when available.
- Package a complete portable build and installer/uninstaller only after acceptance gates pass.
- Publish a draft PR; never merge to `main` without explicit approval.

## 7. Definition of done

A phase is not complete because source files exist. Each gate must include:
- Exact commit SHA and changed-file list.
- Reproducible commands and actual exit codes.
- Test counts and retained logs/artifacts.
- Explicit distinction between Editor, headless, PlayMode and packaged-player results.
- Screenshots or recordings only from a real runtime.
- Known issues and remaining acceptance criteria.

## 8. Current verified status

- [x] Dedicated migration branch created from the preserved baseline.
- [x] Baseline README, Godot entry point, office prototype, Core project files, inference adapter and CI workflow inspected.
- [x] Repository tree inventory completed for Core, inference and tests.
- [x] Unity 6.7 LTS and .NET compatibility constraints checked against Unity documentation.
- [ ] Unity project generated.
- [ ] Core/application port started.
- [ ] Unity build, tests or runtime verified.

**Current state:** planning/audit only. No Unity code, build, tests or runtime are claimed as complete.
