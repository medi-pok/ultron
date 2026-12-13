# Kaggle Operator Integration

Status: **design only**. No Kaggle adapter is implemented, no Kaggle session has been created or started, and no autonomous ULTRON worker is connected to Kaggle.

## Intended responsibilities

The Kaggle Operator is a controlled execution adapter for explicitly approved notebook workloads:

- Submit a versioned notebook from the ULTRON repository.
- Request only the compute class explicitly approved for that job.
- Poll session state and capture logs.
- Collect notebook outputs and publish a run report.
- Cancel a session when requested or when a configured time/resource limit is reached.

These are target capabilities, not current behavior.

## Required integration

Use Kaggle's official API/CLI or an approved worker integration through a dedicated worker runtime. The current GitHub connection can manage repository content; it does not control Kaggle sessions.

Authentication must be configured by the repository owner in an approved secret store. Never paste credentials into chat, commit them, print them in logs or place them in notebook source.

## Guardrails

- Kaggle execution remains disabled until the owner explicitly enables it.
- Each run requires a declared notebook path, purpose, compute request, timeout and expected artifacts.
- No secrets or private datasets may be copied into notebook outputs.
- Enforce maximum runtime and explicit cancellation.
- Store logs and outputs as run artifacts; summarize only non-sensitive metadata in GitHub.
- Do not push generated changes to `main`; use a run branch or pull request.
- If cancellation cannot be confirmed, report the session as **cancellation unverified**, not stopped.
- Do not claim that an agent is working until a real worker reports a current heartbeat and task event.

## Activation checklist

1. Select and connect an official Kaggle API/CLI or approved worker runtime.
2. Add Kaggle credentials to that runtime's secret store; never expose the secret to the model or repository.
3. Verify authentication with a read-only identity/quota check.
4. Agree on an explicitly approved, harmless CPU smoke-test notebook.
5. Verify status polling, log retrieval, artifact retrieval, timeout and cancellation.
6. Add a bounded ULTRON adapter with audit logging and a clear operator stop.
7. Only then enable approved ULTRON tasks to request Kaggle execution.

## Current status

- Repository branch: `feature/agent-team-kaggle`.
- Agent roles and coordination policy: documented in [AGENT_TEAM.md](AGENT_TEAM.md).
- Kaggle adapter: planned, not implemented.
- Autonomous worker processes: not connected or running.
- Kaggle sessions: none started.
- Credentials: must remain outside Git and chat.
- External compute: requires explicit user approval for each enabled workflow.
