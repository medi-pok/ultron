> **Migration note (2026-12-20):** This art plan was originally written for the existing Godot 4.8 prototype. Its office layout, materials, accessibility and truthful-animation requirements remain product guidance, but the active `rewrite/unity-6-migration` branch targets Unity 6.7. The [Unity migration plan](UNITY_MIGRATION_PLAN.md) governs engine and implementation decisions. Do not interpret this document's Godot-specific references as evidence that the Unity migration is complete.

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

- The existing procedural office prototype is implemented in Godot 4.8 .NET / C#.
- The active migration decision targets Unity 6.7 for the future desktop; the Godot scene is a visual/reference baseline, not the active target engine.
- Keep the office art requirements engine-independent and preserve the orchestration boundary.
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

The existing Godot desktop contains an early procedural isometric prototype with placeholder geometry and ambient persona bobbing. The active branch `rewrite/unity-6-migration` preserves that prototype as reference while targeting Unity 6.7; it is **not** the final art direction or a Unity implementation. Free asset candidates have not yet been imported or runtime-verified.


## Curated public asset shortlist (research pass)

The goal is a cohesive, calm, contemporary office—not a literal copy of another creator's complete scene. Reuse individual props where licensing permits, then compose an original ULTRON layout, palette, signage and room arrangement.

### Preferred starting packs

1. **MrEliptik — Office low poly pack**  
   Source: https://mreliptik.itch.io/office-low-poly-pack  
   Declared license: CC0 1.0 Universal.  
   Useful contents: desks, chairs, laptops, monitors, keyboards, mice, printers, lamps and desktop accessories.  
   Import status: shortlist only; verify the downloaded archive and retain its license text.
2. **reodesuxz — Low Poly Office & Tech Pack**  
   Source: https://reodesuxz.itch.io/low-poly-office-tech-pack  
   Listing states free personal/commercial use and no attribution required; redistribution of the pack as a standalone pack is prohibited.  
   Useful contents: office desk/chair, filing cabinet, bookshelf, whiteboard, monitor, laptop, keyboard, mouse, printer, water cooler and plants.  
   Import status: shortlist only; inspect the included license before bundling modified assets in the app.
3. **Quaternius — Furniture Pack**  
   Source: https://poly.pizza/bundle/Furniture-Pack-pgvx8Zkq8v  
   Listed as Public Domain / CC0.  
   Useful contents: office chair, desk, chairs, tables, sofa and bookcase.  
   Import status: shortlist only; verify the source pack and exact files.
4. **Poly Haven**  
   Source: https://polyhaven.com/  
   CC0 library; choose specific materials/HDRIs only where they improve the scene.  
   Import status: no individual assets selected yet.

### Art-quality and integration rules

- Prefer one coherent low-poly/stylized-realistic family for hero furniture; do not mix incompatible proportions or shading styles.
- Use a restrained palette: warm white, light oak, soft grey, muted blue/teal and natural plant greens.
- Compose a readable isometric office with an open-plan core, glass meeting room, director nook, research/engineering desks, archive wall and lounge corner.
- Add small details (desk clutter, cable management, wall clocks, noticeboards, mugs, books, task lights) selectively; avoid visual noise.
- Create original ULTRON branding and room layout. Do not reproduce proprietary logos, exact branded interfaces or another game's complete scene.
- Keep geometry, materials and texture sizes modest; use instancing and shared materials for repeated props.
- Record every imported file in ASSET_ATTRIBUTION.md; the shortlist is not evidence that files have been downloaded, imported or tested.

### First scene composition target

A single connected office floor, viewed from a fixed 35–45 degree isometric camera, with clear circulation paths and visible workstations. The first pass should prioritize silhouette, room readability, warm lighting and furniture placement before decorative polish. Add persona characters only after the environment scale and navigation lanes are stable.


## Implementation progress — 2026-12-19

### Completed in source
- Replaced the previous neon placeholder direction with an original warm, modern-office procedural blockout.
- Added reception, open-plan workstations, glass meeting room, director nook, archive shelving and lounge corner.
- Added desks, monitors, keyboards, mice, chairs, plants, books, whiteboard and restrained office lighting.
- Added six approachable persona placeholders.
- Connected persona status indicators to the current Core orchestrator snapshot. The office displays the same agent state shown by the command-center cards: idle, assigned, working, waiting, approval, succeeded, failed or cancelled.
- Status visualization is updated on the Godot main thread from the same refresh path as the desktop UI.

### Explicit limitations
- Persona motion is still ambient; there is no task-specific walking, sitting, collaboration or navigation yet.
- The office still uses procedural meshes. Candidate free asset packs have not been downloaded, license-checked from their archives or imported.
- Theme/persona customization and persistent settings are not implemented.
- Historical note: this statement described the first automated validation attempt in the original Godot feature branch. Check the live CI run for the current commit before making any build claim.
- Windows GUI runtime, Windows x64 export, visual acceptance and performance profiling remain unverified.

### Next Golden Sequence pass
1. **Inspiration:** review the visual hierarchy, office circulation and role-specific desk placement.
2. **Build:** refine room composition and implement navigation/seat targets only after task-state semantics are explicit.
3. **Audit:** verify that every displayed state comes from Core and that emergency stop/pause remain authoritative.
4. **Test:** run Core tests, Godot headless build and Windows runtime/export gates.
5. **Debug / Fix:** address actual CI and runtime findings, then repeat the audit and tests.
6. **Imagine:** plan the next visual and interaction improvements from observed results, not invented progress.
