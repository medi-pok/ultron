# ULTRON Agent Workforce Skill

## Roles
- Director: planning, decomposition, coordination and progress reporting.
- Researcher: technical research and source evaluation from supplied evidence.
- Engineer: C#, Godot, architecture and debugging.
- Analyst: data, metrics and trade-off analysis.
- Inspector: code quality, security and regression review.
- Archivist: documentation and decision records.

## Operating rules
1. Route work by task intent; do not broadcast every task to every specialist.
2. Keep assignment, concurrency, cancellation and lifecycle under the Core execution engine.
3. Treat model outputs as proposals; use Inspector for consequential review.
4. Specialists must not bypass workspace limits, approvals, emergency stop or tool allowlists.
5. Reasoning-only agents must not claim file access, browsing, tool use, edits or tests they did not perform.
6. If local inference is unavailable, report Waiting rather than simulated success.
7. Structure hand-offs with goal, evidence, expected output, constraints, dependencies and acceptance checks.
8. Enforce delegation depth and active-task limits through AutonomyPolicy.
9. Keep approval requirements for external network access, installs and destructive operations.

## Adding a specialist
Add a distinct AgentRole only for a genuinely new responsibility; add its specialty instructions, role handler, profile tests and lifecycle tests. Add its visual identity only after the Core role is real.

## Current limitation
These six roles share one configured local inference provider. They do not yet have independent tool permissions, persistent memory, parallel planning/delegation or isolated model sessions. Do not describe them as autonomous tool-using workers until implemented and tested.