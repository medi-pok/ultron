param()

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
$workspace = (Get-Location).Path
$diagnostics = Join-Path $workspace "ci-diagnostics"
New-Item -ItemType Directory -Force -Path $diagnostics | Out-Null
$transcript = Join-Path $diagnostics "windows-build.log"
Start-Transcript -Path $transcript -Force | Out-Null

function Invoke-CheckedNative {
    param([string]$Label, [scriptblock]$Command)
    Write-Host ""
    Write-Host "===== $Label ====="
    & $Command
    $code = $LASTEXITCODE
    if ($null -ne $code -and $code -ne 0) {
        throw "$Label failed with exit code $code"
    }
}

try {
    Write-Host "Workspace: $workspace"
    Write-Host "OS:"
    Get-CimInstance Win32_OperatingSystem | Select-Object Caption, Version, OSArchitecture | Format-List
    Write-Host "PowerShell: $($PSVersionTable.PSVersion)"
    Write-Host "PATH: $env:PATH"

    Write-Host ""
    Write-Host "===== .NET SDK ====="
    $dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($dotnet) {
        dotnet --info
        $sdks = dotnet --list-sdks
    } else {
        $sdks = @()
    }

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

    Write-Host ""
    Write-Host "===== Download Godot 4.8 .NET editor ====="
    $tools = Join-Path $env:RUNNER_TEMP "ultron-godot-tools"
    $editorZip = Join-Path $env:TEMP "godot-mono-win64.zip"
    $templatesZip = Join-Path $env:TEMP "godot-mono-templates.tpz"
    $templatesExtract = Join-Path $env:TEMP "godot-mono-templates"
    New-Item -ItemType Directory -Force -Path $tools, $templatesExtract | Out-Null

    Invoke-WebRequest -Uri "https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_win64.zip" -OutFile $editorZip -UseBasicParsing
    if (-not (Test-Path $editorZip) -or (Get-Item $editorZip).Length -lt 1000000) { throw "Godot editor archive download is missing or unexpectedly small." }
    Expand-Archive -LiteralPath $editorZip -DestinationPath $tools -Force
    $godot = Get-ChildItem -Path $tools -Filter "Godot_v4.8-stable_mono_win64.exe" -Recurse | Select-Object -First 1
    if (-not $godot) { throw "Godot 4.8 .NET editor executable was not found after extraction." }
    & $godot.FullName --version
    if ($LASTEXITCODE -ne 0) { throw "Godot version check failed with exit code $LASTEXITCODE" }

    Write-Host ""
    Write-Host "===== Download and install Godot export templates ====="
    Invoke-WebRequest -Uri "https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz" -OutFile $templatesZip -UseBasicParsing
    if (-not (Test-Path $templatesZip) -or (Get-Item $templatesZip).Length -lt 1000000) { throw "Godot export template archive is missing or unexpectedly small." }
    Expand-Archive -LiteralPath $templatesZip -DestinationPath $templatesExtract -Force
    $templateSource = Join-Path $templatesExtract "templates"
    if (-not (Test-Path $templateSource)) {
        Get-ChildItem -Path $templatesExtract -Recurse | Select-Object FullName
        throw "The .NET export template archive did not contain the expected templates directory."
    }
    $templateTarget = Join-Path $env:APPDATA "Godot/export_templates/4.8.stable.mono"
    New-Item -ItemType Directory -Force -Path $templateTarget | Out-Null
    Copy-Item -Path (Join-Path $templateSource "*") -Destination $templateTarget -Recurse -Force

    Write-Host ""
    Write-Host "===== Restore desktop project ====="
    dotnet restore src/Ultron.Desktop/Ultron.Desktop.csproj --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Desktop restore failed with exit code $LASTEXITCODE" }

    Write-Host ""
    Write-Host "===== Build Godot C# solutions ====="
    & $godot.FullName --headless --editor --path src/Ultron.Desktop --build-solutions --quit --verbose
    if ($LASTEXITCODE -ne 0) { throw "Godot C# solution build failed with exit code $LASTEXITCODE" }

    Write-Host ""
    Write-Host "===== Build Windows desktop project ====="
    dotnet build src/Ultron.Desktop/Ultron.Desktop.csproj --configuration Release --no-restore --verbosity minimal
    if ($LASTEXITCODE -ne 0) { throw "Windows desktop build failed with exit code $LASTEXITCODE" }

    Write-Host ""
    Write-Host "===== Export Windows x64 application ====="
    $output = Join-Path $workspace "src/Ultron.Desktop/build/windows"
    New-Item -ItemType Directory -Force -Path $output | Out-Null
    & $godot.FullName --headless --path src/Ultron.Desktop --export-release "Windows Desktop" "build/windows/ULTRON.exe"
    if ($LASTEXITCODE -ne 0) { throw "Godot Windows export failed with exit code $LASTEXITCODE" }
    $exe = Join-Path $output "ULTRON.exe"
    if (-not (Test-Path $exe)) { throw "Godot export completed without producing ULTRON.exe." }
    Get-ChildItem -Path $output -Recurse | Select-Object FullName, Length | Format-Table -AutoSize

    Write-Host ""
    Write-Host "===== Exported executable startup smoke test ====="
    $process = Start-Process -FilePath $exe -ArgumentList "--headless" -PassThru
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

    Write-Host "WINDOWS_BUILD_RESULT=SUCCESS"
}
catch {
    Write-Host ""
    Write-Host "WINDOWS_BUILD_RESULT=FAILED"
    Write-Host ($_ | Out-String)
    if ($_.ScriptStackTrace) { Write-Host $_.ScriptStackTrace }
    exit 1
}
finally {
    Stop-Transcript | Out-Null
}
