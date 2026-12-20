# Security and Architecture Audit — 2026-12-20

**Branch:** `rewrite/unity-6-migration`  
**Scope:** Core orchestration, inference boundary, workspace policy, event lifecycle, CI, and Unity migration foundation.  
**Status:** Source review completed for the listed boundaries; remediation is staged, not a security certification.

## Inspiration and architecture direction

ULTRON should use a small, portable domain/application kernel with explicit ports. Unity is a presentation host, not the owner of task state or safety policy. Infrastructure adapters must be replaceable and independently testable. No persona animation or activity display may claim work that the orchestration layer has not recorded.

## Findings

| Priority | Area | Finding | Required control |
|---|---|---|---|
| Critical before tool execution | Tool authorization | `AgentProfile.AllowedToolIds` is metadata today. No production tool runner exists, so no current runner bypass was observed. | Every future tool invocation must pass a centralized capability check: agent allowlist, workspace scope, risk tier, approval state, and emergency-stop state. Deny by default. |
| Critical before filesystem tools | Workspace boundary | `workspace/README.md` documents the intended workspace but does not implement an OS sandbox or path enforcement. | Canonicalize paths, reject traversal/reparse-point escapes, enforce allowed roots at the adapter boundary, and test symlink/junction cases. |
| High | External actions | Approval policy exists as configuration, but there is no production tool adapter enforcing network/install/destructive-operation approvals. | Do not add external-action tools until an approval ledger and policy gate are implemented and tested. |
| High | Persistence and audit | Task/event history is process-local; durable audit records, retention controls and tamper-evident provenance are absent. | Add SQLite-backed append-only event records, schema versioning, retention/deletion policy and secret redaction before claiming durable memory. |
| High | Inference network boundary | llama.cpp adapter is restricted to loopback HTTP and production constructs its own client with redirects, cookies and proxy disabled. Client injection is internal/test-only. | Preserve this boundary; add a real local redirect integration test and keep model server startup/download outside this adapter. |
| Medium | Event contracts | Versioned events exist, but public record construction can bypass factory validation and subscribers receive process-local delivery only. | Make invalid envelopes unrepresentable or validate at publisher ingress; define delivery ordering and failure semantics before persistence/IPC. |
| Medium | Concurrency | Task capacity, pause and emergency stop exist. Duplicate concurrent claims/re-entry and broader stress interleavings need tests. | Add atomic claim semantics and stress tests before introducing multiple worker processes. |
| Medium | Diagnostics | Diagnostics exist in CI; application logging and durable activity records are incomplete. | Add structured local logs with secret redaction, bounded storage and operator-visible export. |
| Medium | Supply chain | Build scripts download SDK/Godot artifacts and workflows use major-version action tags; artifact hashes are not pinned at download time. | Pin reviewed action SHAs and verify SHA-256 for downloaded installers, editor archives and export templates. |
| Medium | UI truthfulness | Godot UI uses snapshots/legacy callback and a bounded in-memory feed; personas are not event-driven navigation. | Subscribe UI to versioned application events; derive persona actions only from actual task lifecycle events. |

## Security invariants

1. Default deny for tools and external side effects.
2. Every tool request is authorized at execution time, not only when a task is planned.
3. Workspace scope is enforced by the filesystem adapter, not by prompt text.
4. Pause Dispatch prevents new work from starting; Emergency Stop remains latched for the session and cancels active work.
5. No credentials, tokens, or model weights are committed or emitted to logs.
6. A configured endpoint is not reported as connected until a real health check succeeds.
7. Task state, activity feed and persona animation must be derived from the same authoritative events.
8. Model output is untrusted input; it cannot grant itself capabilities or approve its own requests.

## Unity-compatible Core foundation started

New `Ultron.Domain` and `Ultron.Application` projects have been added with:
- `.NET Standard 2.1` target.
- Explicit C# 9 language version.
- No UnityEngine, filesystem, networking or .NET Core dependencies.
- Portable agent descriptors and immutable work-item/state-machine contracts.
- A small `IsExternalInit` compatibility shim for C# 9 record/init metadata.
- A separate .NET 10 test host for portable domain/application contract tests.
- Application ports for clock, task repository, event journal, inference gateway and tool authorization.
- Explicit risk categories and a denial decision contract; this is an interface contract only, not yet an enforcing production policy engine.

The legacy `Ultron.Core` remains the running implementation for now. The new domain types deliberately use the `Ultron.Domain` namespace; this avoids silently changing the existing runtime contracts before parity tests and adapters exist. The next migration step is to port behavior behind application-layer ports, then replace legacy types only after parity is demonstrated.

## Validation gates

- [x] GitHub Actions built `Ultron.Domain` against .NET Standard 2.1; 3 initial tests passed.
- [x] Portable domain tests passed in run `50578578085` (3 passed, 0 failed).
- [ ] Existing Core tests remain green.
- [ ] Unity 6.7 exact editor patch is installed/pinned and compiles a minimal assembly reference.
- [ ] Capability authorization and workspace path enforcement exist before any real tool adapter.
- [ ] Redirect integration test proves a loopback 3xx response is not followed.
- [ ] SQLite event persistence and retention policy pass restart/deletion tests.

## Current conclusion

The latest Windows/Godot CI success remains valid for the existing Godot prototype only. The portable domain scaffold is an initial migration foundation, **not** a completed Unity port. No Unity editor/player build, real GGUF inference, filesystem sandbox, production tool execution, durable memory or installer is claimed as verified.
