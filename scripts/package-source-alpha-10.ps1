[CmdletBinding()]
param(
    [string]$OutputDirectory = "../outputs"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$releaseVersion = "0.1.0-alpha.10"
$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$releaseRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts/alpha-10"))
$stage = Join-Path $releaseRoot "source-package-root"
$resolvedOutput = if ([IO.Path]::IsPathRooted($OutputDirectory)) {
    [IO.Path]::GetFullPath($OutputDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $OutputDirectory))
}
$baseName =
    "C_LARP_COMPILADOR_${releaseVersion}_CODIGO_FONTE_WINDOWS_LINUX"
$zipPath = Join-Path $resolvedOutput "$baseName.zip"
$checksumPath = Join-Path $resolvedOutput "$baseName.sha256"
$utf8 = [Text.UTF8Encoding]::new($false)

function Assert-DescendantPath {
    param(
        [string]$Path,
        [string]$Root,
        [string]$Description
    )

    $resolvedPath = [IO.Path]::GetFullPath($Path)
    $resolvedRoot = [IO.Path]::GetFullPath($Root)
    $rootPrefix = $resolvedRoot.TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar
    if (-not $resolvedPath.StartsWith(
            $rootPrefix,
            [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description fora da raiz permitida: $resolvedPath"
    }
}

Assert-DescendantPath `
    -Path $stage `
    -Root $releaseRoot `
    -Description "Stage do codigo-fonte"

$sourceDirectories = @(
    "corpus",
    "docs",
    "examples",
    "scripts",
    "src",
    "tests",
    "tools"
)
$sourceFiles = @(
    ".gitignore",
    "AVISO-ALPHA.md",
    "CLarp.slnx",
    "Directory.Build.props",
    "global.json",
    "NuGet.Config",
    "README.md"
)

foreach ($relativePath in $sourceDirectories + $sourceFiles) {
    $requiredPath = Join-Path $projectRoot $relativePath
    if (-not (Test-Path -LiteralPath $requiredPath)) {
        throw "Item obrigatorio nao encontrado: $requiredPath"
    }
}

New-Item -ItemType Directory -Path $releaseRoot -Force |
    Out-Null
New-Item -ItemType Directory -Path $resolvedOutput -Force |
    Out-Null
if (Test-Path -LiteralPath $stage) {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
foreach ($oldFile in @($zipPath, $checksumPath)) {
    if (Test-Path -LiteralPath $oldFile) {
        Remove-Item -LiteralPath $oldFile -Force
    }
}

New-Item -ItemType Directory -Path $stage | Out-Null
try {
    $projectPrefix = $projectRoot.TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar

    foreach ($relativeFile in $sourceFiles) {
        $destination = Join-Path $stage $relativeFile
        $destinationDirectory = Split-Path -Parent $destination
        New-Item `
            -ItemType Directory `
            -Path $destinationDirectory `
            -Force |
            Out-Null
        Copy-Item `
            -LiteralPath (Join-Path $projectRoot $relativeFile) `
            -Destination $destination
    }

    foreach ($relativeDirectory in $sourceDirectories) {
        $directoryPath = Join-Path $projectRoot $relativeDirectory
        foreach ($sourceFile in Get-ChildItem `
                -LiteralPath $directoryPath `
                -Recurse `
                -Force `
                -File) {
            $relative = $sourceFile.FullName.Substring(
                $projectPrefix.Length)
            if ($relative -match '(^|[\\/])(bin|obj)([\\/]|$)') {
                continue
            }

            $destination = Join-Path $stage $relative
            New-Item `
                -ItemType Directory `
                -Path (Split-Path -Parent $destination) `
                -Force |
                Out-Null
            Copy-Item `
                -LiteralPath $sourceFile.FullName `
                -Destination $destination
        }
    }

    $sourceRelease = [ordered]@{
        schemaVersion = 1
        product = "C Larp Compiler"
        compilerVersion = $releaseVersion
        languageVersion = "0.1"
        package = "source"
        hosts = @("windows-x64", "linux-x64")
        generatedArtifactsIncluded = $false
        buildOutputsIncluded = $false
    }
    [IO.File]::WriteAllText(
        (Join-Path $stage "RELEASE-SOURCE.json"),
        ($sourceRelease | ConvertTo-Json -Depth 4) + "`n",
        $utf8)

    $stagePrefix = [IO.Path]::GetFullPath($stage).TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar
    $manifestLines = @(
        Get-ChildItem -LiteralPath $stage -Recurse -Force -File |
            Where-Object { $_.Name -cne "MANIFEST-SHA256.txt" } |
            ForEach-Object {
                $relative = $_.FullName.Substring(
                    $stagePrefix.Length).Replace("\", "/")
                $hash = (
                    Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256
                ).Hash
                [pscustomobject]@{
                    Path = $relative
                    Line = "$hash *$relative"
                }
            } |
            Sort-Object Path |
            ForEach-Object { $_.Line }
    )
    if ($manifestLines.Count -eq 0) {
        throw "Stage de codigo-fonte vazio."
    }
    [IO.File]::WriteAllText(
        (Join-Path $stage "MANIFEST-SHA256.txt"),
        ($manifestLines -join "`n") + "`n",
        $utf8)

    [IO.Compression.ZipFile]::CreateFromDirectory(
        $stage,
        $zipPath,
        [IO.Compression.CompressionLevel]::Optimal,
        $false)

    $zipHash = (
        Get-FileHash -LiteralPath $zipPath -Algorithm SHA256
    ).Hash
    [IO.File]::WriteAllText(
        $checksumPath,
        "$zipHash *$([IO.Path]::GetFileName($zipPath))`n",
        $utf8)
}
finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}

foreach ($artifact in @($zipPath, $checksumPath)) {
    if (-not (Test-Path -LiteralPath $artifact -PathType Leaf)) {
        throw "Artefato de codigo-fonte nao foi criado: $artifact"
    }
}

Write-Host ""
Write-Host "Pacote de codigo-fonte $releaseVersion criado."
Write-Host "ZIP:      $zipPath"
Write-Host "SHA-256:  $checksumPath"
