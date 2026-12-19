[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$OfficePackZip,

    [Parameter(Mandatory = $true)]
    [string]$FurniturePackZip
)

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot
$assetRoot = Join-Path $repoRoot "src/Ultron.Desktop/Assets/ThirdParty"
$stagingRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("ultron-office-assets-" + [guid]::NewGuid().ToString("N"))
$allowedExtensions = @(
    ".glb", ".gltf", ".fbx", ".obj", ".mtl", ".blend",
    ".png", ".jpg", ".jpeg", ".webp", ".tga", ".svg",
    ".txt", ".md", ".pdf", ".json"
)

function Import-VerifiedArchive {
    param(
        [Parameter(Mandatory = $true)][string]$ArchivePath,
        [Parameter(Mandatory = $true)][string]$DestinationName,
        [Parameter(Mandatory = $true)][string]$ExpectedAssetHint
    )

    $resolvedArchive = (Resolve-Path -LiteralPath $ArchivePath).Path
    if ([System.IO.Path]::GetExtension($resolvedArchive) -ne ".zip") {
        throw "Expected a .zip archive: $resolvedArchive"
    }

    $destination = Join-Path $assetRoot $DestinationName
    if (Test-Path -LiteralPath $destination) {
        throw "Destination already exists; refusing to overwrite: $destination"
    }

    $stage = Join-Path $stagingRoot $DestinationName
    New-Item -ItemType Directory -Path $stage -Force | Out-Null

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($resolvedArchive)
    $extractedFiles = [System.Collections.Generic.List[string]]::new()

    try {
        foreach ($entry in $archive.Entries) {
            if ([string]::IsNullOrWhiteSpace($entry.Name)) { continue }

            $relative = $entry.FullName.Replace('\', '/')
            if ($relative.StartsWith('/') -or $relative -match '(^|/)\.\.(/|$)' -or $relative -match '^[A-Za-z]:') {
                throw "Unsafe archive path rejected: $($entry.FullName)"
            }

            $extension = [System.IO.Path]::GetExtension($entry.Name).ToLowerInvariant()
            if ($extension -notin $allowedExtensions) { continue }

            $target = [System.IO.Path]::GetFullPath((Join-Path $stage ($relative -replace '/', [System.IO.Path]::DirectorySeparatorChar)))
            $stageFull = [System.IO.Path]::GetFullPath($stage) + [System.IO.Path]::DirectorySeparatorChar
            if (-not $target.StartsWith($stageFull, [System.StringComparison]::OrdinalIgnoreCase)) {
                throw "Archive entry escaped staging directory: $($entry.FullName)"
            }

            New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
            $inputStream = $entry.Open()
            $outputStream = [System.IO.File]::Create($target)
            try {
                $inputStream.CopyTo($outputStream)
            }
            finally {
                $outputStream.Dispose()
                $inputStream.Dispose()
            }
            $extractedFiles.Add($target)
        }
    }
    finally {
        $archive.Dispose()
    }

    $models = @($extractedFiles | Where-Object {
        [System.IO.Path]::GetExtension($_).ToLowerInvariant() -in @(".glb", ".gltf", ".fbx", ".obj", ".blend")
    })
    if ($models.Count -eq 0) {
        throw "No supported 3D model files found in $resolvedArchive"
    }

    $licenseFiles = @($extractedFiles | Where-Object {
        (Split-Path -Leaf $_) -match '(?i)(license|licence|copying|readme|credits)'
    })
    if ($licenseFiles.Count -eq 0) {
        throw "No license/readme/credits file found in $resolvedArchive. Review the archive manually before importing."
    }

    New-Item -ItemType Directory -Path $assetRoot -Force | Out-Null
    Move-Item -LiteralPath $stage -Destination $destination

    $manifest = [ordered]@{
        creator = $ExpectedAssetHint
        archive = [System.IO.Path]::GetFileName($resolvedArchive)
        archiveSha256 = (Get-FileHash -LiteralPath $resolvedArchive -Algorithm SHA256).Hash
        importedAtUtc = [DateTime]::UtcNow.ToString("o")
        modelFiles = @($models | ForEach-Object {
            $_.Substring($stage.Length).TrimStart([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar).Replace('\', '/')
        })
        licenseFiles = @($licenseFiles | ForEach-Object {
            $_.Substring($stage.Length).TrimStart([System.IO.Path]::DirectorySeparatorChar, [System.IO.Path]::AltDirectorySeparatorChar).Replace('\', '/')
        })
        note = "Review the included license text and confirm redistribution rights before packaging."
    }

    $manifestPath = Join-Path $destination "ultron-import-manifest.json"
    $manifest | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $manifestPath -Encoding utf8
    Write-Host "Imported $($models.Count) model files to $destination"
    Write-Host "License/readme files preserved: $($licenseFiles.Count)"
}

try {
    Import-VerifiedArchive -ArchivePath $OfficePackZip -DestinationName "MrEliptik-Office-Low-Poly" -ExpectedAssetHint "MrEliptik — Office Low Poly Pack (CC0 1.0 listing)"
    Import-VerifiedArchive -ArchivePath $FurniturePackZip -DestinationName "Quaternius-Furniture-Pack" -ExpectedAssetHint "Quaternius — Furniture Pack (CC0 listing)"
    Write-Host "Import staging completed. Inspect the imported models in Godot before wiring them into the scene."
}
finally {
    if (Test-Path -LiteralPath $stagingRoot) {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force
    }
}
