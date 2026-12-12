# ULTRON Visual Style Guide

Status: first implementation baseline
Target: Godot 4.8 .NET desktop, 1440×900 reference viewport
Style: warm isometric fantasy-RPG metropolis with an optimistic eco-utopian character

## Visual identity

ULTRON should feel like a lively, welcoming metropolitan world from a modern fantasy RPG: whimsical and expressive, with the material richness and clarity of a high-quality isometric strategy/RPG game. The city is contemporary and imaginative, not medieval cosplay and not cyberpunk.

- Mood: optimistic, curious, industrious, communal and alive.
- Forms: rounded corners, terraces, arches, planted roofs, balconies, sculpted stone, glass and warm timber.
- Nature: mature trees, pocket gardens, vines, rooftop farms, water channels and public plazas.
- Technology: elegant, integrated and luminous; technology supports the city rather than dominating it.
- Avoid: black-neon cyberpunk palettes, oppressive megacity silhouettes, excessive holograms, generic sci-fi corridors and robotic-looking human workers.

## Projection and scale

- Projection: 2:1 dimetric/isometric diamond grid.
- Logical tile footprint: 128×64 world units.
- Cell centre transform: worldX = (cellX - cellY) × 64; worldY = (cellX + cellY) × 32.
- Character ground anchor: bottom-centre of the feet, aligned to the cell/world position.
- Buildings: anchor at the centre of their ground footprint; visual height extends upward.
- Depth: sort movable actors by their ground Y coordinate. Large structures need explicit foreground/occlusion review.
- Keep world coordinates independent of viewport size; camera owns zoom and framing.

## Camera

1. District view is the default. Several buildings and clearly readable people must fit on screen.
2. Character focus follows a selected worker while retaining nearby environmental context.
3. Metropolitan overview reveals the complete city composition and central ULTRON tower.

Pan and zoom must be bounded. Zoom should remain centred around the cursor when practical. Returning to the tower is always available. Do not make the default view so distant that characters become indistinguishable.

## Palette

| Role | Colour | Hex |
|---|---|---|
| Deep evergreen | Primary structural shadow | #24483D |
| Forest | Foliage and deep accents | #356B50 |
| Meadow | Garden and soft green | #79A96B |
| Sage | Calm surfaces | #A9BE91 |
| Warm ivory | Stone, walls and UI ground | #F2E8D2 |
| Limestone | Bright architecture | #D8C7A6 |
| Terracotta | Warm architectural accent | #C97855 |
| Marigold | Light and highlights | #E8B85C |
| Sky teal | Water and technology accent | #65B7B0 |
| Ink | Text and deep outlines | #263B3A |

Use contrast and value grouping for readability. Saturated colour is an accent, not a full-screen effect.

## Lighting and materials

- Consistent upper-left key light.
- Warm daylight with soft ambient fill.
- Glass may glow softly; avoid hard neon bloom.
- Stone, timber, ceramic, planted surfaces and clear glass should be distinguishable at gameplay scale.
- Night lighting can be a later day/night system, not a prerequisite for the first district.

## Characters

- Workers are human, miniature RPG citizens, not robots.
- Distinct silhouettes, hair, clothing and accessories identify each role.
- Friendly stylised proportions; expressive faces readable at district zoom.
- Consistent scale and feet anchor across all directions.
- Production target: eight-direction idle/walk sets. Initial prototype may use clearly labelled temporary sprites, never present placeholders as final art.

## ULTRON landmark

The central tower is the visual centre of the metropolis: extravagant, modern, elegant and welcoming. Use sculpted vertical forms, planted terraces, warm illuminated windows and a luminous sphere chamber at its crown. The sphere is the living ULTRON avatar and should be visible from the district and city views.

## Interface

The world is the primary surface. Controls should feel like a refined field console integrated into the environment:
- readable typography and calm translucent/ivory panels;
- clear task, agent and approval states;
- direct conversation with ULTRON (text and voice);
- activity tied to actual Core events;
- pause, resume and emergency stop remain unmistakable and accessible.

## First district scope

Build a small playable slice before expanding:
- central ULTRON tower;
- Research and Engineering buildings;
- plaza, paths, trees and planted edges;
- three individually selectable human workers;
- district camera with pan/zoom and character focus;
- real task state displayed on the assigned worker.

## Acceptance review

- [ ] Ground, buildings and people share projection, scale and lighting.
- [ ] Cell-to-world and world-to-cell transforms round-trip.
- [ ] District view keeps three workers recognisable.
- [ ] Tower reads as the central landmark.
- [ ] Human workers have distinct silhouettes.
- [ ] No random movement is presented as real work.
- [ ] Existing execution and safety controls remain intact.
- [ ] Windows build and smoke tests pass before claiming the slice is playable.
