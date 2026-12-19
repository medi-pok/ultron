# ULTRON Isometric World — Art and Implementation Plan

## Updated visual direction (current authority)

ULTRON should look like a **real, comfortable, slightly modern office**, represented as a polished isometric 3D miniature. It must not look like a spaceship, cyberpunk city, arcade game, or neon science-fiction laboratory.

Think: a contemporary technology company office with a subtle futuristic touch.

### Office design language

- Warm, calm, professional and welcoming.
- Natural materials: light wood, white or soft-grey walls, glass partitions, neutral flooring, plants and fabric seating.
- Modern office furniture: desks, ergonomic chairs, monitors, keyboards, shelves, meeting tables, whiteboards and glass meeting rooms.
- Soft daylight and realistic interior lighting; restrained accent lighting only.
- Small modern details: smart displays, discreet status lights, wireless charging pads and a central wall dashboard.
- A clean, readable isometric camera with the complete office visible.
- Avoid glowing floors, floating holograms, oversized sci-fi machinery, excessive neon, dark spaceship walls and exaggerated futuristic architecture.

### Rooms and zones

1. Reception / entrance
2. Open-plan work area
3. Research desks
4. Engineering workbench
5. Analysis desks
6. Quiet inspection / review room
7. Archive and storage
8. Small meeting / collaboration room
9. Director's office
10. Shared kitchen / lounge corner

These should feel like connected parts of one believable office, not separate game levels.

### AI personas

- Use approachable, human-scale office assistants: tasteful small robots or understated digital colleagues, not intimidating battle robots.
- Each persona has a recognizable but restrained visual identity and role color.
- Personas sit at desks, use monitors, walk along clear paths, attend meetings, consult whiteboards and interact with colleagues.
- Provide idle, walk, sit, type/work, inspect, talk/collaborate and react animations.
- Keep motion subtle and purposeful.
- Agent behavior linked to work must be driven by actual ULTRON orchestrator/task events. Do not invent task progress or fake activity.

### Palette and customization

- Default palette: warm off-white, light oak, soft grey, muted blue/teal and a small amount of green from plants.
- Optional themes: Light Office, Warm Wood, Cool Modern and Night Office.
- Let users customize wall/floor/accent colors and lighting intensity.
- Let users customize each persona's appearance, accent color, display name and role.
- Persist settings locally and provide reset-to-default.

## Runtime and architecture

- Godot 4.8 .NET / C# remains the primary implementation.
- Keep the existing desktop command center and orchestration architecture.
- The office is a real interactive 3D scene, not a static background image.
- Keep performance practical for Windows PCs with 8 GB VRAM.
- Use GDScript only where it clearly improves a Godot-specific implementation; do not rewrite the existing application unnecessarily.

## Free asset policy

Use only free assets whose licenses permit the intended use and redistribution. Prefer CC0 assets and original procedural models. Verify the exact asset page and license before import. No paid assets, trial assets, ripped game assets or unclear-license downloads.

Candidate sources:
- Quaternius: https://quaternius.com/ — inspect for suitable low-poly office props and friendly character assets.
- Poly Haven: https://polyhaven.com/ — CC0 materials, textures, HDRIs and selected models.
- Kenney: https://kenney.nl/assets — inspect relevant free office/UI/prop packs and verify each pack's license.

The art direction takes priority over any particular asset pack. Do not force a sci-fi robot asset into the scene if it clashes with the natural office look.

## Asset provenance

Maintain `ASSET_ATTRIBUTION.md` with each imported asset's exact title, creator, source page, license and license URL, original filename, local destination, modifications and date checked. CC0 attribution is not legally required, but provenance should still be recorded.

## Implementation stages

1. Replace the sci-fi blockout with a coherent office floor plan and room layout.
2. Establish proportions, camera framing, daylight and warm interior lighting.
3. Add free, license-verified office furniture, plants, monitors and decorative props.
4. Add friendly AI personas with distinct roles and animation states.
5. Implement navigation, seating, desk interaction and meeting behaviors.
6. Connect work-related behaviors to real orchestrator events and task lifecycle states.
7. Implement environment and persona customization with persistent settings.
8. Integrate the office scene into the existing command center without breaking existing pages or safety controls.
9. Optimize, audit, test, package and document.

## Acceptance checks

1. The scene reads immediately as a normal modern office with a subtle technological touch.
2. It does not rely on neon, holograms or spaceship-like architecture to communicate that it is an AI workplace.
3. The office has believable connected rooms, furniture, circulation paths and comfortable lighting.
4. Personas look friendly and behave naturally: sitting, working, walking and collaborating.
5. Work-linked behaviors reflect real orchestrator state; no fabricated task progress.
6. Theme and persona customizations update the live scene and persist after restart.
7. Existing command-center functionality, pause dispatch and emergency stop remain intact.
8. Godot headless import/build and a real GUI runtime check are recorded separately.
9. All bundled third-party assets have verified licenses and attribution records.

## Current implementation status

The current branch `feat/isometric-ai-civilization` contains only an early procedural isometric prototype with placeholder geometry and ambient persona bobbing. It is **not** the final art direction. The updated target is a realistic, slightly modern office. Free asset candidates have not yet been imported or runtime-verified.
