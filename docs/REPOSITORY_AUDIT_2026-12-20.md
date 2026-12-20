# Repository Audit — 2026-12-20

**Repository:** `medi-pok/ultron`  
**Audited branch:** `rewrite/unity-6-migration`  
**Code/test baseline:** `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`; later audit fixes are listed below.  
**Inventory:** 68 tracked files (92 Git tree entries including directories).  
**Scope:** line-by-line source/configuration/documentation review of the current branch snapshot.

## Executive result

The repository is a working .NET 10 Core foundation with an existing Godot 4.8 desktop prototype. It is **not** yet a Unity application or a release-ready autonomous multi-agent product.

Two additional Core correctness issues were found and fixed during this pass:
1. An unexpected specialist executor exception did not immediately cancel sibling tasks. The coordinator now cancels its linked sibling token on both non-success results and thrown exceptions.
2. `ExecutionControl.EmergencyStop()` could race with `Dispose()` while cancelling the shared token source. Emergency stop is now idempotent after disposal and tolerates disposal winning the cancellation race.

Regression tests were added for both cases. GitHub Actions run [50570972051](https://github.com/medi-pok/ultron/actions/runs/50570972051) completed successfully on commit `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`: **54 passed, 0 failed, 0 skipped**. Both new regression tests are included in that run.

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

### Fixed in this pass; CI verified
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

- GitHub Actions Core CI run [50570972051](https://github.com/medi-pok/ultron/actions/runs/50570972051): **54 passed, 0 failed, 0 skipped**, on code/test commit `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`.
- This is a .NET 10 Core/test result only. It does not prove Godot GUI behavior, Windows export, Unity compatibility, local GGUF inference or installer correctness.
- The later source/configuration audit fixes below require fresh CI; do not transfer the 54-test result to those commits.

## Follow-up validation — 2026-12-20

Commit `b5329c813cbe9687637e0a99ad0b2945b3dd5567` was validated by GitHub Actions run [50576770913](https://github.com/medi-pok/ultron/actions/runs/50576770913), conclusion **success**:

- Core tests: passed.
- Godot 4.8 headless C# solution build: passed.
- Windows x64 desktop project build: passed.
- Windows x64 export: passed; diagnostics report `ULTRON.exe` size **104,801,160 bytes**.
- Exported executable startup smoke test: passed; process remained alive for the required 8 seconds.
- Diagnostics artifact `ultron-windows-diagnostics` reports `build-status.txt: SUCCESS`.
- Build artifact `ultron-windows-x64` is **76,997,837 bytes**. SHA-256 of the downloaded artifact ZIP: `cf681da1226cc506a36f3e3dfdcba42a014a6a8c697f7c7af16ab6b4ee02c982` (matches GitHub artifact digest).

This closes the previous missing-solution-file export blocker. It does **not** establish interactive GUI acceptance, Unity migration, local GGUF inference, installer/uninstaller correctness, or release readiness. The successful artifact is from the Godot prototype branch, not a Unity build.

## Audit conclusion

The initial 67-file inventory was corrected after discovering the omitted `docs/DECISIONS/0002-unity-6-migration.md`; the current tree contains 68 tracked files. This content audit reviewed the purpose and implementation of each tracked file. The repository is **not yet fully verified or release-ready**. The remaining Unity compatibility, HTTP client injection boundary, retry semantics, tool enforcement, persistence/memory, worker transport and Windows/runtime gates remain explicit work items.


## File-by-file purpose and implementation audit

Verdict key: **OK** = file does what its stated purpose requires; **Partial** = useful implementation exists but its intended scope is not fully met; **Legacy** = valid historical/alternate artifact, not the active path; **Fix applied** = mismatch corrected during this audit.

| File | Intended purpose | Verdict and evidence |
|---|---|---|
| `.circleci/config.yml` | Alternate Core, Godot headless and Windows export pipeline | **Partial.** Defines all three jobs and status/artifact gates. Downloads SDK/Godot/templates without pinned hashes; current CircleCI execution is not evidenced by the latest GitHub Actions run. |
| `.github/workflows/core-ci.yml` | Fast Core regression gate | **OK, narrow scope.** Runs .NET 10 restore/tests on pushes and PRs to `main` and the migration branch; it does not validate the desktop. |
| `.github/workflows/isometric-world-validation.yml` | Historical Godot/isometric validation | **Legacy.** Push trigger targets the old `feat/isometric-ai-civilization` branch; PR trigger targets `main`. It does not run on ordinary pushes to the active migration branch. |
| `.github/workflows/ultron-validation.yml` | Godot headless + Windows export validation | **Fix applied.** Its push and PR triggers now include `rewrite/unity-6-migration`; check the new run before relying on it. |
| `.gitignore` | Exclude build outputs, model weights, data and local workspace | **OK.** Covers .NET/Godot/IDE outputs and sensitive/local model/data directories. |
| `AGENTS.md` | Contributor operating contract | **Fix applied.** Corrected stale 52-test claim; instructions preserve approval, branch and evidence rules. |
| `ASSET_ATTRIBUTION.md` | Record asset provenance and license status | **OK.** All listed packs are candidates only; it does not claim they are imported. Verify each license again before bundling. |
| `Directory.Build.props` | Shared compiler quality settings | **OK.** Nullable, implicit usings, warnings-as-errors and deterministic builds are enabled. |
| `LICENSE` | Declare project license | **OK.** Standard MIT text is present. |
| `README.md` | User-facing project overview and honest status | **Fix applied.** Removed a stale branch-head SHA and clarified that the example JSON is not loaded by the current desktop. |
| `ULTRON.sln` | Visual Studio solution containing project components | **Fix applied.** The llama.cpp adapter project was missing from the solution; it is now included with Debug/Release mappings. |
| `ci/build-windows.ps1` | Restore, compile, export and smoke-test Windows desktop | **CI verified for the audited commit.** Explicit solution generation fixed Godot's prior missing-solution export failure. Windows x64 export and an 8-second headless process smoke test passed in run `50576770913`. Downloads are still not hash-pinned; the smoke test does not verify interactive GUI rendering or main-scene behavior. |
| `config/ultron.example.json` | Example runtime settings | **Partial/template only.** It is not read by the current Godot desktop; environment variables and Core defaults are used instead. Several policy fields (notably retries and approval flags) have no executor/tool adapter consuming them. |
| `data/README.md` | Explain local runtime-data directory | **OK.** Clearly says persistence is not implemented and data is ignored by Git. |
| `docs/AGENT_COMMAND_CENTER.md` | Specify event/office integration status | **Fix applied.** Implementation description is accurate; stale CI count updated. UI is not subscribed to the versioned publisher. |
| `docs/AGENT_TEAM.md` | Distinguish project responsibility areas from runtime agents | **OK.** Explicitly separates 12 engineering roles from six runtime role profiles. |
| `docs/ARCHITECTURE.md` | Describe actual and target architecture | **OK.** Separates Godot implementation, Unity target, process-local events and unimplemented storage/tools/memory. |
| `docs/AUDIT-2026-12-11.md` | Preserve historical foundation and PR review evidence | **Legacy/history.** Dated snapshots and branch references are retained as historical evidence, not current status. |
| `docs/DECISIONS/0001-platform-and-runtime.md` | Record original Godot/.NET decision | **Legacy/history.** Remains valid as the original accepted decision and is superseded for future desktop work by ADR 0002. |
| `docs/DECISIONS/0002-unity-6-migration.md` | Record current Unity migration decision | **OK as a decision record.** Explicitly says implementation and runtime validation are pending. |
| `docs/ISOMETRIC_WORLD_ART_PLAN.md` | Define office art direction and acceptance checks | **Fix applied.** Corrected the old Godot-primary statement and branch status; visual requirements remain engine-independent. |
| `docs/KAGGLE_OPERATOR.md` | Specify a future controlled Kaggle adapter | **OK as design-only documentation.** Clearly says no adapter, session or worker is active. |
| `docs/REPOSITORY_AUDIT_2026-12-20.md` | Record audit evidence and findings | **Being expanded by this pass.** Previous count and validation section were stale; this file now records per-file findings and the newer audit fixes. |
| `docs/ROADMAP.md` | Track implementation and release gates | **Fix applied.** Corrected 53/54 wording; roadmap distinguishes implemented, tested and planned work. |
| `docs/ULTRON-UI-QUALITY-GATES.md` | Preserve historical UI iteration notes | **Legacy/history.** Added a banner clarifying that old branch/PR/CI references are not current status. |
| `docs/UNITY_COMPATIBILITY_AUDIT.md` | Track C# and API blockers for Unity | **Partial/source audit.** Useful inventory, but explicitly provisional; exact Unity compile is still required. HTTP client injection boundary remains open. |
| `docs/UNITY_MIGRATION_PLAN.md` | Define staged Godot-to-Unity migration | **OK as a plan.** States no Unity project/build/runtime exists and lists concrete gates. |
| `global.json` | Pin the .NET SDK feature band | **OK.** Pins 10.0.100 with latest-feature roll-forward. |
| `models/README.md` | Explain model-file storage | **OK.** Correctly states the directory is not a model manager and the adapter does not download weights. |
| `src/Ultron.Core/AI/IInferenceProvider.cs` | Define provider-neutral inference request/response | **OK.** Contract is small; request token bounds are enforced by the llama.cpp adapter, not by the interface itself. |
| `src/Ultron.Core/Agents/AgentProfile.cs` | Define agent roles and profile metadata | **Partial.** Six roles and metadata are present. `AllowedToolIds` is not enforced because no production tool runner exists. |
| `src/Ultron.Core/Events/IUltronEventPublisher.cs` | Abstract event publication | **OK.** Minimal publisher contract; durability is intentionally not promised. |
| `src/Ultron.Core/Events/InMemoryUltronEventPublisher.cs` | Publish ordered process-local events and isolate subscribers | **OK for its stated scope.** Re-entrant/concurrent publications are queued and subscriber failures are bounded; it is not durable. |
| `src/Ultron.Core/Events/UltronEvent.cs` | Define versioned lifecycle event envelope | **Partial.** Factory validates required payload presence, but the public positional record constructor can bypass factory validation; semantic status checks could be stricter. |
| `src/Ultron.Core/Execution/AgentDelegationCoordinator.cs` | Run bounded specialist tasks and Inspector review | **Partial/mostly implemented.** Success/failure/cancellation paths and sibling cancellation are covered. Concurrent duplicate invocation of the same running parent is not explicitly guarded. |
| `src/Ultron.Core/Execution/AgentSpecialtyCatalog.cs` | Define six role skills and safe system instructions | **OK.** Role catalog matches the six runtime roles; instructions discourage fabricated browsing, edits and tests. |
| `src/Ultron.Core/Execution/ExecutionControl.cs` | Pause dispatch and latch emergency stop | **OK for current in-process scope.** Pause gates new slot acquisition; stop cancels active work; disposal race regression test passed in the 54-test baseline. |
| `src/Ultron.Core/Execution/InferenceDirectorTaskPlanner.cs` | Turn a goal into bounded specialist JSON assignments | **Partial.** Validates agent IDs and task limits; it has no tool execution. Director prompt could more explicitly mark the supplied goal text as untrusted input. |
| `src/Ultron.Core/Execution/InferenceTaskHandler.cs` | Execute a specialist task through the provider | **OK for reasoning-only scope.** Role guard and untrusted-task-data instruction exist; it does not browse or execute tools. |
| `src/Ultron.Core/Execution/TaskExecutionContracts.cs` | Define handler, context and result contracts | **OK.** Outcomes represent success, wait, approval and failure; no tool capabilities are implied. |
| `src/Ultron.Core/Execution/TaskExecutionEngine.cs` | Execute assigned work with bounded concurrency and cancellation | **Partial/mostly implemented.** Enforces handler-by-role, pause/stop, capacity and status updates. Retry policy is not implemented; concurrent duplicate execution attempts can cause the later caller to receive an exception. |
| `src/Ultron.Core/Policies/AutonomyPolicy.cs` | Hold autonomy limits and approval defaults | **Partial/configuration contract.** Delegation and concurrency limits are consumed; retry and external-action approval settings are not yet enforced by absent tool adapters. |
| `src/Ultron.Core/Services/TaskOrchestrator.cs` | Own in-memory agents/tasks and publish lifecycle changes | **Partial/mostly implemented.** Mutations are serialized and observer failures isolated. It is process-local, has no persistence, and does not validate every profile field. |
| `src/Ultron.Core/Tasks/TaskStateMachine.cs` | Enforce legal task transitions | **OK for current enum.** Explicit transition table and attempt increment exist; test coverage samples rather than exhaustively enumerates all transitions. |
| `src/Ultron.Core/Tasks/WorkItem.cs` | Define immutable task record and factory | **OK with a small validation gap.** Title/description are trimmed by factory; creator identity is not validated at this layer. |
| `src/Ultron.Core/Tasks/WorkItemStatus.cs` | Define task lifecycle states | **OK.** Matches state machine and UI status handling. |
| `src/Ultron.Core/Ultron.Core.csproj` | Build engine-independent Core | **OK for current .NET 10 baseline.** Not Unity-compatible yet. |
| `src/Ultron.Desktop/Scenes/IsometricWorld.tscn` | Instantiate procedural 3D office script | **OK.** Minimal scene root attaches the correct script. |
| `src/Ultron.Desktop/Scenes/Main.tscn` | Instantiate command-center UI script | **OK.** Control root attaches the correct Main script. |
| `src/Ultron.Desktop/Scripts/IsometricWorld.cs` | Build procedural office and show agent status | **Partial/prototype.** Builds rooms, desks, furniture, plants and six personas; motion is ambient, no navigation/animations/persistent customization. The exported `AccentColor` now controls the office sign. |
| `src/Ultron.Desktop/Scripts/Main.cs` | Build command center and connect UI to Core | **Partial/prototype.** Seven pages and controls exist; activity is a ten-entry in-memory feed and reads the legacy callback/snapshots. Endpoint validation was aligned to HTTP-only provider in this audit. It does not load the example JSON configuration. |
| `src/Ultron.Desktop/Ultron.Desktop.csproj` | Build Godot .NET desktop | **OK for existing Godot baseline.** References Core and llama.cpp adapter; targets .NET 10. |
| `src/Ultron.Desktop/export_presets.cfg` | Configure Windows x64 export | **OK as configuration.** Windows Desktop preset is x86_64; actual export must still be checked per commit. |
| `src/Ultron.Desktop/project.godot` | Configure Godot app, entry scene and renderer | **OK.** Main scene and Compatibility renderer are configured. |
| `src/Ultron.Inference.LlamaCpp/LlamaCppServerProvider.cs` | Send chat completions to local llama.cpp server | **Partial/security gate.** Default client disables redirects and cookies, but the public injected `HttpClient` constructor can bypass redirect/network restrictions. This does not fully enforce the class's loopback-only claim for arbitrary callers. |
| `src/Ultron.Inference.LlamaCpp/Ultron.Inference.LlamaCpp.csproj` | Build the llama.cpp adapter | **OK for .NET 10.** References Core; not Unity-compatible as-is. |
| `tests/Ultron.Core.Tests/AgentDelegationCoordinatorTests.cs` | Test delegation, policy limits, failure and sibling cancellation | **Partial coverage.** Includes success, invalid parent, depth/limit, failure and unexpected exception cancellation; not all concurrent/re-entry paths. |
| `tests/Ultron.Core.Tests/AgentSpecialtyCatalogTests.cs` | Verify role catalog completeness and skills | **OK for catalog invariants.** Does not test actual model behavior. |
| `tests/Ultron.Core.Tests/DirectorDelegationServiceTests.cs` | Test planning, JSON parsing and end-to-end orchestration | **Partial coverage.** Success, invalid agent, task cap and prose JSON extraction; malformed/empty/cancelled provider paths need more tests. |
| `tests/Ultron.Core.Tests/ExecutionControlTests.cs` | Test pause, stop, disposal and cancellation | **Partial coverage.** Core stop/pause/race cases included; more stress testing across simultaneous waiters is useful. |
| `tests/Ultron.Core.Tests/InferenceTaskHandlerTests.cs` | Test specialist inference handler | **Partial coverage.** Currently tests role mismatch only; normal success, provider failure, cancellation and prompt-injection wording lack direct tests. |
| `tests/Ultron.Core.Tests/LlamaCppServerProviderTests.cs` | Test local HTTP adapter | **Partial coverage.** Request/response, invalid endpoints and server errors are covered; redirect behavior, cancellation, timeout, disposal and error-body truncation lack direct tests. |
| `tests/Ultron.Core.Tests/TaskExecutionEngineTests.cs` | Test execution engine outcomes and limits | **Partial coverage.** Success, approval, handler error, unassigned task, pre-cancel and zero capacity are covered; concurrent duplicate claims and cancellation while queued need tests. |
| `tests/Ultron.Core.Tests/TaskOrchestratorTests.cs` | Test in-memory task/agent operations | **Thin coverage.** Three basic tests only; task transition, validation, concurrent mutation and observer behavior are mostly covered in other files or remain gaps. |
| `tests/Ultron.Core.Tests/TaskStateMachineTests.cs` | Test lifecycle transition rules | **Thin coverage.** Four sample tests; the full transition matrix is not exhaustively tested. |
| `tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj` | Define test runner and project references | **OK.** References Core and inference adapter; targets .NET 10. |
| `tests/Ultron.Core.Tests/UltronEventPublisherTests.cs` | Test event ordering, validation and subscriber isolation | **Partial.** Good coverage for serialized mutation and failures; direct public-constructor bypass and invalid semantic status combinations are not covered. |
| `workspace/README.md` | Explain approved workspace semantics | **OK as policy documentation.** It does not create an OS sandbox or enforce path boundaries; no file-operation adapter exists yet. |

## Additional cross-file findings

1. **HTTP boundary is not fully enforced for injected clients.** `LlamaCppServerProvider` publicly accepts an arbitrary `HttpClient`; a caller can supply a handler that follows redirects. The default-created client is safer, but the class-wide loopback-only guarantee is too broad until injection is restricted to a trusted internal test seam or the redirect boundary is otherwise enforced.
2. **Example config is not application config.** The desktop currently reads `ULTRON_LLAMACPP_URL` and `ULTRON_LLAMACPP_MODEL` environment variables; it does not deserialize `config/ultron.example.json`. This is now called out in the README.
3. **Approval/retry policy is ahead of execution infrastructure.** Approval flags and `MaxRetriesPerTask` exist as policy metadata but are not enforced by production tool/retry adapters.
4. **Event validation is factory-level.** The public record constructor can bypass `UltronEvent.Create`; publishers currently trust supplied event instances.
5. **The current 54-test result predates the latest Main.cs, solution and workflow changes.** Fresh CI is required before treating those changes as validated.
6. **Repository visibility remains public** according to the last GitHub repository metadata response (`private: false`), despite the earlier preference to keep ULTRON private. No visibility change was made.


## Follow-up audit and repair pass — 2026-12-20 10:26 UTC

**Branch:** `rewrite/unity-6-migration`  
**Latest source change at this note:** `4a72dd205c4017fdc44370fe30e5cadd9a396e7a`  
**Main:** unchanged.

### Verified repairs

1. **Portable architecture split:** Domain and Application target `netstandard2.1` / C# 9; SQLite dependencies are isolated in Infrastructure. The solution registers Domain, Application, Infrastructure, Core, Desktop, llama.cpp adapter and both test projects.
2. **Task assignment identity:** `TaskOrchestrationService` now requires a non-optional `IAgentCapabilityDirectory` and rejects unregistered agent IDs before saving an assignment. Regression test `AssignRejectsUnknownAgentWithoutChangingTaskOrRecordingAssignment` verifies the task remains queued and no assignment event is emitted.
3. **Workspace symlink checks:** `WorkspaceBoundary` already rejects existing reparse-point components. Added regression coverage for directory and file symbolic links. This test is pending CI at the time of this note.
4. **Unity portable integration:** run [50612997351](https://github.com/medi-pok/ultron/actions/runs/50612997351) passed all seven portable-integration steps. It validated 19 portable tests, built Application, staged Domain/Application assemblies and checked bootstrap imports.
5. **Task-assignment regression validation:** Core CI run [50613041705](https://github.com/medi-pok/ultron/actions/runs/50613041705) passed **55 Core tests and 19 portable tests**, with zero failures or skips.
6. **Unity workflow YAML:** run [50613152516](https://github.com/medi-pok/ultron/actions/runs/50613152516) passed the Windows-player workflow's portable tests, assembly build/staging and license-gate steps. The Unity build and artifact-upload steps were **skipped** because the `UNITY_LICENSE` secret was not configured. This is a successful preflight, not a Unity player build.

### CI defects found and lessons retained in AGENTS.md

- The Unity workflow's `run: echo "SKIPPED: ..."` was invalid YAML because the plain scalar contained a colon followed by a space. The first attempted block-scalar edit accidentally wrote literal backslash-`n` characters; the second correction inserted a real newline. The workflow now registers as **Unity Windows Player** and creates a real `windows-player` job.
- The first agent-assignment CI attempt exposed over-escaped JSON string source. The event payload literal was corrected, then Core CI passed.
- These failed attempts are retained in Actions history and are not counted as successful checks.

### Remaining findings / release blockers

- `Ultron.Core.Tasks.WorkItem` remains a duplicate compatibility DTO. Transition rules and creation validation delegate to Domain, but a single runtime task representation is not yet achieved.
- Unity bootstrap only proves portable assemblies are referenced/loaded. It explicitly reports `Runtime composition: NOT YET WIRED`; no real Unity application orchestration is composed.
- The Unity player build remains unverified because the license-gated step was skipped. No Unity Editor compile, Windows player executable, runtime launch or GUI acceptance is proven.
- Static symbolic links/reparse points are rejected, but ordinary `File.ReadAllTextAsync` / `File.WriteAllTextAsync` calls still have a time-of-check/time-of-use race. Do not call this boundary race-safe. A handle-based no-follow implementation and adversarial race tests remain necessary.
- SQLite event journal source exists in Infrastructure, but durable task/event transaction semantics and runtime composition are not proven. A task save followed by a separate event append can still leave partial state if the append fails.
- The capability authorization service has a central gate and typed file arguments, but no complete production tool adapter/composition route has been verified. Audit every route before enabling execution.
- Emergency-stop/pause enforcement across every future tool adapter, agent availability semantics and durable approval-ledger behavior remain unproven.
- README, architecture and roadmap status summaries must be reconciled with the Unity project shell and current CI evidence before this audit is considered closed.

### Current validation state

The symlink-test commit `4a72dd205c4017fdc44370fe30e5cadd9a396e7a` passed Core CI run [50613216368](https://github.com/medi-pok/ultron/actions/runs/50613216368): **55 Core tests and 20 portable tests**, zero failures and zero skips. Unity Portable Integration run [50613216444](https://github.com/medi-pok/ultron/actions/runs/50613216444) passed all steps. Unity Windows Player preflight run [50613216372](https://github.com/medi-pok/ultron/actions/runs/50613216372) passed the portable build/staging and license-gate steps; the actual Unity player build and upload were skipped because `UNITY_LICENSE` was not configured.


## Follow-up audit and repair pass 2 — 2026-12-20 10:33 UTC

**Latest source commit:** `945c34c9a34726605b6c3e90586c9c27931bda6e`  
**Latest documentation updates:** contributor guidance, README, architecture, roadmap and agent-team status were reconciled after the source checks.

### Additional defects repaired

- Task execution now revalidates the assigned agent immediately before invoking the executor. If the agent has been removed, the task remains Assigned and no `task.started` event or executor call occurs.
- Domain `WorkItem` construction rejects undefined lifecycle enum values.
- A successful `WorkItemExecutionResult` requires a non-empty summary.
- A null executor result is converted to a failure path; the task is finalized as Failed and a `task.failed` event is recorded rather than leaving the task Running.
- Unity Windows build output paths are now anchored to the Unity project root derived from `Application.dataPath`, rather than relying on the Editor process working directory. This source change is not yet exercised by an actual Unity Editor build because the license-gated build step remains skipped.

### Latest passing validation

GitHub Actions Core CI run [50613637231](https://github.com/medi-pok/ultron/actions/runs/50613637231) passed **55 Core tests and 24 portable tests**, zero failures and zero skips. The 24 portable tests include the new agent-removal, symlink, invalid-status, success-summary and null-result regressions.

Unity Windows Player preflight run [50613637239](https://github.com/medi-pok/ultron/actions/runs/50613637239) passed portable tests, assembly build/staging and license-gate steps. The actual Unity player build and artifact upload were skipped because `UNITY_LICENSE` was not configured. This does not compile or execute `UltronWindowsBuild.Build()`.

### Audit status

The targeted assignment, task-contract, static symlink and workflow-YAML defects above are repaired and covered by passing CI. The broader audit remains open. In particular, Core's duplicate compatibility `WorkItem`, task/event atomicity, handle-based filesystem no-follow protection, production tool adapter coverage, stop/pause enforcement, Unity runtime composition, actual Unity Editor/player build and Windows GUI acceptance remain unresolved gates. `main` remains untouched.


## Follow-up audit and repair pass 3 — 2026-12-20 10:35 UTC

**Latest verified source/test commit:** `33bc5ba843b8e2d32756b20deb2cb00cfd314ce2`.

### Concurrency defect repaired

- Audit found that concurrent assignment/execution calls could read the same task snapshot and race to save/dispatch.
- `TaskOrchestrationService` now uses per-task asynchronous gates for assignment and execution, and re-reads task state after acquiring the gate.
- Regression test `ConcurrentAssignmentsCannotBothWinForOneTask` uses a controlled two-reader barrier to force the race and verifies exactly one assignment wins and exactly one assignment event is recorded.
- This is an in-process, per-service-instance guard. A production task repository must still enforce optimistic concurrency/compare-and-swap across multiple service instances or processes. The gate dictionary also retains one semaphore per task for the service lifetime.

### Latest passing validation

Core CI run [50614004880](https://github.com/medi-pok/ultron/actions/runs/50614004880) passed **55 Core tests and 25 portable tests**, zero failures and zero skips. Unity Portable Integration run [50614004777](https://github.com/medi-pok/ultron/actions/runs/50614004777) passed all seven steps. Unity Windows Player preflight run [50614004850](https://github.com/medi-pok/ultron/actions/runs/50614004850) passed its portable tests/build/staging and license-gate steps; actual Unity player build/upload were skipped because `UNITY_LICENSE` was not configured.

The first concurrency-test CI attempt was rejected by xUnit analyzer rule xUnit2013 because it used `Assert.Equal(1, collection.Count)`. The test was corrected to use `Assert.Single`, and the subsequent run passed. The failed run remains in history and is not counted as a pass.

### Remaining concurrency and transaction caveats

- Per-task gates coordinate calls through one `TaskOrchestrationService` instance only. Multiple service instances/processes require repository-level optimistic concurrency or transactional compare-and-swap.
- Task persistence and event append are separate interface calls. Failure between them can still create task/event divergence; transactional outbox/unit-of-work support is required before durable production use.
- The filesystem adapter still uses path-based `File.ReadAllTextAsync` / `File.WriteAllTextAsync`; static symlink checks do not eliminate TOCTOU races.


## Follow-up audit and repair pass 4 — 2026-12-20 15:08 UTC

**Audited branch head:** `528ee600010b7b2547113e6f8432df80bad0ad8c`.
**Main:** not modified.

### Fresh branch validation

The latest documentation-only branch head has fresh successful checks:
- Core CI run [50614154166](https://github.com/medi-pok/ultron/actions/runs/50614154166): **success**.
- ULTRON Validation run [50614154161](https://github.com/medi-pok/ultron/actions/runs/50614154161): **success**.

These are workflow conclusions; exact test counts and job-level details must be read from the run jobs before quoting them.

### Additional source-level findings

1. **Legacy Core execution path is not routed through the new authorization gateway.** `TaskExecutionEngine` resolves a role handler and invokes `handler.ExecuteAsync` directly. The newer `AuthorizedToolExecutionService` is a separate service and no wiring was found in the reviewed execution path. The existence of the authorization gateway therefore does not prove all runtime tool execution is authorized. Before tool-capable handlers are enabled, define one enforced execution boundary and add composition-level tests proving no handler can invoke tools around it.
2. **Workspace file access remains vulnerable to TOCTOU races.** `WorkspaceBoundary.ResolvePath` rejects currently visible reparse-point components, and `WorkspaceFileAccess` re-resolves after creating parent directories. The subsequent `File.ReadAllTextAsync` / `File.WriteAllTextAsync` still opens by path. A path component can change between validation and open. Static symlink regression tests do not prove race resistance. Use platform-specific handle-based no-follow operations (or fail closed where unavailable) and adversarial race tests before claiming a hardened filesystem boundary.
3. **The durable transaction gap is confirmed in orchestration.** `SubmitAsync`, `AssignAsync`, and task completion paths save task state and append journal events as separate calls. `SqliteEventJournal` commits its append independently and has no shared unit-of-work with the task repository. A failure between calls can leave state and history inconsistent.
4. **SQLite event journal is not a task repository.** The inspected Infrastructure implementation provides append/read event history only. No concrete durable `ITaskRepository` or atomic task-plus-event transaction was found in the reviewed tree.
5. **Runtime composition is still incomplete.** Unity bootstrap's documented `Runtime composition: NOT YET WIRED` state remains a blocker; portable assembly staging is not a composed application runtime.

### Repair decision

No speculative source patch was made in this pass. The findings require a coordinated repository/transaction contract and concrete adapter design; changing only the orchestration service or only the SQLite journal would falsely imply atomicity. The next implementation slice should introduce a transaction-capable task/event persistence port, a SQLite implementation that commits both records in one database transaction, and failure-injection tests. In parallel, the legacy Core tool route must be isolated or routed through the single authorization boundary before any tool adapter is registered.

### Gates still open

- Transactional task/event persistence and recovery.
- Repository-level compare-and-swap across service instances/processes.
- Handle-based no-follow filesystem access and race tests.
- Complete audit of every tool invocation route and authorization bypass.
- Durable approval history and universal pause/emergency-stop enforcement.
- Unity runtime composition, licensed Editor compile, Windows player build/launch and GUI acceptance.

The repository is not release-ready. The two latest CI checks do not close these architecture/security gates.


## Follow-up verification pass 5 — 2026-12-20 16:55 UTC

**Verified branch head before this documentation update:** `ce9ef353d65ebf74724ca8080772802083a8845e`.  
**Main:** remains at `6aa4cc064b8b2f335c1c4ea459295c5b1f297632`; not modified.

### Fresh CI evidence

- Core CI run [50641827081](https://github.com/medi-pok/ultron/actions/runs/50641827081) completed successfully. Its uploaded TRX artifact was downloaded and inspected: **55 executed, 55 passed, 0 failed, 0 skipped/not executed**.
- ULTRON Validation run [50641827130](https://github.com/medi-pok/ultron/actions/runs/50641827130) completed successfully with all three jobs:
  - Core tests (.NET 10).
  - Godot 4.8 headless build (.NET 10).
  - Windows x64 export and startup smoke test on Windows Server 2022.
- The Windows job ran the existing Godot export script, confirmed the generated project assembly loaded, launched the exported executable in headless mode and required it to remain alive for eight seconds (or exit normally). It uploaded the Windows artifact **ultron-windows-x64** (77,002,600 bytes; GitHub-reported SHA-256 `e81c8b3bd39af613de82ca20ee96a4a2a4ffa75cb4bd42c8446718734e37feee`) and diagnostics.
- These Windows/Godot results are not Unity 6 evidence. The separate `.github/workflows/unity-windows.yml` did not run for this documentation-only commit because its path filters were not matched. The Unity workflow still requires its license secrets before it can build and upload `ultron-unity-windows-x64`.

### Scope reaffirmed

The successful checks do not repair the pass-4 source findings. The application orchestration still performs task saves and event appends as separate calls; Infrastructure still contains an event journal but no concrete durable task repository/atomic task-event unit of work. The Core `TaskExecutionEngine` still dispatches role handlers directly, separately from `AuthorizedToolExecutionService`. Workspace access still opens files by path after validation, leaving a TOCTOU concern. Unity bootstrap/runtime composition remains incomplete.

### Process correction

Do not describe a successful Windows x64 export as a successful Unity player build. Report each engine and workflow separately: Core tests, Godot headless build, Godot Windows export/startup smoke, Unity portable staging, Unity Editor compilation, Unity player build, and GUI acceptance are distinct evidence gates.


## Full-repository audit pass 6 — 2026-12-20

**Audited branch head:** `ef91754bbccde3798504034fc1b0f235996934c4`.  
**Main:** `6aa4cc064b8b2f335c1c4ea459295c5b1f297632`; unchanged during this pass.

### Repository and governance inventory

- Enumerated the complete Git tree: **136 tracked paths**, with no GitHub tree truncation.
- Compared migration branch with main: **248 commits ahead, 0 behind**. This is a large integration surface, not a small isolated Unity patch.
- Repository metadata currently reports **public** visibility. The user previously expressed a preference for a private repository; visibility was not changed in this audit because repository-setting changes require explicit approval.
- Both `main` and `rewrite/unity-6-migration` currently report branch protection disabled. No required status checks or enforced review gate were returned. This creates a governance risk even though this work has not modified main.
- Five pull requests are currently open (#1, #4, #5, #6 and #7), including multiple overlapping desktop/CI tracks. Their base/head relationships and merge conflicts need reconciliation before any promotion. No PR was merged or changed during this pass.

### Additional source-level findings

1. **Domain task invariants are incomplete.** The Domain `WorkItem` constructor validates IDs, text, enum membership and non-negative counters, but it permits states that are semantically incomplete (for example, Assigned without an agent, Succeeded without a result summary, and Failed without a reason). `TaskStateMachine.Transition` checks only the transition graph; it does not validate the resulting state invariants. Centralize and test state-specific invariants before Domain is treated as the sole policy authority.
2. **Tool invocation objects are forgeable at the Application boundary.** `AuthorizedToolInvocation` has a public constructor and `IToolInvoker` is a public interface. The gateway is a convention, not a capability boundary enforced by construction. No production tool adapter/composition was found in this branch, so this is a latent bypass risk rather than proof of an active production tool exploit. Make authorized invocation construction internal or use an unforgeable authorization context, and add composition tests.
3. **Delegation setup is not failure-atomic.** `AgentDelegationCoordinator.ExecutePlanAsync` transitions the parent to Running and creates/assigns child tasks before entering the specialist-execution try/catch. A persistence/assignment exception partway through fan-out can leave a Running parent with a partial set of child tasks. Inspector task creation/assignment also occurs outside the later review execution try/catch. Add a durable orchestration boundary with rollback/compensation and tests for failures at each fan-out/review step.
4. **Failure text can disclose sensitive data.** Core execution and delegation paths persist exception messages in task block reasons. Exceptions from providers/adapters can contain request fragments, local paths or other sensitive details. Store stable error codes and sanitized operator-safe summaries; keep detailed diagnostics in a redacted local log.
5. **Domain transition invariants need stronger coverage.** `WithState` and the transition helper can construct terminal or assigned states without enforcing required metadata. Tests should cover every enum state, every allowed transition, forbidden transitions, required assignment identity, success result, failure reason, retry/attempt semantics and preservation/clearing of stale result fields.
6. **Unity project evidence remains only a shell.** The bootstrap explicitly displays `Runtime composition: NOT YET WIRED`. Its editor build method creates a one-scene smoke-test player; it does not compose the Application services, persistence, execution control, inference provider or UI. The package manifest is empty and there are no committed Unity-generated plugin assemblies or Unity Editor test assemblies. Portable staging checks source references and copies DLLs; it is not a Unity compilation result.
7. **CI security hardening is incomplete.** Workflows use floating major action tags (for example, `actions/checkout@v4`, `actions/setup-dotnet@v4`, `actions/upload-artifact@v4`, `game-ci/unity-builder@v4`) rather than reviewed immutable commit SHAs. Pin actions and verify downloaded toolchain artifacts. Unity credentials must remain in GitHub Secrets; never copy them into logs or documentation.
8. **Windows smoke-test scope is narrow.** The current Godot export script launches the executable with `--headless` and checks that it remains alive for eight seconds or exits normally. This is useful process-startup evidence, but it is not GUI acceptance, interactive feature validation, installer validation or Unity player validation.

### Current audit judgement

The branch has credible .NET Core test and Godot Windows export evidence, but is **not production-secure or Unity-release-ready**. Highest-priority blockers remain: atomic durable task/event persistence; a single enforced tool authorization boundary; race-resistant filesystem operations; complete task/delegation state invariants and failure handling; Unity runtime composition and licensed editor/player validation; and repository governance/PR reconciliation.

### Scope limitation and next audit work

This pass inventoried the complete Git tree and reviewed the critical security, orchestration, persistence, inference and Unity integration paths. It is not yet a claim that every line in all 136 paths has received manual line-by-line review. Continue with the remaining Core/UI, build scripts, all tests, workflow YAML, dependency/license inventory and every open PR diff before calling the full audit complete. No source-code repair was made in this pass; changes to repository visibility or branch protection were deliberately not attempted.


### Open pull-request reconciliation findings

The open PR inventory contains #1, #4, #5, #6 and #7. Their changed-file lists show substantial overlap:
- PR #1 and PR #4 both touch the Core execution engine, delegation, execution control, task orchestrator, inference provider and related tests.
- PR #4, #5, #6 and #7 overlap on CI/build scripts and workflow configuration.
- PR #5 and #7 both modify the desktop UI and validation workflows.
- PR #7 adds a large isometric-world/asset track while PR #4 carries the bounded execution integration.

PR #1 currently reports `mergeable: false`; PR #4, #5, #6 and #7 report mergeable at the time inspected. These are GitHub mergeability snapshots, not a code review or passing-check result. Do not merge or close any PR as part of this audit. Before promotion, choose one authoritative integration path, identify superseded PRs, compare their complete patches against the migration branch, and resolve duplicated/conflicting workflow and Core changes deliberately.
