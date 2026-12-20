# Repository Audit — 2026-12-20

**Repository:** `medi-pok/ultron`  
**Audited branch:** `rewrite/unity-6-migration`  
**Audited head:** `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`  
**Inventory:** 67 tracked files (92 Git tree entries including directories).  
**Scope:** line-by-line source/configuration/documentation review of the current branch snapshot.

## Executive result

The repository is a working .NET 10 Core foundation with an existing Godot 4.8 desktop prototype. It is **not** yet a Unity application or a release-ready autonomous multi-agent product.

Two additional Core correctness issues were found and fixed during this pass:
1. An unexpected specialist executor exception did not immediately cancel sibling tasks. The coordinator now cancels its linked sibling token on both non-success results and thrown exceptions.
2. `ExecutionControl.EmergencyStop()` could race with `Dispose()` while cancelling the shared token source. Emergency stop is now idempotent after disposal and tolerates disposal winning the cancellation race.

Regression tests were added for both cases. The latest completed CI run before these two tests passed 53/53 on commit `6a1644e3a5944b9de95f354898225cb4735b3d2b`. The CI runs for the current fix/test commits (`397c0f1` and `ebb134e`) were still queued/in progress at the time of this report. Do not mark the new tests passed until those runs complete.

## File inventory reviewed

### Root, configuration and CI
- `.circleci/config.yml`
- `.github/workflows/core-ci.yml`
- `.github/workflows/isometric-world-validation.yml`
- `.github/workflows/ultron-validation.yml`
- `.gitignore`
- `AGENTS.md`
- `ASSET_ATTRIBUTION.md`
- `Directory.Build.props`
- `LICENSE`
- `README.md`
- `ULTRON.sln`
- `ci/build-windows.ps1`
- `config/ultron.example.json`
- `global.json`

### Documentation and runtime-directory notes
- `data/README.md`
- `models/README.md`
- `workspace/README.md`
- `docs/AGENT_COMMAND_CENTER.md`
- `docs/AGENT_TEAM.md`
- `docs/ARCHITECTURE.md`
- `docs/AUDIT-2026-12-11.md`
- `docs/DECISIONS/0001-platform-and-runtime.md`
- `docs/DECISIONS/0002-unity-6-migration.md`
- `docs/ISOMETRIC_WORLD_ART_PLAN.md`
- `docs/KAGGLE_OPERATOR.md`
- `docs/ROADMAP.md`
- `docs/ULTRON-UI-QUALITY-GATES.md`
- `docs/UNITY_COMPATIBILITY_AUDIT.md`
- `docs/UNITY_MIGRATION_PLAN.md`

### Core and inference source
- `src/Ultron.Core/AI/IInferenceProvider.cs`
- `src/Ultron.Core/Agents/AgentProfile.cs`
- `src/Ultron.Core/Events/IUltronEventPublisher.cs`
- `src/Ultron.Core/Events/InMemoryUltronEventPublisher.cs`
- `src/Ultron.Core/Events/UltronEvent.cs`
- `src/Ultron.Core/Execution/AgentDelegationCoordinator.cs`
- `src/Ultron.Core/Execution/AgentSpecialtyCatalog.cs`
- `src/Ultron.Core/Execution/ExecutionControl.cs`
- `src/Ultron.Core/Execution/InferenceDirectorTaskPlanner.cs`
- `src/Ultron.Core/Execution/InferenceTaskHandler.cs`
- `src/Ultron.Core/Execution/TaskExecutionContracts.cs`
- `src/Ultron.Core/Execution/TaskExecutionEngine.cs`
- `src/Ultron.Core/Policies/AutonomyPolicy.cs`
- `src/Ultron.Core/Services/TaskOrchestrator.cs`
- `src/Ultron.Core/Tasks/TaskStateMachine.cs`
- `src/Ultron.Core/Tasks/WorkItem.cs`
- `src/Ultron.Core/Tasks/WorkItemStatus.cs`
- `src/Ultron.Core/Ultron.Core.csproj`
- `src/Ultron.Inference.LlamaCpp/LlamaCppServerProvider.cs`
- `src/Ultron.Inference.LlamaCpp/Ultron.Inference.LlamaCpp.csproj`

### Godot desktop
- `src/Ultron.Desktop/Scenes/IsometricWorld.tscn`
- `src/Ultron.Desktop/Scenes/Main.tscn`
- `src/Ultron.Desktop/Scripts/IsometricWorld.cs`
- `src/Ultron.Desktop/Scripts/Main.cs`
- `src/Ultron.Desktop/Ultron.Desktop.csproj`
- `src/Ultron.Desktop/export_presets.cfg`
- `src/Ultron.Desktop/project.godot`

