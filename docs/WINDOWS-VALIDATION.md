# Windows validation

The Windows GUI smoke test must run in an interactive Windows desktop session. Linux CI and Windows headless startup are useful checks, but neither proves that the visible ULTRON window renders correctly.

## Run locally (no CI credits)

From the repository root in a normal, logged-in Windows desktop session, open PowerShell and run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\ci\windows-validation.ps1
```

The script builds the solution, runs Core tests, imports/builds the Godot project, starts it headlessly, then launches the actual GUI and captures a screenshot. It writes diagnostics to `artifacts\`.

Before running, review the script. It downloads the pinned .NET 10.0.100 SDK installer and the official Godot 4.8 Mono Windows archive into the user's temporary directory; it verifies the Godot archive SHA-256. It does not install these tools system-wide. Network access is required for the downloads and NuGet restore.

## Run through GitHub Actions

The **Windows validation** workflow is manual. GitHub only exposes `workflow_dispatch` after that workflow file is present on the repository's default branch. It is currently on the development branch only, because the ULTRON pull request remains draft and has not been merged. Until it is approved and merged, use the local PowerShell command above; do not merge solely to unlock the workflow. It offers:
- **github-hosted**: uses a GitHub-hosted Windows runner and consumes the repository's included Actions minutes, if available.
- **self-hosted**: uses a Windows runner registered to this private repository with labels `self-hosted`, `Windows`, `X64`, and `ultron-validation`.

For a self-hosted runner, open **Settings → Actions → Runners → New self-hosted runner**, choose Windows x64, and follow GitHub's current generated setup commands. Add the custom label `ultron-validation`. Keep the runner in an interactive logged-in desktop session and launch it with `run.cmd`; do not install it as a Windows service for this GUI capture test, because services run outside the interactive desktop.

Only run this workflow against trusted code from this repository. A self-hosted runner executes repository workflow code on its host machine. Keep it dedicated to ULTRON and do not use it for untrusted pull requests. Stop it with Ctrl+C after the run.

## What counts as a pass

A pass requires all of the following on Windows:
1. .NET solution restore and Release build.
2. Core test suite.
3. Godot editor import and C# build.
4. Godot headless startup without script/resource errors.
5. Actual ULTRON GUI window opens at a usable size and the captured screenshot contains rendered content.

The workflow uploads logs, test results, and the screenshot as the `ultron-windows-validation` artifact. A Linux pass is not a Windows pass.
