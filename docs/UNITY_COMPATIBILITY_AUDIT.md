# Unity Compatibility Audit — Baseline Core

**Audited ref:** `rewrite/unity-6-migration`  
**Baseline commit:** `0806fa1bd483e6343e8697a6fefea862f2a86fc2`  
**Audit completed:** 2026-12-19  
**Scope:** All tracked source files in `src/Ultron.Core` and `src/Ultron.Inference.LlamaCpp`, plus their project files and the existing test project.

## Result

The existing Core is cleanly separated from Godot, but it is **not directly Unity 6.7-compatible as currently built**. Both runtime libraries target `net10.0`; Unity 6.7's documented default profile for the stable Mono backend is .NET Standard 2.1, and its documented C# language level for that profile is C# 9. The existing source uses several APIs and syntax features newer than that conservative target.

Do not import the current .NET 10 DLLs into Unity and do not switch production builds to experimental CoreCLR to avoid the port.

## Compatibility findings

| Existing construct | Seen in | Migration action |
|---|---|---|
| `net10.0` target framework | Core and llama.cpp adapter projects | Retarget portable libraries to `netstandard2.1` only after compilation proves the API surface. |
| C# record types | Inference contracts, agent profiles, events, task contracts, policy and work items | Keep only if compiler support is verified; add the required `IsExternalInit` compatibility type if needed. |
| C# 12 collection expressions (`[]`) | Event publisher, delegation, planner, orchestrator and state machine | Replace with explicit collection constructors/initializers for C# 9. |
| `ArgumentNullException.ThrowIfNull` and `ArgumentException.ThrowIfNullOrWhiteSpace` | Multiple Core files and inference adapter | Replace with explicit argument checks preserving exception types and parameter names. |
| `ObjectDisposedException.ThrowIf` | Execution control and llama.cpp provider | Replace with explicit disposed checks. |
| Non-generic `TaskCompletionSource` | Execution control | Use `TaskCompletionSource<bool>` and signal with `TrySetResult(true)`. |
| `Task.WaitAsync` | Execution control and execution engine | Replace with a cancellation-safe helper compatible with the target framework; retain cancellation semantics. |
| `System.Net.Http.Json` and `SocketsHttpHandler` | llama.cpp adapter | Verify exact package/API availability on target profile; prefer a small explicit JSON + HttpClient implementation if required. |
| Async/cancellation/event code | Core and adapter | Preserve cancellation propagation, bounded concurrency, safe event publication and disposal semantics with parity tests. |

The scan is a source-level compatibility audit, not a successful compile. It does not prove that every API is captured in the table.

## Recommended extraction

1. Keep domain and application code provider-neutral and free of Unity references.
2. Port `Ultron.Core` into separate Domain/Application assemblies with a conservative C# 9 + .NET Standard 2.1 surface.
3. Keep platform-specific infrastructure (local HTTP transport, persistence, file operations) behind interfaces. Port each adapter separately and verify it under Unity Mono.
4. Keep the existing .NET 10 test harness as an independent consumer of the portable assemblies where possible. Add a second Unity compilation gate so a passing dotnet test alone cannot imply Unity compatibility.
5. Preserve all current tests and add parity tests before changing execution-control internals.

## Behavior invariants that must not regress

- Pause prevents new work from acquiring an execution slot; it does not silently cancel work already running.
- Emergency stop is latched for the process session, releases paused waiters and cancels active execution.
- Task execution remains bounded by policy.
- Only registered agents and allowed roles can be assigned/delegated.
- Delegation depth and child-task count remain policy-limited.
- Inspector review remains a separate stage after specialist execution.
- Event subscriber failures cannot roll back committed task mutations.
- The local llama.cpp adapter must continue to reject non-loopback endpoints and must never start processes, download models or contact remote hosts.
- UI/scene state must be updated on Unity's main thread from real Core state, not fabricated animation progress.

## Gate before first Unity feature

The first code migration is accepted only when:
- Portable assemblies compile in the pinned Unity editor using the stable Mono backend.
- The original Core tests pass against the migrated implementation.
- New parity tests cover pause, emergency stop, cancellation, concurrency, delegation policy and event isolation.
- A minimal Windows x64 player launches and demonstrates the composition root without requiring a model server.

## Official references

