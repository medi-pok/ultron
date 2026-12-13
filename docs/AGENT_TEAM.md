# ULTRON Agent Team

Status: architecture prepared; autonomous workers are not yet running.

## Roles

1. **Architect** — maps the codebase, defines interfaces, breaks work into bounded tasks, and resolves conflicts.
2. **Developer** — implements one approved task at a time on an isolated branch.
3. **UI/UX** — reviews Godot scenes, navigation, readability, and interaction consistency; owns UI-only changes.
4. **QA** — runs available automated checks, records reproducible failures, and verifies fixes.
5. **Build & Security** — reviews CI, packaging, dependencies, permissions, and secret handling.

## Coordination rules

- GitHub is the source of truth; the user's PC is not required for repository work.
- Each task must name its owner, scope, expected files, acceptance checks, and status.
- Workers must use separate branches or non-overlapping file ownership.
- No worker may merge directly into `main`; changes go through a pull request and checks.
- Never commit credentials, tokens, model weights, private datasets, or local user data.
- No unrestricted shell execution, software installation, destructive operations, or external network access without explicit approval.
- Keep an append-only activity record with task ID, actor, files changed, checks run, and outcome.
- A stop request must halt dispatch of new tasks and cancel supported running jobs.
- Report states precisely: **implemented**, **tested**, **planned**, or **blocked**. Never label a plan as a running agent.

## Initial work split

- Architect: inspect current Core/Desktop boundaries and publish a dependency map.
- Developer: take only a small, architect-approved Core task.
- UI/UX: inspect the existing Godot world and report UI gaps; do not edit Developer-owned files.
- QA: identify runnable tests and CI constraints; report what cannot be tested remotely.
- Build & Security: audit workflows and secret requirements; do not alter CI execution or enable external services without approval.

## Current limitation

The connected GitHub integration can read and modify repository content, create branches, and open pull requests. It does not provide persistent autonomous AI workers by itself. This document defines the team contract; a worker runtime and model/tool credentials must still be connected before agents can execute independently.
