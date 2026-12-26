param()

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$workspace = (Get-Location).Path
$project = Join-Path $workspace "src\Ultron.Desktop"
$diagnostics = Join-Path $workspace "ci-diagnostics"
$output = Join-Path $project "build\windows"
New-Item -ItemType Directory -Force -Path $diagnostics, $output | Out-Null
$transcript = Join-Path $diagnostics "windows-build.log"
$statusFile = Join-Path $diagnostics "build-status.txt"
Set-Content -Path $statusFile -Value "RUNNING" -Encoding ascii
Start-Transcript -Path $transcript -Force | Out-Null

try {
    Write-Host "Workspace: $workspace"
    Write-Host "Project: $project"
    Write-Host "Output: $output"
    Get-CimInstance Win32_OperatingSystem | Select-Object Caption, Version, OSArchitecture | Format-List
    Write-Host "PowerShell: $($PSVersionTable.PSVersion)"

    Write-Host "===== .NET SDK ====="
    $sdks = @(dotnet --list-sdks)
    if ($LASTEXITCODE -ne 0) { throw "dotnet --list-sdks failed with exit code $LASTEXITCODE" }

    if (-not ($sdks -match '^10\.0\.')) {
        Write-Host ".NET 10 SDK not found; installing into the runner user profile."
        $installer = Join-Path $env:TEMP "dotnet-install.ps1"
        Invoke-WebRequest -Uri "https://dot.net/v1/dotnet-install.ps1" -OutFile $installer -UseBasicParsing
        $dotnetDir = Join-Path $env:USERPROFILE ".dotnet"
        & $installer -Channel 10.0 -InstallDir $dotnetDir -NoPath
        if ($LASTEXITCODE -ne 0) { throw ".NET 10 installation failed with exit code $LASTEXITCODE" }
        $env:DOTNET_ROOT = $dotnetDir
        $env:PATH = "$dotnetDir;$env:PATH"
    }

    dotnet --info
    if ($LASTEXITCODE -ne 0) { throw "dotnet --info failed with exit code $LASTEXITCODE" }

    Write-Host "===== Download Godot 4.8 .NET editor ====="
    $tools = Join-Path $env:TEMP "ultron-godot-tools"
    $editorZip = Join-Path $env:TEMP "godot-mono-win64.zip"
    $templatesTpz = Join-Path $env:TEMP "godot-mono-templates.tpz"
    $templatesZip = Join-Path $env:TEMP "godot-mono-templates.zip"
    $templatesExtract = Join-Path $env:TEMP "godot-mono-templates"
    New-Item -ItemType Directory -Force -Path $tools, $templatesExtract | Out-Null

    Invoke-WebRequest -Uri "https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_win64.zip" -OutFile $editorZip -UseBasicParsing
    if (-not (Test-Path $editorZip) -or (Get-Item $editorZip).Length -lt 1000000) { throw "Godot editor archive is missing or unexpectedly small." }
    Expand-Archive -LiteralPath $editorZip -DestinationPath $tools -Force

    $godot = Get-ChildItem -Path $tools -Filter "Godot_v4.8-stable_mono_win64_console.exe" -Recurse -File | Select-Object -First 1
    if (-not $godot) {
        $godot = Get-ChildItem -Path $tools -Filter "Godot_v4.8-stable_mono_win64.exe" -Recurse -File | Select-Object -First 1
    }
    if (-not $godot) { throw "Godot 4.8 .NET executable was not found after extraction." }
    Write-Host "Godot executable: $($godot.FullName)"
    & $godot.FullName --version
    if ($LASTEXITCODE -ne 0) { throw "Godot version check failed with exit code $LASTEXITCODE" }

    Write-Host "===== Download and install Godot export templates ====="
    Invoke-WebRequest -Uri "https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz" -OutFile $templatesTpz -UseBasicParsing
    if (-not (Test-Path $templatesTpz) -or (Get-Item $templatesTpz).Length -lt 1000000) { throw "Godot export template archive is missing or unexpectedly small." }

    # Expand-Archive requires a .zip extension. A .tpz is a ZIP archive.
    Copy-Item -LiteralPath $templatesTpz -Destination $templatesZip -Force
    Expand-Archive -LiteralPath $templatesZip -DestinationPath $templatesExtract -Force
    $templateSource = Join-Path $templatesExtract "templates"
    if (-not (Test-Path $templateSource)) {
        Get-ChildItem -Path $templatesExtract -Recurse | Select-Object FullName | Format-Table -AutoSize
        throw "The .NET export template archive did not contain the expected templates directory."
    }

    $templateTarget = Join-Path $env:APPDATA "Godot\export_templates\4.8.stable.mono"
    New-Item -ItemType Directory -Force -Path $templateTarget | Out-Null
    Copy-Item -Path (Join-Path $templateSource "*") -Destination $templateTarget -Recurse -Force

    Write-Host "===== Restore desktop project ====="
    dotnet restore (Join-Path $project "Ultron.Desktop.csproj") --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Desktop restore failed with exit code $LASTEXITCODE" }

    Write-Host "===== Create explicit .NET solution for Godot export ====="
    $solution = Join-Path $project "Ultron.Desktop.sln"
    if (-not (Test-Path -LiteralPath $solution)) {
        dotnet new sln --name "Ultron.Desktop" --format sln --output $project
        if ($LASTEXITCODE -ne 0) { throw "Creating the Godot .NET solution failed with exit code $LASTEXITCODE" }
    }
    dotnet sln $solution add (Join-Path $project "Ultron.Desktop.csproj")
    if ($LASTEXITCODE -ne 0) { throw "Adding the desktop project to its solution failed with exit code $LASTEXITCODE" }
    if (-not (Test-Path -LiteralPath $solution)) { throw "Godot .NET solution was not created: $solution" }

    Write-Host "===== Build Godot C# solution ====="
    $godotBuildLog = Join-Path $diagnostics "godot-editor-build.log"
    $godotStdout = Join-Path $diagnostics "godot-editor-stdout.log"
    $godotStderr = Join-Path $diagnostics "godot-editor-stderr.log"
    if (Test-Path -LiteralPath $godotStdout) { Remove-Item -LiteralPath $godotStdout -Force }
    if (Test-Path -LiteralPath $godotStderr) { Remove-Item -LiteralPath $godotStderr -Force }

    # Start-Process keeps native stderr out of PowerShell's terminating error pipeline.
    # With ErrorActionPreference=Stop, direct stderr redirection can abort before diagnostics are saved.
    $godotArguments = @("--headless", "--editor", "--path", $project, "--build-solutions", "--quit", "--verbose")
    $godotProcess = Start-Process -FilePath $godot.FullName -ArgumentList $godotArguments -WorkingDirectory $workspace -NoNewWindow -PassThru -Wait -RedirectStandardOutput $godotStdout -RedirectStandardError $godotStderr
    $godotBuildExit = $godotProcess.ExitCode
    $godotBuildOutput = @()
    if (Test-Path -LiteralPath $godotStdout) { $godotBuildOutput += Get-Content -LiteralPath $godotStdout }
    if (Test-Path -LiteralPath $godotStderr) { $godotBuildOutput += Get-Content -LiteralPath $godotStderr }
    $godotBuildOutput | Set-Content -LiteralPath $godotBuildLog

    # On a clean checkout, the project DLL does not exist when Godot first initializes.
    # Its initial "Failed to load project assembly" message is therefore expected.
    # The editor builds the C# solution afterward; verify that output in a separate pass.
    $reportedBuildError = ($godotBuildOutput -match "error [A-Z]+[0-9]+:|Build FAILED").Count -gt 0
    if ($godotBuildExit -ne 0 -or $reportedBuildError) {
        $buildLogRoot = Join-Path (Join-Path $env:APPDATA "Godot") "mono\build_logs"
        $msbuildLogs = @()
        if (Test-Path -LiteralPath $buildLogRoot) {
            $msbuildLogs = @(Get-ChildItem -LiteralPath $buildLogRoot -Filter "msbuild_log.txt" -Recurse -File -ErrorAction SilentlyContinue |
                Sort-Object LastWriteTime -Descending)
        }
        if ($msbuildLogs.Count -gt 0) {
            $diagnosticLog = Join-Path $diagnostics "godot-msbuild-error.log"
            Copy-Item -LiteralPath $msbuildLogs[0].FullName -Destination $diagnosticLog -Force
            Write-Host "===== Captured Godot MSBuild diagnostics: $($msbuildLogs[0].FullName) ====="
            Get-Content -LiteralPath $diagnosticLog -Tail 500
        } else {
            Write-Warning "No MSBuild log found under $buildLogRoot. Captured Godot editor output:"
            Get-Content -LiteralPath $godotBuildLog -Tail 500
        }
        throw "Godot C# solution build failed (exit=$godotBuildExit, reportedBuildError=$reportedBuildError)."
    }

    Write-Host "===== Verify generated Godot assemblies ====="
    $assemblyDirectory = Join-Path $project ".godot\mono\temp\bin\Debug"
    $projectAssembly = Join-Path $assemblyDirectory "Ultron.Desktop.dll"
    $coreAssembly = Join-Path $assemblyDirectory "Ultron.Core.dll"
    $inferenceAssembly = Join-Path $assemblyDirectory "Ultron.Inference.LlamaCpp.dll"
    foreach ($assembly in @($projectAssembly, $coreAssembly, $inferenceAssembly)) {
        if (-not (Test-Path -LiteralPath $assembly)) {
            throw "Expected managed assembly was not generated: $assembly"
        }
        if ((Get-Item -LiteralPath $assembly).Length -lt 4096) {
            throw "Managed assembly is unexpectedly small: $assembly"
        }
    }

    Write-Host "===== Verify Godot can load the built project assembly ====="
    $loadStdout = Join-Path $diagnostics "godot-assembly-load-stdout.log"
    $loadStderr = Join-Path $diagnostics "godot-assembly-load-stderr.log"
    $loadLog = Join-Path $diagnostics "godot-assembly-load.log"
    $loadArguments = @("--headless", "--editor", "--path", $project, "--quit", "--verbose")
    $loadProcess = Start-Process -FilePath $godot.FullName -ArgumentList $loadArguments -WorkingDirectory $workspace -NoNewWindow -PassThru -Wait -RedirectStandardOutput $loadStdout -RedirectStandardError $loadStderr
    $loadOutput = @()
    if (Test-Path -LiteralPath $loadStdout) { $loadOutput += Get-Content -LiteralPath $loadStdout }
    if (Test-Path -LiteralPath $loadStderr) { $loadOutput += Get-Content -LiteralPath $loadStderr }
    $loadOutput | Set-Content -LiteralPath $loadLog
    $assemblyLoadFailed = ($loadOutput -match "\.NET: Failed to load project assembly").Count -gt 0
    $runtimeLoadFailed = ($loadOutput -match "\.NET: Failed to initialize|Failed to load compatible .NET runtime|ERROR:").Count -gt 0
    if ($loadProcess.ExitCode -ne 0 -or $assemblyLoadFailed -or $runtimeLoadFailed) {
        Get-Content -LiteralPath $loadLog -Tail 300
        throw "Godot failed the post-build assembly-load check (exit=$($loadProcess.ExitCode), assemblyLoadFailed=$assemblyLoadFailed, runtimeLoadFailed=$runtimeLoadFailed)."
    }

    Write-Host "Godot loaded the generated project assembly successfully."

    Write-Host "===== Build Windows desktop project ====="
    dotnet build (Join-Path $project "Ultron.Desktop.csproj") --configuration Release --no-restore --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Windows desktop build failed with exit code $LASTEXITCODE" }

    Write-Host "===== Export Windows x64 application ====="
    $exe = Join-Path $output "ULTRON.exe"
    if (Test-Path -LiteralPath $exe) { throw "Export destination already exists. Refusing to overwrite: $exe" }

    $exportLog = Join-Path $diagnostics "godot-windows-export.log"
    $exportOutput = @(& $godot.FullName --headless --path $project --export-release "Windows Desktop" $exe 2>&1)
    $exportCode = $LASTEXITCODE
    $exportOutput | Tee-Object -FilePath $exportLog

    if ($exportCode -ne 0) { throw "Godot Windows export failed with exit code $exportCode" }
    if ($exportOutput -match "ERROR:|Failed to build project|Export .NET Project|Project export.*failed") {
        throw "Godot reported an export error despite its exit code. Inspect $exportLog"
    }
    if (-not (Test-Path -LiteralPath $exe)) { throw "Godot returned zero but did not create: $exe" }

    $exportedFile = Get-Item -LiteralPath $exe
    if ($exportedFile.Length -lt 1MB) { throw "Exported executable is unexpectedly small: $($exportedFile.Length) bytes" }
    Write-Host "EXPORTED_FILE=$($exportedFile.FullName)"
    Write-Host "EXPORTED_SIZE=$($exportedFile.Length) bytes"

    Write-Host "===== Exported executable startup smoke test ====="
    $process = Start-Process -FilePath $exe -ArgumentList "--headless" -WorkingDirectory $output -PassThru
    Start-Sleep -Seconds 8
    $process.Refresh()
    if ($process.HasExited -and $process.ExitCode -ne 0) {
        throw "Exported application exited during startup with code $($process.ExitCode)."
    }
    if (-not $process.HasExited) {
        Stop-Process -Id $process.Id -Force
        Write-Host "Startup smoke test passed: process remained alive for 8 seconds."
    } else {
        Write-Host "Startup smoke test passed: process exited normally with code $($process.ExitCode)."
    }

    Set-Content -Path $statusFile -Value "SUCCESS" -Encoding ascii
    Write-Host "WINDOWS_BUILD_RESULT=SUCCESS"
}
catch {
    Set-Content -Path $statusFile -Value "FAILED" -Encoding ascii
    Write-Host "WINDOWS_BUILD_RESULT=FAILED"
    Write-Host ($_ | Out-String)
    if ($_.ScriptStackTrace) { Write-Host $_.ScriptStackTrace }
    throw
}
finally {
    Stop-Transcript | Out-Null
}