- Unity 6.7 .NET profiles: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/overview-of-dot-net-in-unity/dotnet-profile-support
- Unity 6.7 scripting backends: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/scripting-backends/intro
- Unity 6.7 CoreCLR status: https://docs.unity.com/en-us/engine/6000.7/manual/programming-environment/scripting-backends/coreclr

## Follow-up verification corrections — 2026-12-19

A second source review corrected two overstatements from the initial conversational audit:

- **Emergency Stop status:** the current TaskExecutionEngine already links the latched emergency-stop token and transitions a running task to Cancelled when its handler observes cancellation. The earlier claim that this path necessarily marks the Director task Failed was incorrect. Delegation now also cancels sibling specialist tasks when any specialist returns a non-success status, avoiding unnecessary parallel work after failure, waiting, approval, or cancellation.
- **Handler role mismatch:** the engine indexes handlers by handler.Role and looks them up using the registered agent's role before invocation. A mismatched handler is therefore not selected through the normal engine path; this is not a demonstrated defect in the current implementation.
- **Tool allowlists:** AgentProfile.AllowedToolIds is currently metadata. There is no production tool-execution adapter in this branch, so enforcement is a required design gate for any future tool adapter, not a claim that an existing tool runner currently bypasses the allowlist.

The delegation sibling-cancellation and inference-role guard regression tests were executed by GitHub Actions Core CI on commit `d11e4bbad54b636c0298ddc5efef08e243298b9e`: **52 passed, 0 failed, 0 skipped**. The workflow completed successfully. This validates the .NET 10 Core/test build only; it does not validate Unity compilation, Windows packaging, or runtime behavior.

## Second-pass compatibility audit — 2026-12-20

The second pass inspected every tracked C# file under `src/Ultron.Core` and `src/Ultron.Inference.LlamaCpp`, both runtime project files, shared build properties, and the Core test project. It found additional blockers omitted from the first compatibility table. The earlier table was therefore incomplete and must not be treated as a complete C# 9 compatibility inventory.

### Additional language-version blockers

| Construct | Observed in | Required action for Unity C# 9 |
|---|---|---|
| C# 11 `required` members | `UltronEvent`, delegation assignments/results, task orchestration models, llama.cpp request DTOs | Replace with constructor validation or a C# 9-compatible initialization contract; do not simply remove validation. |
| C# 12 primary constructors | `InferenceTaskHandler`, `InferenceDirectorTaskPlanner`, `DirectorDelegationService` | Rewrite as conventional constructors and explicit fields/properties. |
| C# 12 collection expressions | `TaskOrchestrator`, `TaskStateMachine` | Replace with explicit array/list/dictionary initializers. |
| Record `with` updates and init-only properties | Domain contracts, `WorkItem`, events, orchestration | Decide whether to retain records with a verified compatibility shim or convert to immutable C# 9 classes; add equality/copy-semantics parity tests. |

### Additional API compatibility blockers

| API / dependency | Observed in | Required action |
|---|---|---|
| Generic `Enum.IsDefined<TEnum>` | `UltronEvent` | Use the non-generic overload after checking the enum type, or a C# 9-compatible explicit validation. |
| `ArgumentNullException.ThrowIfNull`, `ArgumentException.ThrowIfNullOrWhiteSpace` | Multiple Core and adapter files | Replace with explicit checks preserving parameter names and exception behavior. |
| `ObjectDisposedException.ThrowIf` | Execution control and adapter | Replace with explicit disposed checks. |
| Non-generic `TaskCompletionSource` | `ExecutionControl` | Use `TaskCompletionSource<bool>`; preserve asynchronous continuations and waiter release semantics. |
| `Task.WaitAsync` | `ExecutionControl`, `TaskExecutionEngine` | Implement/test a cancellation-safe .NET Standard 2.1-compatible wait helper; preserve cancellation and disposal races. |
| Cancellation-token overloads on `HttpContent.ReadAsStringAsync` / `ReadAsStreamAsync` | llama.cpp adapter | Verify against the exact Unity Mono profile/package set; use compatible overloads plus explicit cancellation if unavailable. |
| `System.Net.Http.Json`, `SocketsHttpHandler`, `System.Text.Json` | llama.cpp adapter | Verify exact assemblies/package versions under the pinned Unity Mono editor; do not assume .NET 10 runtime availability. |
| `net10.0` targets | Core and llama.cpp projects | Keep current .NET 10 test host separate; create and compile a Unity-consumable portable target before importing assemblies. |

