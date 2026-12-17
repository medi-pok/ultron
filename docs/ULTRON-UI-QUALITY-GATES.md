# ULTRON Command Center UI — ten iterative passes

## Goal
Replace the hand-drawn Node2D square visualization with a native Godot Control interface that behaves like a desktop AI operations console. Preserve the Core execution model and display real task/provider states only.

## Pass log

1. **Inspiration and direction** — reviewed current AI operations-console patterns: an at-a-glance workforce, visible task and approval states, an event trail, and restrained alerts. Chose deep navy surfaces, cyan accents, readable hierarchy, and no fictional performance metrics.
2. **Plan** — defined Overview, Agents, Tasks, Models, Activity, and Settings as distinct destinations.
3. **Build: desktop structure** — changed the main scene root from Node2D to Control and built a full-window container shell with a top bar, side navigation, and scrollable content.
4. **Build: visual language** — added consistent panel surfaces, spacing, typography, role colors, status colors, and rounded action controls.
5. **Build: agent workspace** — created six specialist cards whose labels come from the registered AgentProfile and the latest TaskOrchestrator records.
6. **Build: operator workflow** — added a real task brief input connected to the existing Director delegation service, plus Cancel Latest, Pause Dispatch, and Emergency Stop.
7. **Audit and debug** — static review found that the first Control child also needed full-rect anchors. Added the anchor explicitly, removed the old Node2D drawing path, and made the emergency-stop latch visibly disabled after activation.
8. **More inspiration and build** — added a five-stage Intake → Director → Specialists → Inspector → Completed strip. Counts are calculated from WorkItem records, including ParentTaskId and AssignedAgentId.
9. **Audit** — checked Core property and enum names against the repository sources; checked that UI event updates are queued across threads; checked that provider configuration is not mislabeled as verified connectivity; checked that unsupported model-management features are explicitly marked as not implemented.
10. **Test gate** — latest CircleCI status on the current branch reports Core tests as SUCCESS. Godot headless build and Windows x64 export are PENDING. The fresh Windows executable has not yet been launched with this new UI, and manual window-resize and interaction tests remain outstanding.

## Implemented in this branch
- Control-based command-center layout and six-page navigation.
- Dashboard metrics, agent cards, task register, event feed and task-derived pipeline counters.
- Task brief input connected to the existing Director workflow.
- Pause, cancellation, and emergency-stop controls.
- Local llama.cpp configuration view that distinguishes configured endpoint from verified connectivity.
- Project assembly identity in project.godot.

## Not yet verified
The current UI branch has not been launched in the user's Windows environment. The ten passes above are iterative design/build/audit passes, not ten successful end-to-end Windows test runs. Do not call this release-ready until the pending Godot and Windows jobs finish successfully and the executable passes a real GUI smoke test.

## Explicitly out of scope
Real GGUF import/download, VRAM estimation, model switching, independent per-agent model processes, persistent cross-session memory, live internet research, and autonomous computer control. Decorative UI must not imply these capabilities are implemented.
