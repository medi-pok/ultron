# ULTRON Implementation Plan — 2026-12-22

**Target branch:** `fix/desktop-persistent-orchestration`  
**Baseline commit:** `a715a609b2c145b1efbabad1edf040e13d512197`  
**Primary runtime:** Godot 4.8 / .NET 10  
**User-selected options:** A for all seven workstreams  
**Governance:** `main` remains untouched. No PR creation/merge/closure, release, visibility change, or branch-protection change without explicit approval.

## Delivery principles

- Work only on the target branch; re-check its head before each write.
- Keep model weights, credentials, user data, and generated databases out of Git.
- Bind local inference to loopback only. Do not follow redirects, use proxies, or silently fall back to remote inference.
- Deny tool execution by default. Authorization is checked at dispatch time; approval is never inferred from model output.
- Persist task state and its event atomically. Do not report durable history until restart/recovery tests pass.
- Drive desktop status and activity from authoritative events, not fabricated progress or animation.
- Keep Godot as the shipped host. Unity remains out of scope for this delivery.
- Every implementation change must be followed by audit, build/test, fixes, and a repeat validation cycle.

## Phase 0 — Baseline and guardrails

1. Confirm the active branch head and current `main` SHA before edits.
2. Inventory runtime composition, existing inference adapter, SQLite adapters, authorization ports, event publisher, and CI gates.
3. Add regression tests before changing behavior.
4. Preserve the existing successful Godot 4.8 and .NET test gates.

**Exit gate:** branch-only changes are confirmed; baseline test and workflow results are recorded.

## Phase 1 — Local llama.cpp server

1. Add a lifecycle supervisor for an already-installed local `llama-server` executable and a user-supplied GGUF file.
2. Use `ProcessStartInfo.ArgumentList` (never shell-concatenated command strings); validate executable/model paths and bind only to `127.0.0.1`.
3. Start with explicit port/model/context settings, poll a bounded health endpoint, surface sanitized diagnostics, and shut down the child process on app exit.
4. Keep the existing HTTP adapter's loopback, no-proxy, no-cookie, no-redirect constraints.
5. Add unit tests for invalid paths/configuration, startup failure, health timeout, process exit, cancellation, and clean disposal.
6. Add an opt-in Windows integration test that uses a locally installed server and model; CI must not download model weights.

**Exit gate:** a real local GGUF prompt/response is recorded as test evidence on Windows. Configuration alone is not proof of connectivity.

## Phase 2 — SQLite event journal

**Sequencing clarification:** SQLite adapters and task-mutation persistence are already present in this branch, and the desktop currently constructs the task-mutation adapter. This is existing code, not evidence that the full event-journal/recovery gate is complete. Retain the existing task persistence while Phase 1 is repaired and verified; do not expand or claim event-journal completion until the real local-inference gate and Windows export gate pass.

1. Select one canonical runtime persistence composition and database path.
2. Add explicit schema versioning/migrations and transaction boundaries.
3. Persist task mutation and matching event in the same transaction.
4. Load recoverable tasks and replay/read events after restart.
5. Add bounded retention policy and documented export/deletion behavior.
6. Test idempotency, rollback, concurrent access, migration, restart, corruption handling, and retention.
7. Ensure database/WAL files remain local and ignored by Git.

**Exit gate:** restart/recovery tests prove durable task and event history.

## Phase 3 — Central authorization gateway

1. Make one gateway the only route to tool adapters.
2. Enforce deny-by-default agent/tool capabilities, typed arguments, risk tiers, workspace boundary, current human approval, and emergency-stop state at execution time.
3. Prevent callers from forging authorized invocations or bypassing the gateway.
4. Re-check canonical paths immediately before filesystem dispatch; reject traversal and reparse-point/symlink escapes.
5. Record sanitized approval/denial audit events; never log credentials or raw sensitive inputs.
6. Add negative tests for forged requests, missing/expired approvals, unknown tools, path races, and emergency stop.

**Exit gate:** no production tool adapter is exposed without passing the gateway; adversarial authorization tests pass.

## Phase 4 — Event-driven Godot dashboard

1. Subscribe the desktop runtime to versioned Core events.
2. Marshal event delivery safely onto Godot's main thread.
3. Derive agent/task/activity views from authoritative state and event history.
4. Keep event ordering, subscriber failure handling, and bounded UI history explicit.
5. Add tests for event-to-view updates, ordering, cancellation, and subscriber failures.

**Exit gate:** UI updates reflect real task lifecycle events without periodic snapshot polling as the source of truth.

## Phase 5 — Godot runtime validation

1. Keep Godot 4.8 as primary; do not begin a Unity migration in this release.
2. Validate startup, task submission, pause/cancel/emergency stop, local inference, persistence recovery, and dashboard updates.
3. Preserve truthful UI status: configured, healthy, and inference-tested are distinct states.

**Exit gate:** automated Godot headless/export smoke tests pass; Windows GUI acceptance is recorded separately when available.

## Phase 6 — Portable Windows ZIP

1. Publish no release; build an internal portable x64 ZIP artifact on CI.
2. Include app binaries, runtime requirements, configuration example, licenses/notices, and setup instructions.
3. Exclude model weights, credentials, user database, logs, and temporary files.
4. Generate a manifest and SHA-256 checksum; verify extraction and first launch.

**Exit gate:** reproducible ZIP passes extraction and startup smoke tests.

## Phase 7 — Automated acceptance

- Run all unit and integration tests, static/security checks, Godot import/build/export, and package validation.
- Retain test logs, workflow links, artifact manifest, checksum, and known limitations.
- Keep the Windows GUI and real-model acceptance gates explicitly marked pending until actually executed.
- Do not merge or release without a separate explicit user approval.

## Current known constraints

- The existing llama.cpp adapter sends OpenAI-compatible requests to a loopback endpoint but does not start the server or load model weights.
- SQLite task-mutation and event-journal adapters exist; task mutation persistence is constructed by the desktop, but full event-journal composition, atomic task/event writes, and durable restart/recovery are not yet proven.
- A central authorization service exists in source; full production wiring and bypass-resistance still require verification.
- The desktop currently subscribes to the legacy task-changed callback; versioned event delivery is not yet its authoritative UI feed.
- Current CI evidence proves Core/Domain tests and Godot headless/export smoke tests, not real GGUF inference, full Windows GUI acceptance, or a packaged ZIP.
- The current working branch reports branch protection disabled. This plan does not change repository settings; avoid privileged operations and require explicit approval for any governance changes.