### Audit corrections and remaining unknowns

- The migration plan's editor pin was inconsistent: it said Unity 6.7 LTS but gave `6000.6.x`. It is corrected to `6000.7.x`; an exact installed patch must still be selected and pinned in `ProjectVersion.txt` once the Unity project is created.
- The source inventory confirms C# 12 primary constructors in `InferenceTaskHandler`, `InferenceDirectorTaskPlanner` and `DirectorDelegationService`; C# 12 collection expressions in `TaskOrchestrator` and `TaskStateMachine`; and C# 11 `required` members in the audited model/DTO declarations. The first audit table did not list all of them.
- The Core and llama.cpp projects both still target `net10.0`; no portable retarget or Unity compile has been performed.
- The Unity compatibility matrix remains provisional until a minimal compile test is run inside the exact Unity 6.7 Mono editor. In particular, API availability for `SocketsHttpHandler`, JSON libraries, generic enum validation and cancellation overloads must be proven, not inferred from the .NET 10 build.
- No code was changed in this second pass. The only implementation-independent correction is documentation accuracy; the compatibility blockers above remain open work items. The previous 52-test CI result is still evidence for the .NET 10 Core only, not Unity compatibility.


## Third-pass API inventory additions — 2026-12-20

A further pass over the runtime source found additional .NET API surface that must be checked against the exact Unity Mono profile; the earlier compatibility tables were still not exhaustive:

| API / type | Observed in | Migration action |
|---|---|---|
| `IReadOnlySet<T>` | `AgentProfile.AllowedToolIds` | Replace with a verified .NET Standard 2.1 abstraction (for example `IReadOnlyCollection<T>`) or provide a carefully tested compatibility type. |
| `Stopwatch.GetElapsedTime(long)` | llama.cpp inference adapter | Replace with elapsed-time calculation using `Stopwatch.GetTimestamp()` and `Stopwatch.Frequency`, or verify an explicit compatible package. |
| `HttpRequestException.StatusCode` and the status-code constructor | llama.cpp adapter | Verify the property/constructor against the exact target profile; preserve status reporting with a compatible error contract if absent. |
| `System.Text.Json` / `System.Net.Http.Json` | llama.cpp adapter and Director planner | Pin explicit package versions compatible with the chosen Unity profile, or isolate serialization behind a tested adapter. |
| `Enum.GetValues<TEnum>()`, `Enumerable.Order()`, `Task.WaitAsync` | existing tests | Keep the .NET 10 test harness separate; replace newer APIs in any test code that must compile inside Unity EditMode/PlayMode. |

This list is an additional inventory, not a complete compatibility certificate. The exact Unity editor/compiler/runtime must remain the final authority. Search all source and transitive package APIs again during the actual port.

## Third-pass behavior review — 2026-12-20

- The specialist coordinator previously cancelled sibling tasks when a handler returned a non-success result, but an unexpected exception thrown by `TaskExecutionEngine.ExecuteAsync` did not cancel siblings immediately. This could leave sibling work running while `Task.WhenAll` waited. The coordinator now cancels the linked specialist token on both non-success results and exceptions.
- Regression tests `UnexpectedSpecialistExceptionCancelsRunningSibling` and `EmergencyStopAndDisposeCanRaceWithoutThrowing` passed in GitHub Actions run [50570972051](https://github.com/medi-pok/ultron/actions/runs/50570972051), which reported 54 passed, 0 failed, 0 skipped.
- The Godot UI reads orchestrator snapshots and the legacy `TaskChanged` callback. It does not subscribe to `IUltronEventPublisher`. Its activity feed is in-memory and retains ten entries.
- The 3D persona status labels reflect task snapshots, but persona movement remains ambient and is not task-driven navigation or collaboration.
- The llama.cpp provider's default-created `HttpClient` disables automatic redirects. The optional injected `HttpClient` is a trusted dependency-injection seam; callers supplying one must also disable redirects to preserve the loopback-only network boundary. This boundary needs an explicit test/contract before the adapter is treated as a general-purpose production component.
