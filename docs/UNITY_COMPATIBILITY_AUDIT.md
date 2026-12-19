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
