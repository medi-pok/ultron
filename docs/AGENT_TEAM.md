# ULTRON Agent Team

Status: 12 engineering/workforce roles are documented. They are role definitions and task ownership rules, **not 12 autonomous agents or running processes**. No persistent worker runtime is connected.

## Team structure: 12 specialized roles

### Coordination

1. **Chief Architect** — owns system map, module boundaries, interface contracts, task decomposition and integration decisions. Does not implement feature code unless needed to unblock architecture.
2. **Project Coordinator** — maintains task board, dependencies, priorities, estimates, status and iteration summaries. Assigns exactly one accountable owner per task.

### Engineering

3. **Core Engineer** — owns `src/Ultron.Core`: domain types, task lifecycle, orchestration contracts, policy interfaces and unit-testable business logic.
4. **Godot Client Engineer** — owns `src/Ultron.Desktop`: scenes, nodes, UI wiring, world interactions and desktop presentation. Coordinates interface changes with Core Engineer.
5. **Inference Engineer** — researches and implements the provider-neutral local inference path, llama.cpp/GGUF integration, model loading boundaries and inference tests. No model weights in Git.
6. **Memory & Data Engineer** — owns persistence design and data access: SQLite schema/migrations, task/event storage, memory lifecycle and data integrity tests.
7. **Tools & Integrations Engineer** — designs safe tool/plugin adapters and external service boundaries. Network calls and credential use remain disabled until explicitly approved.

### Quality and delivery

8. **UX & Accessibility Reviewer** — reviews navigation, interaction clarity, keyboard support, readability and visual consistency. Produces findings first; UI changes are assigned to the Godot Client Engineer unless a separate UI task is created.
9. **QA Automation Engineer** — owns test strategy, regression cases, reproducible bug reports and automated test additions. Does not silently change production behavior to make tests pass.
10. **Build & Release Engineer** — owns CI diagnosis, reproducible builds, packaging, installer checks and release artifacts. Does not publish or deploy without approval.
11. **Security & Privacy Auditor** — reviews permissions, secrets, filesystem boundaries, network policy, dependency risks and audit logging. Reports findings; fixes are assigned to the relevant engineer.
12. **Documentation & Research Analyst** — maintains architecture/decision docs, evaluates technical options using primary sources and records evidence, assumptions and unresolved questions.

## Delegated work rules

| ID | Role | Deliverable | Current status |
|---|---|---|---|
| A01 | Chief Architect | Module map, dependency graph, top technical risks | Initial architecture documented; ongoing |
| A02 | Project Coordinator | Prioritized backlog, owners, acceptance criteria, blockers | Backlog documented; ongoing |
| A03 | Core Engineer | Core API and lifecycle implementation | Core foundation and process-local events implemented; event review findings open |
| A04 | Godot Client Engineer | Scene tree, input/navigation and runtime wiring | Visual prototype exists; Core events not connected |
| A05 | Inference Engineer | GGUF/llama.cpp integration and compatibility plan | Provider-neutral interface on this branch; separate adapter work in unmerged PR #1 |
| A06 | Memory & Data Engineer | SQLite persistence and migration plan | Planned; no persistent store |
| A07 | Tools & Integrations Engineer | Tool adapter and permission model | Planned; no unrestricted tools |
| A08 | UX & Accessibility Reviewer | Prioritized UX/accessibility findings | Review still required |
| A09 | QA Automation Engineer | Test inventory and regression coverage | Core tests exist; new event tests pass in CircleCI; additional review regressions needed |
| A10 | Build & Release Engineer | CI diagnosis and reproducible build checklist | CircleCI Core test passed on PR #2; GitHub Actions check failed; Windows release remains unverified |
| A11 | Security & Privacy Auditor | Threat/risk review and permissions checklist | Review still required before tool execution |
| A12 | Documentation & Research Analyst | Maintain evidence-backed project docs | This documentation update; ongoing |

## Work assignment rules

- One accountable owner per task; other roles may review or provide dependencies.
- Each task records: ID, owner, objective, allowed paths, excluded paths, acceptance checks, dependencies, branch, status and evidence.
- Parallel work is allowed only when file ownership is disjoint or changes are isolated in separate branches.
- The Chief Architect approves interface changes; the Project Coordinator tracks handoffs and blockers.
- QA verifies changes independently; Security reviews sensitive boundaries; Build & Release verifies packaging.
- Integration happens through pull requests. No role or agent merges directly into `main`.
- Start with read-only investigation. Implementation begins only after the task has a bounded scope and acceptance checks.
- GitHub is the source of truth; local PC access is not required for repository inspection or documentation work.

## Safety, privacy and stop controls

- Never commit credentials, tokens, model weights, private datasets or local user data.
- No unrestricted shell execution, software installation, destructive operations, external network access or remote compute runs without explicit approval.
- Keep all file operations inside the explicitly approved ULTRON workspace.
- Maintain an append-only activity record with task ID, actor, files changed, checks run and outcome.
- A stop request halts new task dispatch and cancels supported running jobs; report when cancellation cannot be confirmed.
- Report states precisely: **implemented**, **tested**, **planned** or **blocked**. Never label a design as a running agent.

## Runtime limitation

The GitHub integration can inspect and modify repository content and open pull requests. It does not provide persistent autonomous AI workers by itself. Independent execution requires a worker runtime, model/tool access, task queue, permission enforcement, heartbeats and audit logging.

## Live Command Center delegation

The synchronized animated + text dashboard is specified in [AGENT_COMMAND_CENTER.md](AGENT_COMMAND_CENTER.md).

- **A13 — Chief Architect + Core Engineer:** versioned event envelope, publisher interface and task lifecycle publication. Initial implementation is present and CircleCI Core tests passed on PR #2 head. Four independent review findings remain open.
- **A14 — Godot Client Engineer:** connect the Command Center layout, agent stations, state animations, task board and text feed. Not implemented; the current world is decorative.
- **A15 — QA Automation Engineer:** test event ordering, subscriber failures, duplicate delivery, reconnect/stale heartbeat behavior and consistent UI state mapping. Basic publisher tests exist; review-driven regression cases remain.
- **A16 — Security & Privacy Auditor:** review event/log redaction, export boundaries and approval-state handling. Pending.
- **A17 — Project Coordinator:** maintain status separating design, implemented, tested and blocked work. This document and the roadmap are the current status records.

These are backlog assignments, not active autonomous workers. Do not mark the dashboard live until real coordinator/worker events are connected and verified.
