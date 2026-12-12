# Isometric World Engineering Playbook

Status: adopted as an engineering reference for ULTRON's Godot desktop world.
Target: Godot 4.8 .NET / C#; this document adapts external guidance and is not a code dependency.

## Source and licence review

Primary reference: [0xheycat/isometric-game-skills](https://github.com/0xheycat/isometric-game-skills), reviewed at its `master` branch on 2026-12-12. The repository declares the MIT licence; its LICENSE file was inspected. The skills are guidance, not a runtime library. We will not copy its Canvas2D JavaScript renderer into ULTRON: the project uses Godot 4.8 and C#.

Relevant skill documents reviewed:
- `using-isometric-skills` — route multi-stage work in art → assets → engine → gameplay → polish order.
- `isometric-art-direction` — lock one versioned style sheet before producing assets.
- `isometric-grid-math` — define and test grid/world coordinate transforms.
- `godot4-isometric-tilemap` — use Godot's native isometric TileSet/TileMapLayer and Y-sort conventions.
- `depth-sorting-occlusion` — sort movable actors by a consistent feet/ground anchor; explicitly test tall and multi-cell structures.
- `isometric-pathfinding` — pathfind in grid space with A*, disallow diagonal corner cutting, cap search work.
- `camera-pan-zoom-controls` — cursor-centred zoom, drag pan, map-bound clamping and stable pixel presentation.
- `isometric-character-sprites` — consistent 8-direction character art with a fixed bottom-centre feet anchor.
- `tilemap-data-format` — separate visual layers from walkability/collision metadata and version map data.

## ULTRON-specific art direction

The target is a warm, optimistic fantasy-RPG metropolis: Final Fantasy-like whimsy, organic forms, gardens and expressive colour; not cyberpunk. The central landmark is an extravagant modern ULTRON tower, surrounded by a readable city. Small human agents must remain individually recognisable.

Camera plan:
1. District view is the default and must keep agents legible.
2. Character focus follows a selected agent.
3. Metropolitan overview reveals the city layout and central tower.

## Implementation order

1. **Style lock** — create `docs/visual/STYLE.md` before producing production art. Define projection, camera angle, tile footprint, character height, feet anchor, lighting direction, palette, material language and UI treatment. Make three test assets (ground, building, person) and review them together.
2. **Native isometric foundation** — use Godot 4.8 native TileSet/TileMapLayer APIs where suitable. Establish one tile-size and anchor convention. Add a small map fixture and coordinate/picking round-trip tests. Do not port the reference Canvas2D renderer.
3. **Occlusion and camera** — configure Y-sort at the correct scene hierarchy and actor feet anchor. Test a character walking around all four sides of a tree and the central tower. Implement pan, cursor-centred zoom, bounds and the three camera modes.
4. **Walkability and movement** — represent walkable cells separately from visual art. Use bounded A* on grid coordinates, prevent diagonal corner cutting, and convert paths to world positions. Movement destinations must come from task assignments, not random wandering.
5. **Character pipeline** — build a small cast first. Keep each character's scale and feet anchor consistent across eight directions; validate idle/walk transitions and selection hit areas before expanding the cast.
6. **Content expansion and performance** — add the tower, Research and Engineering district, then expand. Cull off-screen content and profile on the target Windows machine.
7. **Integration** — connect task state transitions to agent destinations and visible activity. Keep existing execution controls and autonomy boundaries intact.

## Acceptance checks for the first playable district

- [ ] Art style sheet is committed before production asset generation.
- [ ] Ground/buildings/characters share the same projection, scale and light direction.
- [ ] Grid ↔ world ↔ grid coordinate round trips pass.
- [ ] Mouse picking selects the expected tile at every supported zoom.
- [ ] Actors sort correctly in front of/behind trees and multi-cell buildings.
- [ ] Camera pan/zoom is clamped and district view keeps agents recognisable.
- [ ] A* routes around blocked cells without diagonal corner cutting.
- [ ] At least three distinct human agents can be selected and inspected.
- [ ] Agent movement responds to real task assignment/state; no decorative fake task activity.
- [ ] Windows build and relevant automated tests pass; untested items remain explicitly marked.

## Compatibility and scope notes

- The upstream Godot skill mentions Godot 4.3+ and TileMapLayer. Confirm every API and inspector property against the project's exact Godot 4.8 .NET build before implementation.
- Its Canvas2D renderer and JavaScript snippets are conceptual references only; use native Godot nodes/resources and C#.
- Do not add ComfyUI, image-generation models, new runtime dependencies, or paid services as part of adopting these skills. Asset sourcing/generation is a separate decision.
- This playbook does not replace the existing execution engine, pause/resume, emergency-stop, approval gates or workspace restrictions.
- Upstream acceptance ideas are adapted to ULTRON; passing this document's checks requires actual test evidence, not a checklist being marked by assumption.

## Upstream references

- [Repository and MIT licence](https://github.com/0xheycat/isometric-game-skills)
- [Skill router](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/using-isometric-skills/SKILL.md)
- [Art direction](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/isometric-art-direction/SKILL.md)
- [Grid math](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/isometric-grid-math/SKILL.md)
- [Godot 4 isometric TileMap](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/godot4-isometric-tilemap/SKILL.md)
- [Depth sorting](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/depth-sorting-occlusion/SKILL.md)
- [Pathfinding](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/isometric-pathfinding/SKILL.md)
- [Camera controls](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/camera-pan-zoom-controls/SKILL.md)
- [Character sprites](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/isometric-character-sprites/SKILL.md)
- [Tilemap data format](https://github.com/0xheycat/isometric-game-skills/blob/master/skills/tilemap-data-format/SKILL.md)
