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

    Write-Host "===== Build Godot C# solution ====="
    & $godot.FullName --headless --editor --path $project --build-solutions --quit --verbose
    if ($LASTEXITCODE -ne 0) {
        $godotBuildCode = $LASTEXITCODE
        $buildLogRoot = Join-Path $env:APPDATA "Godot\mono\build_logs"
        $latestMsbuildLog = Get-ChildItem -Path $buildLogRoot -Filter "msbuild_log.txt" -Recurse -File -ErrorAction SilentlyContinue |
            Sort-Object LastWriteTime -Descending |
            Select-Object -First 1
        if ($latestMsbuildLog) {
            Write-Host "===== Godot MSBuild diagnostics: $($latestMsbuildLog.FullName) ====="
            Get-Content -LiteralPath $latestMsbuildLog.FullName -Tail 160
        }

        Write-Host "===== Direct .NET build diagnostics ====="
        dotnet build (Join-Path $project "Ultron.Desktop.csproj") --configuration Debug --no-restore --verbosity normal
        $directBuildCode = $LASTEXITCODE
        if ($directBuildCode -ne 0) {
            throw "Godot editor build failed ($godotBuildCode); direct .NET build exposed compiler errors (exit $directBuildCode)."
        }
        throw "Godot editor build callback failed with exit code $godotBuildCode even though direct .NET build succeeded."
    }

    # Godot's exporter requires a legacy .sln at the project root. With .NET 10,
    # dotnet new sln defaults to .slnx, so request .sln explicitly.
    $solution = Join-Path $project "Ultron.Desktop.sln"
    $desktopProject = Join-Path $project "Ultron.Desktop.csproj"
    if (-not (Test-Path -LiteralPath $solution)) {
        Write-Host "===== Generate legacy solution required by Godot exporter ====="
        dotnet new sln --name "Ultron.Desktop" --format sln --output $project --force
        if ($LASTEXITCODE -ne 0) { throw "Could not generate Ultron.Desktop.sln (exit $LASTEXITCODE)" }

        dotnet sln $solution add $desktopProject
        if ($LASTEXITCODE -ne 0) { throw "Could not add desktop project to Ultron.Desktop.sln (exit $LASTEXITCODE)" }
    }
    if (-not (Test-Path -LiteralPath $solution)) {
        throw "Godot exporter solution is still missing: $solution"
    }
    Write-Host "Godot export solution: $solution"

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
}
finally {
    Stop-Transcript | Out-Null
}
