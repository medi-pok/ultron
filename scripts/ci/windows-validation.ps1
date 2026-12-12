param(
    [switch]$SkipGuiCapture
)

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

    # Godot's editor loads the Debug assembly for editor/runtime script discovery.
    # The earlier solution build only guaranteed Release output, which can leave
    # the editor unable to resolve res://Scripts/Main.cs even when compilation passed.
    Invoke-CheckedCommand -Label 'Build Godot desktop project (Debug assembly)' -Executable $dotnet -Arguments @(
        'build', (Join-Path $projectPath 'Ultron.Desktop.csproj'),
        '--configuration', 'Debug', '--no-restore'
    )

    Invoke-CheckedCommand -Label 'Import Godot project and build C# solution' -Executable $godot -Arguments @(
        '--headless', '--editor', '--path', $projectPath, '--build-solutions', '--quit', '--log-file', $editorLog
    )
    if (Select-String -Path $editorLog -Pattern 'ERROR:|SCRIPT ERROR:' -Quiet) {
        throw "Godot editor import reported script or resource errors. See $editorLog."
    }

    Invoke-CheckedCommand -Label 'Start Godot desktop scene headlessly' -Executable $godot -Arguments @(
        '--headless', '--audio-driver', 'Dummy', '--path', $projectPath, '--quit-after', '120', '--log-file', $runtimeLog
    )
    if (Select-String -Path $runtimeLog -Pattern 'ERROR:|SCRIPT ERROR:' -Quiet) {
        throw "Godot headless startup reported script or resource errors. See $runtimeLog."
    }

    if (-not $SkipGuiCapture) {
        Write-Host 'Launching the actual desktop scene and validating rendered window content.'
        $guiLog = Join-Path $artifactDirectory 'godot-gui-smoke.log'
        $screenshotPath = Join-Path $artifactDirectory 'ultron-desktop.png'

        Add-Type -TypeDefinition @'
    using System;
    using System.Runtime.InteropServices;

    public static class UltronWindowCapture
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    }
    '@

        Add-Type -AssemblyName System.Drawing
        $guiProcess = Start-Process -FilePath $godotGui -ArgumentList @('--path', $projectPath, '--log-file', $guiLog) -PassThru
        try {
            $windowReady = $false
            for ($attempt = 0; $attempt -lt 45; $attempt++) {
                Start-Sleep -Seconds 1
                $guiProcess.Refresh()
                if ($guiProcess.HasExited) {
                    throw "Godot GUI exited before rendering. Exit code: $($guiProcess.ExitCode)."
                }

                if ($guiProcess.MainWindowHandle -ne 0 -and $guiProcess.MainWindowTitle -like '*ULTRON*') {
                    $windowReady = $true
                    break
                }
            }
            if (-not $windowReady) {
                throw "Godot did not expose its initialized ULTRON window within 45 seconds. Window title: '$($guiProcess.MainWindowTitle)'."
            }

            $windowHandle = $guiProcess.MainWindowHandle
            [void][UltronWindowCapture]::ShowWindow($windowHandle, 9)
            [void][UltronWindowCapture]::SetForegroundWindow($windowHandle)
            Start-Sleep -Seconds 3

            $windowRect = New-Object UltronWindowCapture+RECT
            if (-not [UltronWindowCapture]::GetWindowRect($windowHandle, [ref]$windowRect)) {
                throw 'Could not read the ULTRON window bounds.'
            }

            $windowWidth = $windowRect.Right - $windowRect.Left
            $windowHeight = $windowRect.Bottom - $windowRect.Top
            if ($windowWidth -lt 800 -or $windowHeight -lt 500) {
                throw "ULTRON window bounds are unexpectedly small: ${windowWidth}x${windowHeight}."
            }

            $bitmap = New-Object System.Drawing.Bitmap($windowWidth, $windowHeight)
            $graphics = [System.Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.CopyFromScreen(
                    $windowRect.Left,
                    $windowRect.Top,
                    0,
                    0,
                    $bitmap.Size
                )

                $sampledColors = [System.Collections.Generic.HashSet[int]]::new()
                for ($y = 24; $y -lt $windowHeight; $y += 18) {
                    for ($x = 8; $x -lt $windowWidth; $x += 18) {
                        $pixel = $bitmap.GetPixel($x, $y)
                        $packedColor = ($pixel.R -shl 16) -bor ($pixel.G -shl 8) -bor $pixel.B
                        [void]$sampledColors.Add($packedColor)
                    }
                }

                # Preserve the actual capture even when the visual assertion fails. This lets
                # the artifact show whether the window is blank, occluded, or rendered incorrectly.
                $bitmap.Save($screenshotPath, [System.Drawing.Imaging.ImageFormat]::Png)
                Write-Host "Captured ULTRON window (${windowWidth}x${windowHeight}) at ($($windowRect.Left), $($windowRect.Top)); sampled $($sampledColors.Count) distinct colors."
                Write-Host "Diagnostic screenshot saved to: $screenshotPath"

                if ($sampledColors.Count -lt 25) {
                    throw "ULTRON window appears blank or unrendered: only $($sampledColors.Count) sampled colors were found. Diagnostic screenshot was preserved."
                }
            }
            finally {
                $graphics.Dispose()
                $bitmap.Dispose()
            }
        }
        finally {
            if ($guiProcess -and -not $guiProcess.HasExited) {
                Stop-Process -Id $guiProcess.Id -Force
            }
        }


    }
    else {
        Write-Host 'Skipping interactive GUI capture; hosted runner validation covers compilation, tests, editor import and headless startup.'
    }

    Write-Host 'Windows solution build, Core tests, Godot editor build, headless startup and headless startup passed.'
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
