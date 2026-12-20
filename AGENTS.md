# ULTRON — Agent Instructions

This is the shared operating contract for AI and human contributors. Read it before inspecting or changing project files.

## 1. Project identity

ULTRON is an offline-first Windows desktop command center for coordinating six specialist AI roles. Its long-term target includes local inference, bounded collaboration, durable memory, evidence-backed self-audit and an interactive 3D office.

- Existing desktop: Godot 4.8 .NET (Mono).
- Existing Core and llama.cpp adapter: C# / .NET 10.
- Migration target: Unity 6.7 LTS, Editor 6000.7.x, stable Mono backend.
- Persistence target: SQLite for tasks, events, approvals and memory; SQLite Infrastructure source exists, but durable runtime composition is not verified.
- The 14B target is the total installed model-library parameter budget, not a promise to load 14B parameters simultaneously.

The repository `medi-pok/ultron` is the source of truth. Verify live branch, source and checks before relying on prior status notes.

## 2. Read before acting

1. Read this file and `README.md`.
2. Read relevant architecture, roadmap, audit and feature documents.
3. Inspect the actual target branch, source and tests.
4. Check open pull requests and recent CI/review results when relevant.
5. Record assumptions and distinguish source evidence from plans.

Prefer small, complete changes. Preserve validation, safety boundaries, accessibility, error handling and compatibility. Add focused regression tests for non-trivial behavior.

## 3. Current repository state

Last verified 2026-12-20, approximately 16:55 UTC:

- Active task branch: `rewrite/unity-6-migration`.
- Latest verified branch head before this documentation refresh: `ce9ef353d65ebf74724ca8080772802083a8845e`. Core CI run `50641827081` passed 55/55 Core tests (TRX inspected); ULTRON Validation run `50641827130` passed all three jobs. Re-check branch HEAD before each write.
- Existing desktop source remains Godot 4.8 .NET; Core and llama.cpp adapter remain .NET 10.
- A Unity project shell exists at `Unity/ULTRON.Unity`. The portable Domain and Application projects target `netstandard2.1` / C# 9, and CI stages their assemblies as Unity plugins. This is not proof of Unity Editor compilation or a working Windows player.
- GitHub Actions Core CI run `50614004880` passed **55 Core tests and 25 portable Domain/Application/Infrastructure tests**, zero failures and zero skips. A concurrent-assignment regression confirms only one assignment can win for a task within one orchestration-service instance. The new unknown-agent, removed-agent, symbolic-link, invalid-status, successful-summary and null-executor regression tests are included.
- Unity Portable Integration run `50614004777` passed all seven job steps: 25 portable tests, Application build, assembly staging and bootstrap reference checks.
- Unity Windows Player workflow YAML defects were corrected. Run `50614004850` passed the portable preflight, assembly build/staging and license-gate steps. The actual Unity player build and upload steps were skipped because `UNITY_LICENSE` was not configured. The latest editor build-path hardening is therefore source-reviewed but not executed in Unity.
- Fresh ULTRON Validation run `50641827130` independently passed the Godot 4.8 headless build and Windows x64 export/startup smoke test. The Windows artifact was 77,002,600 bytes (SHA-256 `e81c8b3bd39af613de82ca20ee96a4a2a4ffa75cb4bd42c8446718734e37feee`). This is Godot evidence, not Unity evidence.
- The full Unity player build, Unity runtime composition, Windows player launch and GUI acceptance remain unverified. The build-method path change has not been exercised by a Unity Editor build.

## 4. Architecture and product rules

- Keep domain/application logic independent of Godot, Unity, UI, SQLite and model-provider types.
- Put external systems behind narrow interfaces/adapters.
- Keep model weights and user data outside Git.
- Do not conflate the six runtime specialist roles with the 12 engineering/workforce role definitions.
- The portable Domain task model is authoritative. Core's legacy `WorkItem` record remains a compatibility DTO; do not add independent lifecycle rules to it. Convert at explicit boundaries and delegate validation/transitions to Domain.
- Core events are process-local and non-durable. The Godot desktop currently reads task snapshots and the legacy task-change notification; it is not subscribed to the versioned Core event publisher.
- The office is a projection of real task state, never the source of truth.
- Ambient persona motion is decorative. Do not label it task-driven navigation or collaboration.
- Do not claim local inference works until a real GGUF model completes an end-to-end test on the target platform.
- The “Luna-level intelligence” goal is a product aspiration, not a capability currently implemented or measured.

## 5. Branching and Git workflow

- Do not commit directly to `main`.
- Work only on the user-designated branch or a narrowly scoped task branch from the correct base.
- Inspect branch ancestry and open PRs before writing.
- Do not force-push, delete branches, merge PRs, approve PRs, publish releases or change repository settings without explicit approval.
- Fetch a file's latest contents and blob SHA before updating it.
- Report exact branch, commit, changed files and checks.

## 6. Safety, privacy and permissions

- Work only inside the explicitly approved ULTRON repository/workspace.
- Do not install software, alter system settings, run destructive commands or access unrelated applications without explicit approval.
- Do not launch cloud compute, start Kaggle jobs or make external service changes without explicit approval.
- No unrestricted shell execution. Future tool capabilities must be explicitly allowlisted and path-validated.
- Never expose, request, commit or log passwords, API keys, tokens, cookies or private datasets.
- Use least privilege and back up user data before approved migrations or destructive changes.
- Keep an auditable record of actor, task, files changed, checks run and outcomes.
- A stop request halts new dispatch. Report accurately whether running work was actually cancelled.

## 7. Agent execution truthfulness

