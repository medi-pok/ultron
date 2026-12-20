# ADR 0002: Migrate the desktop simulation to Unity 6.7

- Status: Accepted as the active migration target; implementation and runtime validation pending.
- Date: 2026-12-20
- Supersedes: the engine choice in ADR 0001 for the future desktop implementation; ADR 0001 remains the historical record of the original Godot foundation.

## Context

The existing ULTRON repository contains a Godot 4.8 .NET desktop prototype and .NET 10 Core/inference projects. The active product direction is a native Windows desktop command center with a polished, interactive 3D office. The existing .NET 10 assemblies are not directly compatible with the conservative Unity 6.7 stable Mono profile.

## Decision

Use Unity 6.7 LTS (Editor version family 6000.7.x) as the target engine for the future desktop implementation, with the stable Mono backend and a pinned exact editor patch once the project is generated.

Keep domain/application logic engine-independent. Port it to a Unity-compatible API/language surface before referencing it from Unity. Keep the existing Godot project and source history intact as a reference/fallback until the Unity path passes its acceptance gates.

## Constraints and gates

- Do not copy current `net10.0` assemblies into Unity.
- Audit and port C# syntax and APIs to the exact pinned Unity compiler/runtime profile.
- Preserve task lifecycle, bounded concurrency, cancellation, pause, latched emergency stop, delegation limits, event behavior and workspace/approval boundaries.
- Require regression tests and a minimal Unity Mono compile/player smoke test before implementing the full UI and office.
- Use Unity UI Toolkit and URP only after the exact editor/package versions are pinned and validated.
- Keep all work on a dedicated migration branch. Do not merge to `main` without explicit approval.

## Consequences

- The existing Godot application remains the only implemented desktop client until Unity milestones pass.
- The migration introduces a compatibility port and additional test gates.
- Visual/art requirements remain engine-independent; the isometric art plan continues to guide the future office.
- No Unity implementation, player build or runtime is implied by accepting this target decision.
