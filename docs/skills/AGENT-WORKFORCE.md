# ULTRON Agent Workforce Skill

## Workflow
1. A Director receives a parent task and uses the configured inference provider to create a strict JSON plan.
2. The planner may select only registered specialist IDs and may not select Director or Inspector.
3. The coordinator validates the plan, policy limits, agent roles and parent task state before creating child tasks.
4. Specialist tasks run through TaskExecutionEngine, which enforces MaxActiveTasks, pause/resume and emergency-stop cancellation.
5. If any specialist fails, waits, needs approval or is cancelled, the parent reflects that blocker and Inspector review is skipped.
6. If all specialists succeed, an Inspector task receives their summaries and performs a reasoning-only review.
7. The parent succeeds only after Inspector succeeds.

## Specialist responsibilities
- Director: planning, decomposition, coordination.
- Researcher: source evaluation and technical research from supplied evidence.
- Engineer: C#, Godot, architecture and debugging.
- Analyst: metrics, data and trade-offs.
- Inspector: quality, security and consistency review.
- Archivist: documentation and decision records.

## Safety and truthfulness
- Delegation does not grant tools or file permissions.
- Current inference handlers reason only over supplied context.
- No unapproved network, shell, installation or destructive file actions.
- Reject unknown agent IDs, empty plans, excessive task counts and invalid JSON.
- Keep the existing execution concurrency limit and approval gates.
- Never report an agent as having inspected files, run tests or used external sources unless that action actually occurred.

## Current limitations
The planner uses one configured local inference provider. Specialist handlers are role-specific prompts over that provider, not isolated models or tool-using sandboxes. The current plan is one-level fan-out followed by Inspector review; recursive subdelegation and persistent agent memory are not implemented.