### Tests
- `tests/Ultron.Core.Tests/AgentDelegationCoordinatorTests.cs`
- `tests/Ultron.Core.Tests/AgentSpecialtyCatalogTests.cs`
- `tests/Ultron.Core.Tests/DirectorDelegationServiceTests.cs`
- `tests/Ultron.Core.Tests/ExecutionControlTests.cs`
- `tests/Ultron.Core.Tests/InferenceTaskHandlerTests.cs`
- `tests/Ultron.Core.Tests/LlamaCppServerProviderTests.cs`
- `tests/Ultron.Core.Tests/TaskExecutionEngineTests.cs`
- `tests/Ultron.Core.Tests/TaskOrchestratorTests.cs`
- `tests/Ultron.Core.Tests/TaskStateMachineTests.cs`
- `tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj`
- `tests/Ultron.Core.Tests/UltronEventPublisherTests.cs`

## Findings and remaining work

### Fixed in this pass; CI pending
- **Delegation cancellation:** thrown executor exceptions now cancel running sibling tasks; regression test `UnexpectedSpecialistExceptionCancelsRunningSibling`.
- **Execution-control disposal race:** emergency stop now handles concurrent disposal; regression test `EmergencyStopAndDisposeCanRaceWithoutThrowing`.

### Unity compatibility blockers
- Core and llama.cpp adapter still target `net10.0`; Unity-compatible portable assemblies do not exist yet.
- Source uses C# 11/12 features including `required` members, primary constructors and collection expressions.
- Source/API compatibility includes records/init-only semantics, `IReadOnlySet<T>`, `Stopwatch.GetElapsedTime`, newer argument/disposal guard helpers, non-generic `TaskCompletionSource`, `Task.WaitAsync`, generic `Enum.IsDefined<T>`, newer `HttpContent` cancellation overloads, `HttpRequestException.StatusCode`, `System.Text.Json` and `System.Net.Http.Json`.
- The exact Unity 6.7 editor patch and package/runtime profile must be pinned. Only a real Unity Mono compile can close this audit.

### Functional gaps
- `AutonomyPolicy.MaxRetriesPerTask` is present as a setting but no retry loop is implemented.
- `AgentProfile.AllowedToolIds` is metadata; no production tool-execution adapter enforces it.
- SQLite persistence, durable event history, long-term memory, retrieval/provenance and retention controls are not implemented.
- There are no independent worker processes, heartbeats or authenticated cross-process event transport.
- The Godot UI reads orchestrator snapshots and the legacy `TaskChanged` callback; it is not subscribed to the versioned Core event publisher. Its activity feed is in-memory and limited to ten entries.
- Persona status indicators reflect task snapshots, but persona movement remains ambient, not task-driven navigation or collaboration.
- A real GGUF model has not been verified end-to-end on Windows. Endpoint configuration is not a connectivity check.
- No Unity project/build/runtime, Windows GUI acceptance, installer or uninstaller is verified.

### Network-boundary caveat
The llama.cpp adapter's internally created `HttpClient` disables automatic redirects. The optional injected `HttpClient` is a trusted dependency-injection seam; callers that provide one must also disable redirects. This requirement should be enforced or made explicit before treating arbitrary injected clients as safe.

### Build and supply-chain hardening
The Windows build script downloads the .NET installer and Godot editor/templates at build time. The workflows use action major-version tags. Add pinned SHA-256 checks for downloaded archives/scripts and pin critical GitHub Actions to reviewed commit SHAs before treating the pipeline as hardened release infrastructure.

### Repository visibility
The GitHub repository metadata returned `private: false` during this audit. This conflicts with the previously stated preference that ULTRON remain private. No repository setting was changed. Confirm the intended visibility and change it only with explicit owner approval.

## Documentation corrections made

- Replaced the stale README branch/product description with current Godot-versus-Unity status and accurate implementation limitations.
- Synchronized `AGENTS.md`, `docs/ARCHITECTURE.md`, `docs/ROADMAP.md`, `docs/AGENT_TEAM.md`, `docs/AGENT_COMMAND_CENTER.md` and `docs/KAGGLE_OPERATOR.md` with the live migration branch.
- Added ADR 0002 recording Unity 6.7 as the active migration target while preserving ADR 0001 as the historical Godot foundation decision.
- Clarified that the isometric art plan remains product guidance but its Godot implementation notes are historical.

## Validation evidence

- GitHub Actions Core CI run [50570822728](https://github.com/medi-pok/ultron/actions/runs/50570822728): **53 passed, 0 failed, 0 skipped**, on code/test commit `6a1644e3a5944b9de95f354898225cb4735b3d2b`.
- This is a .NET 10 Core/test result only. It does not prove Godot GUI behavior, Windows export, Unity compatibility, local GGUF inference or installer correctness.
- Current code/test commits `397c0f1` and `ebb134e` have their own CI runs; check those before accepting the two new regression tests.

## Audit conclusion

The 67-file review found and corrected stale documentation and two Core concurrency/cancellation defects. The repository is **not yet fully verified or release-ready**. The remaining Unity compatibility, HTTP client injection boundary, retry semantics, tool enforcement, persistence/memory, worker transport and Windows/runtime gates remain explicit work items.