A documented role is not a running agent. A worker may be labelled **running** only when a real process has accepted a task and provides a current heartbeat/status event.

- **Planned:** described but not implemented.
- **Implemented:** source/configuration exists.
- **Tested:** a named check actually ran and passed.
- **Blocked:** a specific dependency, defect or approval prevents progress.
- **Running:** a real worker is executing and reporting current evidence.
- **Unknown/Stale:** no reliable current heartbeat/state is available.

Never invent agent activity, tool calls, test results, Kaggle sessions, installer outputs or Windows validation.

## 8. Verified repair skills and regression lessons

Apply these patterns to future work; they are based on changes and checks observed in this repository, not generic promises:

1. **Portable dependency direction:** Domain has no engine/storage dependency. Application references Domain and targets `netstandard2.1` / C# 9. SQLite belongs in Infrastructure, which references Application. Do not add SQLite packages to Domain or Application.
2. **Unity plugin staging:** build Domain and Application for `netstandard2.1`, stage both DLLs under `Unity/ULTRON.Unity/Assets/Plugins/ULTRON/`, and validate the bootstrap imports. A grep/staging workflow is only a portable integration check; exact Unity Editor compilation and player startup are separate gates.
3. **One task policy authority:** Core's compatibility `TaskStateMachine` and `WorkItem.Create` delegate to Domain. Keep all new validation and transition policy in Domain; eliminate the duplicate Core record only after every caller and compatibility contract has been migrated.
4. **Typed file arguments:** `file.read` / `file.write` must use `WorkspaceFileArguments`, fixed risk classes and an authorization target matching the typed relative path. Reject free-form input for file tools. Never treat caller-supplied text as an authorized path.
5. **Authorization is execution-time:** capability allow-lists, workspace resolution and approval checks must run at the central execution gateway immediately before dispatch. A declared role or interface alone does not enforce permissions.
6. **Filesystem caveat:** checking reparse points and resolving a path twice reduces obvious traversal/link attacks but does not eliminate time-of-check/time-of-use races. Do not call this race-safe until the platform adapter uses handle-based, no-follow operations (or an equivalently strong OS-specific design) and adversarial tests prove it.
7. **Agent identity:** a non-empty agent ID is not proof that an agent exists. Task assignment and execution must query a mandatory agent directory; reject unknown identities and re-check immediately before execution. Never make this dependency optional or silently bypass it.
8. **Failure finalization:** executor exceptions and cancellation races must leave a persisted terminal task state and matching event, using a non-cancelled token for finalization after execution has begun.
9. **CI diagnosis:** when a workflow run has zero jobs and the registered workflow name falls back to its path, investigate workflow parsing/registration before runner steps or secrets. A colon followed by a space in a plain YAML `run:` scalar can invalidate the workflow; use a block scalar or quote the entire command. When generating YAML through APIs, verify that block scalars contain actual newline characters, not literal backslash-`n` text. Preserve failure evidence.
10. **Cross-language escaping:** when generating C# source through a JavaScript template or JSON transport, inspect the committed source line and let CI compile it. Over-escaping a JSON string literal can produce `\\` tokens in C# and fail compilation; do not count a successful file write as a code check.
11. **Executor contracts:** successful executor results must include a non-empty summary. Treat a null executor result as an execution failure and persist a failed state/event; do not leave the task marked Running.
12. **Domain enum validation:** validate enum values at Domain construction boundaries. Undefined task statuses should fail immediately rather than creating objects that no state transition can handle.
13. **Unity build paths:** derive project-relative output paths from `Application.dataPath`/the project root, not the editor process working directory. The source edit is present; the Unity build method itself remains unexecuted until the license gate is satisfied.
14. **Task concurrency:** serialize assignment and execution per task within a service instance, and re-read authoritative state after acquiring the gate. This prevents same-instance duplicate dispatch; a production repository still needs optimistic concurrency/compare-and-swap across multiple service instances or processes.
15. **xUnit analyzer compliance:** use `Assert.Single(collection)` rather than `Assert.Equal(1, collection.Count)` for collection cardinality; analyzers are enforced as build errors.\n16. **Engine-specific CI evidence:** never report a Godot export/startup smoke test as a Unity player build. Verify the workflow file, job names, actual executed steps and uploaded artifact identity before assigning engine/runtime status.

## 9. Testing and reporting

- Read implementation and tests before editing.
- Add regression tests for each fixed defect.
- Run checks supported by the environment and report exact commands/results.
- Separate Core CI, portable Unity validation, Unity Editor compilation, Unity Windows player build, Godot headless build, Windows export, interactive GUI testing, installer testing and real model inference.
- Preserve failing evidence. If a check cannot run, say **not run** and why.
- A .NET 10 test pass or portable assembly staging pass does not prove Unity compatibility or Windows runtime correctness.

## 10. Documentation maintenance

Keep these aligned with source and live CI:

- `README.md`: user-facing overview and verified status.
- `docs/ARCHITECTURE.md`: component boundaries and implementation facts.
- `docs/ROADMAP.md`: actionable work and honest statuses.
- `docs/AUDIT-2026-12-11.md`: historical audit evidence; preserve dated history.
- `docs/AGENT_TEAM.md`: role ownership and actual execution status.
- `docs/AGENT_COMMAND_CENTER.md`: event contract and desktop connection status.
- `docs/KAGGLE_OPERATOR.md`: integration state and approvals.
- `docs/DECISIONS/`: accepted decisions; do not silently rewrite them. Add an ADR for material changes.

## 11. Completion report

State what changed, branch/commit, checks actually run, remaining blockers and any approval needed. Do not claim work continues in the background unless a real persistent worker or automation has been configured and verified.
