# ULTRON Isometric World — Art and Asset Plan

## Visual target

A polished, isometric miniature science-fiction headquarters: readable room silhouettes, layered platforms, carefully composed neon lighting, compact workstations, and small expressive robot personas. The world should feel like a coherent designed diorama, not a collection of primitive cubes.

## Runtime and language

- Godot 4.8 .NET / C#
- Keep the existing desktop command center and orchestrator.
- The 3D world is a real interactive scene, not a static background image.
- Keep rendering practical for Windows PCs with 8 GB VRAM and a mobile-friendly fallback profile where possible.

## Art direction

- Camera: fixed orthographic isometric view, with optional zoom and room focus.
- Palette: deep indigo/navy structure, magenta and cyan accent lighting, restrained warm orange task lights.
- Architecture: modular rooms and raised platforms with clear circulation paths.
- Workstations: research, engineering, analysis, inspection, archive, command.
- Personas: distinct silhouettes, role color accents, readable nameplates and animation states.
- Lighting: baked/low-cost ambient illumination plus a small number of dynamic lights; avoid excessive real-time lights.
- UI: environment and persona customization must be available in the application, not require editing source files.

## Free asset candidates

Only import an asset after verifying the individual download page and its license.

| Asset | Intended use | License / source |
|---|---|---|
| Quaternius LowPoly Robot | Base persona mesh and existing animation set | CC0; source: https://getassetpack.com/asset/lowpoly-robot |
| Poly Haven models | Selected architectural props and set dressing | CC0; source: https://polyhaven.com/license |
| Poly Haven textures / HDRIs | Surface materials and environment lighting | CC0; source: https://polyhaven.com/license |

Prefer CC0 assets. If another license is considered, review redistribution and attribution requirements before adding it. Do not use paid assets, trial-only assets, ripped game assets, or assets with unclear licensing.

## Attribution and provenance

Maintain `ASSET_ATTRIBUTION.md` with:
- asset name and exact source page
- author / creator when provided
- license and license URL
- original filename and local destination
- modifications made
- date checked

CC0 assets do not require attribution, but record provenance for maintainability.

## Behavior requirements

- Idle, walk, work, interact and collaborate states.
- Navigation paths must avoid furniture and room boundaries.
- Persona actions tied to actual orchestrator events must reflect real task state.
- Ambient idle motion is allowed when no task is active; never fabricate task progress.
- A task assignment should route an agent to its relevant station; completion or cancellation should update its visible state.
- Pause dispatch and emergency stop must remain authoritative.

## Customization requirements

- Environment presets with editable accent, floor and ambient colors.
- Persona customization for each registered profile: model/variant, accent color, display name and role.
- Persist choices locally and restore them on startup.
- Provide a reset-to-default option.

## Acceptance checks

1. The scene loads in Godot 4.8 .NET without script or resource errors.
2. The camera frames the complete headquarters at the default window size.
3. All rooms, desks, paths and personas are legible at normal viewing scale.
4. At least one imported CC0 persona asset renders with its animation set.
5. Palette and persona changes update the live scene and persist after restart.
6. Existing command-center pages and safety controls continue to work.
7. Automated tests cover customization persistence and mapping from orchestrator state to persona state.
8. Headless import/build and a real GUI runtime check are both recorded separately.

## Current implementation status

The first isometric prototype is committed on `feat/isometric-ai-civilization`. It is a procedural blockout with ambient placeholder personas. It is not yet the polished asset-backed target described here. No external asset has yet been bundled or runtime-verified.
