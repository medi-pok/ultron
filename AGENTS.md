# ULTRON — Agent Instructions

This is the shared operating contract for AI and human contributors. Read it before inspecting or changing project files.

## 1. Project identity

ULTRON is an offline-first Windows desktop command center for coordinating six specialist AI roles. Its long-term target includes local inference, bounded collaboration, durable memory, evidence-backed self-audit and an interactive 3D office.

- Existing desktop: Godot 4.8 .NET (Mono).
- Existing Core and llama.cpp adapter: C# / .NET 10.
- Migration target: Unity 6.7 LTS, Editor 6000.7.x, stable Mono backend.
- Persistence target: SQLite for tasks, events, approvals and memory; not implemented.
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

Last verified 2026-12-20:

- Active task branch: `rewrite/unity-6-migration`.
- Latest code/test baseline before the current source/config audit fixes: `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`. The live branch contains later source/config/documentation changes; inspect its current head and CI.
- Existing source remains a Godot 4.8 .NET application with .NET 10 Core and llama.cpp adapter.
- Unity migration is still planning and compatibility-audit work. No Unity project, Unity compilation, player build or runtime is verified.
- GitHub Actions Core CI run `50570972051` passed 54 tests on code/test commit `ebb134eab0558f78c0ca9b1e74ca2f644a9a4e79`. This validates the .NET 10 Core/test suite only; later source changes require a fresh run.
- The second-pass compatibility audit found C# 11/12 syntax and API dependencies that must be ported before Unity Mono can consume the Core.
- No claim is made here about current PR status or the result of later CI runs; re-check GitHub.

## 4. Architecture and product rules

- Keep domain/application logic independent of Godot, UI, SQLite and model-provider types.
- Put external systems behind narrow interfaces/adapters.
- Keep model weights and user data outside Git.
- Do not conflate the six runtime specialist roles with the 12 engineering/workforce role definitions.
- Core events are process-local and non-durable. The desktop currently reads task snapshots and the legacy task-change notification; it is not subscribed to the Core event publisher.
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

## 8. Testing and reporting

- Read implementation and tests before editing.
- Add regression tests for each fixed defect.
- Run checks supported by the environment and report exact commands/results.
- Separate Core CI, Godot headless build, Windows export, interactive GUI testing, installer testing, Unity compilation and real model inference.
- Preserve failing evidence. If a check cannot run, say **not run** and why.
- A .NET 10 test pass does not prove Unity compatibility or Windows runtime correctness.

## 9. Documentation maintenance

Keep these aligned with source and live CI:

- `README.md`: user-facing overview and verified status.
- `docs/ARCHITECTURE.md`: component boundaries and implementation facts.
- `docs/ROADMAP.md`: actionable work and honest statuses.
- `docs/AUDIT-2026-12-11.md`: historical audit evidence; preserve dated history.
- `docs/AGENT_TEAM.md`: role ownership and actual execution status.
- `docs/AGENT_COMMAND_CENTER.md`: event contract and desktop connection status.
- `docs/KAGGLE_OPERATOR.md`: integration state and approvals.
- `docs/DECISIONS/`: accepted decisions; do not silently rewrite them. Add an ADR for material changes.

## 10. Completion report

State what changed, branch/commit, checks actually run, remaining blockers and any approval needed. Do not claim work continues in the background unless a real persistent worker or automation has been configured and verified.
