# ULTRON — Agent Instructions

This file is the shared operating contract for ChatGPT, Claude, Codex and any other AI agent working on ULTRON. Read it before inspecting or changing project files.

## 1. Project identity

ULTRON is an offline-first Windows desktop environment for coordinating specialized AI agents inside a living 2D simulation.

- Desktop: Godot 4.8 .NET (Mono).
- Core: C# / .NET 10, independent of Godot and external adapters.
- Local inference target: llama.cpp with GGUF models.
- Persistence target: SQLite for tasks, events, approvals and memory.
- Product target: native Windows x64, with bounded autonomy and an honest operational dashboard.
- The 14B target is the total installed model-library parameter budget, not a promise to load 14B parameters simultaneously.

The repository `medi-pok/ultron` is the source of truth. Do not assume local files, unmerged branches or previous chat output are current until verified.

## 2. Read before acting

At the start of a task:

1. Read this file and `README.md`.
2. Read the relevant architecture, roadmap, audit and feature documents under `docs/`.
3. Inspect the actual target branch, current source and tests before proposing or changing code.
4. Check open pull requests and recent CI/review results when they affect the task.
5. Record assumptions and distinguish source evidence from plans or previous status notes.

Prefer the smallest complete change. Reuse existing patterns and dependencies. Avoid unnecessary abstractions, frameworks and packages. Preserve validation, security boundaries, accessibility, error handling and backward compatibility. Add focused regression tests for non-trivial behavior.

## 3. Current repository state

Last documented on 2026-12-13:

- Active documentation/agent-event branch: `feature/agent-team-kaggle`.
- Latest documentation commit on PR #2 branch: `d37c87478434f4c30bb5a758c3c519ee9d549e4c`. The event-system source/review baseline is commit `44f4a25934d0e6f281b25d791ab739e060466aea`; the newer commit changes Markdown documentation only. PR #2 is open and not merged.
- PR #2 contains a Core version-1 event envelope, process-local publisher and lifecycle event publication. CircleCI `core-tests` passed for that head.
- GitHub Actions `core-tests` failed for the same PR #2 head. Do not summarize CI as entirely green.
- Independent Graphify review found three P2 and one P3 event-system findings. Resolve them with regression tests before merging; see `docs/AUDIT-2026-12-11.md`.
- The Godot scene is still a visual prototype. Its six placeholder agents move decoratively; the UI is not connected to Core events or real worker execution.
- The 12 roles in `docs/AGENT_TEAM.md` are engineering/workforce definitions, not 12 running autonomous agents.
- No persistent worker runtime or Kaggle session is connected.
- SQLite persistence, production tool adapters, approval UI, durable event history, installer and Windows graphical acceptance remain incomplete.
- A separate open draft PR #1 on `circleci-project-setup` contains additional Core/inference work. It is not merged into the current branch. Never silently assume those files are present here.

Always re-check live GitHub state before relying on these branch/CI details; they can change after this file is updated.

## 4. Architecture rules

- Keep Core independent of Godot, SQLite, llama.cpp and UI types.
- Put external systems behind narrow interfaces/adapters.
- Keep model weights and user data outside Git.
- Do not conflate the six Core runtime role types with the 12 engineering roles.
- Treat the Core event publisher as process-local and non-durable until persistence and transport are implemented.
- The desktop world must be a projection of real task/agent events, never the source of truth.
- Never label decorative movement, mock data, a queued task or a disconnected role as active work.
- Do not claim local inference works until a real GGUF model has completed an end-to-end test on the target platform.

## 5. Branching and Git workflow

- Do not commit directly to `main`.
- Work on the user-designated feature branch or create a narrowly named task branch from the correct base.
- Inspect branch ancestry and open PRs before writing.
- Keep changes scoped to the assigned paths.
- Do not force-push, delete branches, merge PRs, approve PRs, publish releases or change repository settings without explicit approval.
- Prefer a reviewable pull request. Report the exact branch, commit, changed files and checks.
- Never overwrite a file without fetching its latest contents and blob SHA first.

## 6. Safety, privacy and permissions

The user's authorization boundaries are strict:

- Work only inside the explicitly approved ULTRON repository/workspace.
- No unrestricted access to Windows files or unrelated folders.
- Do not install software, alter system settings, run destructive commands or access unrelated applications without explicit approval.
- Do not perform external network actions, launch cloud compute or start Kaggle jobs without explicit approval.
- No unrestricted shell execution. Tool capabilities must be explicitly allowlisted and path-validated.
- Do not expose, request, commit or log passwords, API keys, tokens, cookies or private datasets.
- Use least privilege. Back up user data before any approved migration or destructive change.
- Keep an auditable record of actor, task, files changed, commands/checks run and outcomes.
- A stop request halts new dispatch. Report accurately whether running work was actually cancelled; cancellation may be cooperative.

## 7. Agent execution truthfulness

A documented role is not a running agent. An agent may be labelled **running** only when a real worker process has accepted a task and provides a current heartbeat/status event.

Use these states consistently:

- **Planned:** described but not implemented.
- **Implemented:** source/configuration exists.
- **Tested:** a named check actually ran and passed.
- **Blocked:** a specific dependency, defect or approval prevents progress.
- **Running:** a real worker is executing a task and reporting current evidence.
- **Unknown/Stale:** no reliable current heartbeat or state is available.

Never invent agent activity, tool calls, test results, Kaggle sessions, installer outputs or Windows validation.

## 8. Testing and reporting

- Read the tests and implementation before editing.
- Add regression tests for each fixed defect.
- Run only checks supported by the current environment and report exact commands/results.
- Separate Core CI, desktop smoke, Windows compilation, interactive GUI testing, installer testing and end-to-end model inference. One does not prove another.
- Preserve failing check evidence; do not hide or relabel failures.
- If a check cannot run, say **not run** and explain why.
- Keep documentation synchronized with actual code, PRs and CI results.
- Do not mark a roadmap item complete because it is merely designed, committed without tests, or described in chat.

## 9. Documentation maintenance

When changing the project, update only the relevant Markdown files, but keep these aligned:

- `README.md`: user-facing overview and verified current status.
- `docs/ARCHITECTURE.md`: stable component boundaries and implementation facts.
- `docs/ROADMAP.md`: actionable work with honest statuses.
- `docs/AUDIT-2026-12-11.md`: dated evidence and current review findings; preserve historical entries.
- `docs/AGENT_TEAM.md`: role ownership and whether work is only assigned or actually running.
- `docs/AGENT_COMMAND_CENTER.md`: event contract, UI status and acceptance criteria.
- `docs/KAGGLE_OPERATOR.md`: integration state, approvals and runtime safeguards.
- `docs/DECISIONS/`: accepted architectural decisions; do not silently rewrite an accepted decision. Add a new ADR when a decision materially changes.

Keep this file concise enough to be usable as the shared agent entry point. Add evidence links and dates when reporting external CI or review outcomes.

## 10. Completion report

At the end of each task, state:

1. What changed (paths and purpose).
2. Branch and commit/PR.
3. Checks actually run and their results.
4. Remaining blockers and unverified behavior.
5. Any approval needed for the next action.

Do not claim work continues in the background after the session unless a real persistent worker or automation has been configured and verified.
