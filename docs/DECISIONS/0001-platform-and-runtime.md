# ADR 0001: Windows desktop and simulation runtime

- Status: Accepted
- Date: 2026-12-11

## Context
ULTRON must be a standalone Windows application with a persistent 2D world and a separately testable orchestration backend.

## Decision
Use Godot .NET for the 2D desktop simulation and a plain .NET Core library for domain and orchestration logic. Keep AI, storage and tool integrations behind interfaces/adapters. Target .NET 10 and Godot 4.8 .NET for the initial project baseline.

## Consequences
- The visual world can evolve without coupling task logic to rendering.
- Core logic can be unit tested without launching Godot.
- Windows packaging must include the correct Godot .NET runtime and native dependencies.
- This foundation does not yet contain a finished installer or production inference engine.
