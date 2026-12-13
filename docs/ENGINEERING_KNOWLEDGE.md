# ULTRON Engineering Knowledge Workflow

This document defines how project knowledge is divided between source, Graphify and Markdown.

## Three complementary layers

### 1. Graphify — engineering knowledge base
Use Graphify for durable, searchable engineering context:
- Architecture decisions and their rationale.
- Cross-cutting constraints and security boundaries.
- Important implementation gotchas.
- Why a design was chosen or rejected.
- Code graph navigation, call relationships, dependency impact and test discovery.

Typical sequence:
1. `recall` relevant memories before touching code.
2. Inspect current source and use `query_graph` / `graphify_node` to locate implementation.
3. Use `graphify_impact` and `graphify_tests_for` before risky changes.
4. Implement and test.
5. Use `remember` for durable decisions or newly discovered project-wide constraints.

Graphify is not a substitute for the checked-out repository. Its index may be stale, incomplete or based on static analysis. Verify source and runtime behavior.

### 2. AGENTS.md — instructions for coding agents
Keep stable, repository-wide working rules in the root `AGENTS.md`:
- Architecture boundaries.
- Required pre-edit and test workflow.
- Security and autonomy boundaries.
- Evidence/reporting standards.
- Graphify recall/remember expectations.

Do not put daily progress logs here.

### 3. docs/ULTRON_STATUS.md — current state
Keep volatile project state here:
- Current phase and milestone checklist.
- Implemented versus planned capabilities.
- Build/test/runtime verification.
- Active blockers and next steps.
- Last updated date and relevant commit.

Update it whenever a milestone changes. Avoid claiming completion without reproducible evidence.

## Source of truth precedence
1. Current checked-out source and tests determine what is implemented.
2. Actual command/test/runtime results determine what is verified.
3. `AGENTS.md` defines contributor process and constraints.
4. `docs/ULTRON_STATUS.md` summarizes current project progress and evidence.
5. Graphify memories preserve decisions and rationale; Graphify graph results are navigation evidence, not runtime proof.

If these disagree, inspect the source, resolve the discrepancy, then update the relevant documentation/memory.

## Memory hygiene
- Save one self-contained durable fact per Graphify memory.
- Avoid secrets, personal data, temporary debugging output and speculative assumptions.
- Include dates or commit context when a decision is time-bound.
- Mark uncertainty explicitly.
- Prefer correcting/superseding old knowledge over treating stale notes as current.
