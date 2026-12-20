# Kaggle Operator Integration

**Status: design only.** No Kaggle adapter is implemented, no Kaggle session has been created or started, and no autonomous ULTRON worker is connected to Kaggle.

## Intended responsibilities

A future controlled execution adapter may:
- Submit an explicitly approved notebook revision.
- Request only the compute class approved for that job.
- Poll session state and capture logs.
- Collect notebook outputs and publish a run report.
- Cancel a session when requested or when a configured limit is reached.

These are target capabilities, not current behavior.

## Required integration

Use Kaggle's official API/CLI or another explicitly approved worker integration. The current GitHub connection manages repository content; it does not control Kaggle sessions.

Authentication must be configured by the repository owner in an approved secret store. Never paste credentials into chat, commit them, print them in logs or place them in notebook source.

## Guardrails

- Keep Kaggle execution disabled until the owner explicitly enables it.
- Each run requires a declared notebook path, purpose, compute request, timeout and expected artifacts.
- Do not copy secrets or private datasets into notebook outputs.
- Enforce runtime limits and explicit cancellation.
- Store logs/outputs as run artifacts; publish only non-sensitive metadata.
- Do not push generated changes to `main`; use a task branch or pull request.
- If cancellation cannot be confirmed, report **cancellation unverified**, not stopped.
- Do not claim an agent is working until a real worker reports a current heartbeat and task event.

## Activation checklist

1. Select and connect an official Kaggle API/CLI or approved worker runtime.
2. Store credentials only in that runtime's secret store.
3. Verify authentication with a read-only identity/quota check.
4. Agree on an explicitly approved harmless CPU smoke test.
5. Verify polling, log/artifact retrieval, timeout and cancellation.
6. Implement a bounded adapter with audit logging and an operator stop.
7. Enable approved ULTRON tasks only after all gates pass.

## Current status

- Repository branch for current work: `rewrite/unity-6-migration`.
- Six runtime role profiles and 12 engineering/workforce role definitions are distinct concepts.
- Kaggle adapter: planned, not implemented.
- Autonomous worker processes: not connected or running.
- Kaggle sessions: none confirmed.
- Credentials must remain outside Git and chat.
- External compute requires explicit user approval.
