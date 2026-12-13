# ULTRON Agent Team

Status: expanded team architecture documented; autonomous workers are not yet running.

## Team structure: 12 specialized agents

### Coordination
1. **Chief Architect** — owns system map, module boundaries, interface contracts, task decomposition, and integration decisions. Does not implement feature code unless needed to unblock architecture.
2. **Project Coordinator** — maintains task board, dependencies, priorities, estimates, status, and daily/iteration summaries. Assigns exactly one accountable owner per task.

### Engineering
3. **Core Engineer** — owns `src/Ultron.Core`: domain types, task lifecycle, orchestration contracts, policy interfaces, and unit-testable business logic.
4. **Godot Client Engineer** — owns `src/Ultron.Desktop`: scenes, nodes, UI wiring, world interactions, and desktop presentation. Coordinates interface changes with Core Engineer.
5. **Inference Engineer** — researches and implements the provider-neutral local inference path, llama.cpp/GGUF integration design, model loading boundaries, and inference tests. No model weights in Git.
6. **Memory & Data Engineer** — owns persistence design and data access: SQLite schema/migrations, task/event storage, memory lifecycle, and data integrity tests.
7. **Tools & Integrations Engineer** — designs safe tool/plugin adapters and external service boundaries. Network calls and credential use remain disabled until explicitly approved.

### Quality and delivery
8. **UX & Accessibility Reviewer** — reviews navigation, interaction clarity, keyboard support, readability, and visual consistency. Produces findings first; UI changes are assigned to the Godot Client Engineer unless a separate UI task is created.
9. **QA Automation Engineer** — owns test strategy, regression cases, reproducible bug reports, and automated test additions. Does not silently change production behavior to make tests pass.
10. **Build & Release Engineer** — owns CI diagnosis, reproducible builds, packaging, installer checks, and release artifacts. Does not publish or deploy without approval.
11. **Security & Privacy Auditor** — reviews permissions, secrets, filesystem boundaries, network policy, dependency risks, and audit logging. Reports findings; fixes are assigned to the relevant engineer.
12. **Documentation & Research Analyst** — maintains architecture/decision docs, evaluates technical options using primary sources, and records evidence, assumptions, and unresolved questions.

## Delegated first sprint

| ID | Agent | First deliverable | Dependency / boundary |
|---|---|---|---|
| A01 | Chief Architect | Module map, dependency graph, and top 10 technical risks | Read-only inspection first |
| A02 | Project Coordinator | Prioritized backlog with owners, acceptance criteria, and blockers | Uses A01 findings |
| A03 | Core Engineer | Core API and lifecycle gap report; propose one small safe implementation | Owns Core only |
| A04 | Godot Client Engineer | Scene tree, input/navigation, and runtime wiring report | Owns Desktop only |
| A05 | Inference Engineer | GGUF/llama.cpp integration plan and platform compatibility matrix | No downloads or model commits |
| A06 | Memory & Data Engineer | SQLite persistence design, migration plan, and data tests proposal | No schema changes before architecture review |
| A07 | Tools & Integrations Engineer | Tool adapter contract and permission model proposal | External calls disabled |
| A08 | UX & Accessibility Reviewer | Prioritized UX/accessibility findings with reproducible steps | Review-only in sprint 1 |
| A09 | QA Automation Engineer | Existing test inventory, gaps, and regression plan | Tests must reflect intended behavior |
| A10 | Build & Release Engineer | CI runner diagnosis and repeatable build checklist | No paid services or releases |
| A11 | Security & Privacy Auditor | Threat/risk review and secrets/filesystem/network checklist | Review-only; no secret handling |
| A12 | Documentation & Research Analyst | Update docs index and evidence-backed decision records | Cite primary technical sources |

## Work assignment rules

- One accountable agent per task; other agents may be reviewers or dependencies.
- Each task records: ID, owner, objective, allowed paths, excluded paths, acceptance checks, dependencies, branch, status, and evidence.
- Parallel work is allowed only when file ownership is disjoint or changes are isolated in separate branches.
- The Chief Architect approves interface changes; the Project Coordinator tracks handoffs and blockers.
- QA verifies changes independently; Security reviews sensitive boundaries; Build & Release verifies packaging.
- Integration happens through pull requests. No agent merges directly into `main`.
- Start with read-only investigation. Implementation begins only after the Architect defines a bounded task and acceptance checks.
- GitHub is the source of truth; the user's PC is not required for repository inspection or documentation work.

## Safety, privacy, and stop controls

- Never commit credentials, tokens, model weights, private datasets, or local user data.
- No unrestricted shell execution, software installation, destructive operations, or external network access without explicit approval.
- No real-world account actions or cloud compute runs without explicit approval and configured safeguards.
- Keep an append-only activity record with task ID, actor, files changed, checks run, and outcome.
- A stop request halts new task dispatch and cancels supported running jobs.
- Report states precisely: **implemented**, **tested**, **planned**, or **blocked**. Never label a plan as a running agent.

## Runtime limitation

The connected GitHub integration can read and modify repository content, create branches, and open pull requests. It does not provide persistent autonomous AI workers by itself. These 12 roles are delegated work definitions, not 12 running processes. A worker runtime, model/tool access, task queue, and secure credentials must be connected before they can execute independently.

## Live Command Center delegation

The synchronized animated + text dashboard is specified in [AGENT_COMMAND_CENTER.md](AGENT_COMMAND_CENTER.md). Add these tasks to the next implementation sprint:

- **A13 — Chief Architect + Core Engineer:** define and test the versioned agent/task event contract and state transitions.
- **A14 — Godot Client Engineer:** build the Command Center layout, 2D agent stations, state animations, task board, and text feed using clearly labelled demo data until real events are connected.
- **A15 — QA Automation Engineer:** test event ordering, duplicate delivery, reconnect/stale heartbeat behavior, and consistent UI state mapping.
- **A16 — Security & Privacy Auditor:** review event/log redaction, export boundaries, and approval-state handling.
- **A17 — Project Coordinator:** maintain a visible implementation status separating design, implemented, tested, and blocked work.

These are backlog assignments, not active autonomous workers. Do not mark the dashboard live until real coordinator/worker events are connected and verified.
