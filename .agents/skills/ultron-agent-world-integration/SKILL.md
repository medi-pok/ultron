---
name: ultron-agent-world-integration
description: Connect ULTRON's real task lifecycle to its Godot isometric world without giving the renderer execution authority.
---

# ULTRON Agent-World Integration Skill

## Purpose
Use this workflow when connecting Core agents and tasks to Godot character presentation.

## Architecture rules
- Core remains authoritative for agent identity, task assignment, lifecycle, cancellation and approval.
- World/UI code is a read-only projection. It must never submit, assign, execute, approve or cancel tasks.
- Consume immutable snapshots; never enumerate mutable Core collections while drawing.
- Core events may arrive on worker threads. Queue state changes and apply them on Godot's main thread in Process.
- Dispose event subscriptions when the scene exits.
- One agent may have more than one task over time. Define deterministic active-task selection; do not let an old terminal task override a newer active task.
- Character destinations are presentation metadata mapped from agent role/department. Movement is interpolated and does not affect task execution.
- A task's Assigned state means travelling; Running means working; Waiting and NeedsApproval remain visibly distinct; terminal states return the worker to idle while preserving the last result in the inspector.
- Never show simulated success. A worker may animate only according to actual Core lifecycle state.

## Implementation sequence
1. Read the current Core contracts, orchestrator, task state machine, desktop scene tree and CI scripts.
2. Add a pure Core projection with no Godot dependency.
3. Unit-test every status mapping, multiple tasks, disposal and event ordering.
4. In Godot, poll/consume the latest projection snapshot on the main thread.
5. Move workers toward role-specific department anchors; interpolate with delta and clamp speed.
6. Add a selected-worker inspector driven by the same snapshot.
7. Test with synthetic lifecycle transitions in unit tests; do not call a real model or network service.
8. Run the repository's pinned Windows validation workflow and inspect screenshots/logs.

## Safety and compatibility
- Preserve pause/resume, emergency stop, approval gates and existing execution handlers.
- No new network access, software installation, model download or external service.
- Use Godot 4.8 .NET/C# APIs. Do not copy JavaScript Canvas2D examples from generic isometric guides.
- Do not merge to main without explicit approval.

## Completion evidence
Report exact commits, tests, CI job and artifact links. Separate implemented, tested, visually inspected and still-unverified work.
