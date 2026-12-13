# Kaggle Operator Integration

Status: design only. No Kaggle session has been created or started.

## Intended responsibilities

The Kaggle Operator is a controlled execution adapter for approved notebook workloads:
- submit a versioned notebook from the ULTRON repository;
- request only the compute class explicitly approved for that job;
- poll session state and capture logs;
- collect notebook outputs and publish a run report;
- cancel a session when requested or when a configured time/resource limit is reached.

## Required integration

Use Kaggle's official MCP/API or CLI through a dedicated worker runtime. The current ChatGPT GitHub connection does not expose Kaggle session controls, so this repository change alone cannot start Kaggle.

Authentication must be configured by the repository owner in a secure secret store (for example, GitHub Actions secrets or the worker's secret manager). Never paste credentials into chat, commit them, print them in logs, or place them in notebook source.

## Guardrails

- Kaggle execution is disabled until the owner explicitly enables it.
- Each run requires a declared notebook path, purpose, compute request, timeout, and expected artifacts.
- No secrets or private datasets may be copied into notebook outputs.
- Enforce maximum runtime and explicit cancellation.
- Store logs and outputs as run artifacts; summarize only non-sensitive metadata in GitHub.
- Do not push generated changes to `main`; use a run branch or pull request.
- If cancellation cannot be confirmed, report the session as **cancellation unverified**, not stopped.

## Activation checklist

1. Choose and connect an official Kaggle MCP/API worker runtime.
2. Add Kaggle credentials to that runtime's secret store.
3. Verify authentication with a read-only identity/quota check.
4. Run a harmless CPU smoke-test notebook.
5. Verify status polling, log retrieval, artifact retrieval, and cancellation.
6. Only then enable the Operator for approved ULTRON tasks.

## Current status

- Repository branch prepared: `feature/agent-team-kaggle`.
- Agent roles and coordination policy documented in `docs/AGENT_TEAM.md`.
- Kaggle adapter: planned, not implemented.
- Autonomous agents: not running.
- Kaggle sessions: none started.
