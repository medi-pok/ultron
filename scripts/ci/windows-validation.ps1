param()

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifactDirectory = Join-Path $repoRoot 'artifacts'
$transcriptPath = Join-Path $artifactDirectory 'windows-validation.log'
$testResultsDirectory = Join-Path $artifactDirectory 'TestResults'
$dotnetInstallDirectory = Join-Path $env:TEMP 'ultron-dotnet-10'
$godotDirectory = Join-Path $env:TEMP 'ultron-godot-4.8'
$godotArchive = Join-Path $env:TEMP 'Godot_v4.8-stable_mono_win64.zip'
$godotUrl = 'https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_win64.zip'
$godotSha256 = 'b541d52f0da14d4e568d1bea2a60f3d3d35fd3598d9ccf18c831ba5b276dadf6'
$failure = $null

New-Item -ItemType Directory -Force -Path $artifactDirectory, $testResultsDirectory | Out-Null
Start-Transcript -Path $transcriptPath -Force | Out-Null

function Invoke-CheckedCommand {
    param(
        [Parameter(Mandatory = $true)][string]$Label,
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter()][string[]]$Arguments = @()
    )

    Write-Host "===== $Label ====="
    & $Executable @Arguments
    $commandExitCode = $LASTEXITCODE
    if ($commandExitCode -ne 0) {
        throw "$Label failed with exit code $commandExitCode."
    }
}

try {
    Set-Location $repoRoot

    Write-Host 'Installing the pinned .NET 10 SDK required by global.json.'
    $dotnetInstallScript = Join-Path $env:TEMP 'dotnet-install.ps1'
    Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $dotnetInstallScript
    & $dotnetInstallScript -Version '10.0.100' -InstallDir $dotnetInstallDirectory -NoPath
    if (-not (Test-Path -LiteralPath (Join-Path $dotnetInstallDirectory 'dotnet.exe'))) {
        throw 'The .NET SDK installer completed without creating dotnet.exe.'
    }
    $env:DOTNET_ROOT = $dotnetInstallDirectory
    $env:PATH = "$dotnetInstallDirectory;$env:PATH"
    $dotnet = Join-Path $dotnetInstallDirectory 'dotnet.exe'
    Invoke-CheckedCommand -Label '.NET SDK information' -Executable $dotnet -Arguments @('--info')

    Write-Host 'Downloading the official Godot 4.8 .NET/Mono Windows x64 build.'
    Invoke-WebRequest -Uri $godotUrl -OutFile $godotArchive
    $actualHash = (Get-FileHash -Path $godotArchive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actualHash -ne $godotSha256) {
        throw "Godot archive SHA256 mismatch. Expected $godotSha256, got $actualHash."
    }
    Expand-Archive -Path $godotArchive -DestinationPath $godotDirectory -Force
    $godot = Get-ChildItem -Path $godotDirectory -Filter 'Godot_v4.8-stable_mono_win64_console.exe' -Recurse |
        Select-Object -First 1 -ExpandProperty FullName
    $godotGui = Get-ChildItem -Path $godotDirectory -Filter 'Godot_v4.8-stable_mono_win64.exe' -Recurse |
        Select-Object -First 1 -ExpandProperty FullName
    if (-not $godot) {
        throw 'The expected Godot 4.8 .NET console executable was not found in the official archive.'
    }
    if (-not $godotGui) {
        throw 'The expected Godot 4.8 .NET GUI executable was not found in the official archive.'
    }
    Invoke-CheckedCommand -Label 'Godot version' -Executable $godot -Arguments @('--version')

    Invoke-CheckedCommand -Label 'Restore complete solution' -Executable $dotnet -Arguments @('restore', 'ULTRON.sln')
    Invoke-CheckedCommand -Label 'Build complete solution (Release)' -Executable $dotnet -Arguments @('build', 'ULTRON.sln', '--configuration', 'Release', '--no-restore')
    Invoke-CheckedCommand -Label 'Run Core tests (Release)' -Executable $dotnet -Arguments @(
        'test',
        'tests/Ultron.Core.Tests/Ultron.Core.Tests.csproj',
        '--configuration', 'Release',
        '--no-build',
        '--no-restore',
        '--logger', 'trx;LogFileName=ultron-windows-core-tests.trx',
        '--results-directory', $testResultsDirectory
    )

    $projectPath = Join-Path $repoRoot 'src/Ultron.Desktop'
    $editorLog = Join-Path $artifactDirectory 'godot-editor-build.log'
    $runtimeLog = Join-Path $artifactDirectory 'godot-headless-smoke.log'
    Invoke-CheckedCommand -Label 'Import Godot project and build C# solution' -Executable $godot -Arguments @(
        '--headless', '--editor', '--path', $projectPath, '--build-solutions', '--quit', '--log-file', $editorLog
    )
    Invoke-CheckedCommand -Label 'Start Godot desktop scene headlessly' -Executable $godot -Arguments @(
        '--headless', '--audio-driver', 'Dummy', '--path', $projectPath, '--quit-after', '120', '--log-file', $runtimeLog
    )

    Write-Host 'Launching the actual desktop scene on the Windows GUI executor.'
    $guiLog = Join-Path $artifactDirectory 'godot-gui-smoke.log'
    $screenshotPath = Join-Path $artifactDirectory 'ultron-desktop.png'
    $guiProcess = Start-Process -FilePath $godotGui -ArgumentList @('--path', $projectPath, '--log-file', $guiLog) -PassThru
    try {
        $windowReady = $false
        for ($attempt = 0; $attempt -lt 30; $attempt++) {
            Start-Sleep -Seconds 1
            $guiProcess.Refresh()
            if ($guiProcess.HasExited) {
                throw "Godot GUI exited before a window appeared. Exit code: $($guiProcess.ExitCode)."
            }
            if ($guiProcess.MainWindowHandle -ne 0) {
                $windowReady = $true
                break
            }
        }
        if (-not $windowReady) {
            throw 'Godot GUI did not expose a desktop window within 30 seconds.'
        }

        Add-Type -AssemblyName System.Windows.Forms
        Add-Type -AssemblyName System.Drawing
        $screenBounds = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bitmap = New-Object System.Drawing.Bitmap($screenBounds.Width, $screenBounds.Height)
        $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
        try {
            $graphics.CopyFromScreen($screenBounds.X, $screenBounds.Y, 0, 0, $screenBounds.Size)
            $bitmap.Save($screenshotPath, [System.Drawing.Imaging.ImageFormat]::Png)
        }
        finally {
            $graphics.Dispose()
            $bitmap.Dispose()
        }
        Write-Host "Captured Windows desktop screenshot: $screenshotPath"
    }
    finally {
        if ($guiProcess -and -not $guiProcess.HasExited) {
            Stop-Process -Id $guiProcess.Id -Force
        }
    }

    Write-Host 'Windows solution build, Core tests, Godot editor build, headless startup and GUI screenshot passed.'
}
catch {
    $failure = $_
    Write-Error $_
}
finally {
    Stop-Transcript | Out-Null
}

if ($failure) {
    exit 1
}
