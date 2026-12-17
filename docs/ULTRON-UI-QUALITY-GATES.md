# ULTRON Command Center UI — 10-pass improvement record

## Goal
Replace the hand-drawn Node2D square visualization with a native Godot Control interface that behaves like a desktop AI operations console. Preserve the Core execution model and display real task/provider states only.

## The ten improvement passes
1. Inspiration and direction — deep navy surfaces, restrained cyan accents, readable typography, and clear information hierarchy instead of decorative moving geometry.
2. Information architecture — Overview, Agents, Tasks, Models, Activity, and Settings navigation.
3. Layout system — native Godot Control containers, panels, margins, scrolling, and a minimum supported window size.
4. Visual system — consistent palette, panel treatments, role colors, status colors, spacing, and action styling.
5. Agent presentation — each registered specialist has a readable identity, role, task summary, and state label.
6. Operator workflow — task brief input, Plan and Delegate, Cancel Latest, Pause Dispatch, and Emergency Stop.
7. Truthful telemetry — counts, agent state, task lists, and events derive from TaskOrchestrator; configured inference is distinguished from verified connectivity.
8. Model clarity — show loopback provider configuration and explicitly list model-management capabilities that are not implemented.
9. Static quality audit — review event cleanup, cancellation, UI-thread event queueing, status consistency, and navigation.
10. Release gate — require Godot 4.8 Mono build, Windows x64 export, app launch, visual inspection at minimum size, and interaction checks before calling the UI validated.

## Implemented in this branch
- Control-based command-center layout and navigation.
- Dashboard, agents, tasks, models, activity, and settings pages.
- Task brief input connected to the existing Director workflow.
- Agent, task, and activity displays bound to current in-memory Core state.
- Pause, cancellation, and emergency-stop controls retained.
- Local llama.cpp configuration shown without displaying endpoint secrets.
- Project assembly identity set in project.godot.

## Not yet verified
This branch has not been built or launched in the user's Windows environment. The ten passes describe design and implementation gates; they are not ten successful runtime test runs. Execute the release gate in the target Windows environment before accepting this change.

## Explicitly out of scope
Real GGUF import/download, VRAM estimation, independent per-agent model processes, persistent cross-session memory, live internet research, and actual autonomous computer control. Decorative UI must not imply these are implemented.
