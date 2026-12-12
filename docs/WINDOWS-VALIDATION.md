# Windows validation

The Windows GUI smoke test must run in an interactive Windows desktop session. Linux CI and Windows headless startup are useful checks, but neither proves that the visible ULTRON window renders correctly.

## Run locally (no CI credits)

From the repository root in a normal, logged-in Windows desktop session, open PowerShell and run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\ci\windows-validation.ps1
```

The script builds the solution, runs Core tests, imports/builds the Godot project, starts it headlessly, then launches the actual GUI and captures a screenshot. It writes diagnostics to `artifacts\`.

Before running, review the script. It downloads the pinned .NET 10.0.100 SDK installer and the official Godot 4.8 Mono Windows archive into the user's temporary directory; it verifies the Godot archive SHA-256. It does not install these tools system-wide. Network access is required for the downloads and NuGet restore.

## Zero-cost GitHub self-hosted runner (recommended for this private repository)

GitHub does not charge for self-hosted runner usage. The machine itself is yours to maintain, so this is $0 in hosted CI fees when using an existing Windows PC.

1. On the Windows PC, open the ULTRON repository's **Settings → Actions → Runners → New self-hosted runner**.
2. Choose **Windows x64** and follow the exact commands GitHub generates for that repository. Do not copy runner tokens into chat or commit them.
3. Add the custom label `ultron-validation`.
4. Keep the runner in a logged-in interactive desktop session and start it with `run.cmd`. Do not install it as a Windows service for the GUI capture test, because services run outside the interactive desktop.
5. Keep the PC awake and connected while the job runs.

The separate **Windows validation (self-hosted, free)** workflow runs on pushes to `circleci-project-setup` and targets only a runner with labels `self-hosted`, `Windows`, `X64`, and `ultron-validation`. It reuses the same PowerShell validation script and uploads logs, test results, and the screenshot. It will remain queued until a matching runner is online. The workflow file is on the development branch; no merge to `main` is needed for its branch push trigger.

Only run this workflow against trusted code from this repository. A self-hosted runner executes repository workflow code on its host machine. Keep it dedicated to ULTRON and do not use it for untrusted pull requests. Stop it with Ctrl+C after the run.

## Other hosted routes and their limits

- **GitHub-hosted Windows:** standard runners are free for public repositories, but this repository is private. Private-repository compute is subject to the account's included allowance and can become billable.
- **AppVeyor:** its free Open Source plan is for public projects. Private projects require a paid plan, so it is not a $0 option for this repository.
- **Azure Pipelines Microsoft-hosted:** the documented private-project free grant is one job, up to 60 minutes per run and 1,800 minutes per month, but enabling it requires linking a valid Azure subscription to the Azure DevOps organization. Do not buy additional parallel jobs or enable paid capacity.
- **CircleCI Windows:** use only if the account explicitly shows remaining free credits and the job is confirmed not to incur charges. Do not assume its balance.

## What counts as a pass

A pass requires all of the following on Windows:
1. .NET solution restore and Release build.
2. Core test suite.
3. Godot editor import and C# build.
4. Godot headless startup without script/resource errors.
5. Actual ULTRON GUI window opens at a usable size and the captured screenshot contains rendered content.

A Linux pass is not a Windows pass.
