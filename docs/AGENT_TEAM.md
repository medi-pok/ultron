# ULTRON Agent Team

**Status:** 12 engineering/workforce roles are documented as responsibility areas. They are not 12 autonomous agents or running processes. The application currently defines six runtime specialist profiles; no persistent independent worker runtime is connected.

## Team structure

### Coordination
1. **Chief Architect** — owns system map, module boundaries, interface contracts and integration decisions.
2. **Project Coordinator** — maintains the backlog, dependencies, priorities, acceptance criteria and evidence.

### Engineering
3. **Core Engineer** — owns portable domain/application logic, task lifecycle, orchestration, policies and tests.
4. **Desktop Engineer** — owns the existing Godot client and the planned Unity desktop migration.
5. **Inference Engineer** — owns provider-neutral inference, llama.cpp/GGUF boundaries, model compatibility and inference tests.
6. **Memory & Data Engineer** — owns SQLite schema/migrations, task/event storage, memory lifecycle and data integrity.
7. **Tools & Integrations Engineer** — owns safe capability adapters, external-service boundaries and permission enforcement.

### Quality and delivery
8. **UX & Accessibility Reviewer** — reviews navigation, keyboard use, readability, accessibility and visual consistency.
9. **QA Automation Engineer** — owns regression coverage, reproducible bug reports and acceptance evidence.
10. **Build & Release Engineer** — owns CI diagnosis, reproducible builds, packaging and installer verification.
11. **Security & Privacy Auditor** — reviews permissions, secrets, filesystem boundaries, network policy and audit logging.
12. **Documentation & Research Analyst** — maintains evidence-backed docs and records decisions, assumptions and unknowns.

## Current status by responsibility

| ID | Responsibility | Current evidence/status |
|---|---|---|
| A01 | Architecture | Godot baseline and Unity migration boundaries documented; compatibility blockers remain. |
| A02 | Coordination | Roadmap and acceptance gates maintained on `rewrite/unity-6-migration`. |
| A03 | Core | .NET 10 Core foundation plus portable Domain/Application task orchestration. Core CI run `50614004880`: 55 Core tests and 25 portable tests passed. Assignment and execution revalidate registered agent identity; per-task gates prevent same-instance duplicate assignment/execution. |
| A04 | Desktop | Godot UI/office prototype remains the existing desktop. Unity 6.7 project shell and portable assembly staging exist; Editor compile/player build/runtime composition remain unverified. Godot UI is not subscribed to the versioned Core event publisher. |
| A05 | Inference | Provider-neutral interface and loopback-only llama.cpp adapter source exist; real GGUF inference on Windows is unverified. |
| A06 | Memory & Data | SQLite event-journal adapter source is isolated in Infrastructure; durable task/event transaction composition, migrations and long-term memory are not verified. |
| A07 | Tools & Integrations | Typed workspace-file requests, a central authorization gateway, capability allow-list and approval checks exist in portable Application source. Production adapters, full route coverage and race-safe filesystem access remain unverified. Kaggle integration is design only. |
| A08 | UX & Accessibility | UI quality-gate history exists; real Windows GUI acceptance remains unverified. |
| A09 | QA | Core CI run `50614004880` passed 55 Core + 25 portable tests. Unity portable CI passed; Unity player build, Windows GUI and end-to-end inference tests remain. |
| A10 | Build & Release | Core, portable Unity and Unity Windows preflight workflows pass. Unity Windows preflight run `50614004850` passed; the player build step is license-gated and was skipped; Godot/Windows package acceptance must be checked per commit. |
| A11 | Security & Privacy | Capability/approval gateway and static symlink rejection have regression coverage. OS-level TOCTOU hardening, complete adapter-path review and durable approval enforcement remain release gates. |
| A12 | Documentation | README and migration/status documents refreshed; continue reconciling remaining historical documents. |

## Runtime roles are separate

The six application roles are:
- Director
- Researcher
- Engineer
- Analyst
- Inspector
- Archivist

They currently share the configured inference-provider architecture. They are not six separate model processes, and a role profile is not a running worker. The 12 responsibilities above are project ownership labels only.

## Work assignment rules

- One accountable owner per task.
- Record task ID, owner, objective, allowed paths, exclusions, acceptance checks, dependencies, branch, status and evidence.
- Parallel work is allowed only for disjoint file ownership or isolated branches.
- QA verifies changes independently; Security reviews sensitive boundaries; Build & Release verifies packaging.
- Integrate through pull requests. No role merges directly to `main`.
- Start with read-only investigation. Implement only after scope and checks are clear.
- GitHub is the source of truth; do not assume local files or previous chat output are current.

## Safety, privacy and stop controls

- Never commit credentials, tokens, model weights, private datasets or local user data.
- No unrestricted shell execution, software installation, destructive operations, external network access or remote compute without explicit approval.
- Keep file operations inside the explicitly approved ULTRON workspace.
- Maintain an auditable record of actor, task, changed files, checks and outcome.
- Report cancellation as requested versus confirmed.
- Use **planned**, **implemented**, **tested** and **blocked** precisely.

## Runtime limitation

Repository access can inspect and modify source; it does not provide persistent autonomous workers by itself. Independent execution requires a worker runtime, model/tool access, a task queue, permission enforcement, heartbeats and audit logging.

## Command Center delegation

See [AGENT_COMMAND_CENTER.md](AGENT_COMMAND_CENTER.md).

- **A13 — Core event foundation:** versioned envelope, process-local publisher, serialized orchestrator mutation/publication, subscriber isolation and bounded diagnostics are implemented.
- **A14 — Desktop event integration:** UI currently reads orchestrator snapshots and legacy task-change notifications; subscription to the versioned publisher remains planned.
- **A15 — QA:** basic publisher/order/failure/event-validation regression tests exist; Unity and cross-process delivery tests remain.
- **A16 — Security:** review redaction, tool permissions, approval enforcement and worker boundaries before enabling external tools.
- **A17 — Coordination:** keep docs aligned with the live branch and actual CI evidence.

These are backlog responsibilities, not active autonomous workers. Do not describe the Command Center as a live multi-process agent system until real worker events are connected and verified.
