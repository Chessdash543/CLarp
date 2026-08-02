[CmdletBinding()]
param(
    [string]$OutputDirectory = "..\outputs",
    [string]$PublishedDirectory =
        "artifacts\block-8\windows-x64-self-contained"
)

$ErrorActionPreference = "Stop"
$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$blockRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts\block-8"))
$stage = Join-Path $blockRoot "package-root"
$publish = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot $PublishedDirectory))
$resolvedOutput = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot $OutputDirectory))
$releaseBase = "C_LARP_COMPILADOR_0.1.0-alpha.8_WINDOWS_X64"
$zipName = "$releaseBase`_PORTATIL.zip"
$exeName = "$releaseBase.exe"
$checksumName = "$releaseBase.sha256"
$zipPath = Join-Path $resolvedOutput $zipName
$portableExePath = Join-Path $resolvedOutput $exeName
$checksumPath = Join-Path $resolvedOutput $checksumName
$publishedCompiler = Join-Path $publish "clarp.exe"

$blockPrefix = $blockRoot.TrimEnd(
    [IO.Path]::DirectorySeparatorChar) +
    [IO.Path]::DirectorySeparatorChar
$resolvedStage = [IO.Path]::GetFullPath($stage)
if (-not $resolvedStage.StartsWith(
        $blockPrefix,
        [StringComparison]::OrdinalIgnoreCase)) {
    throw "Stage fora de artifacts\block-8: $resolvedStage"
}

if (-not (Test-Path -LiteralPath $publishedCompiler -PathType Leaf)) {
    throw "clarp.exe self-contained nao encontrado. Execute publish.ps1."
}

New-Item -ItemType Directory -Path $resolvedOutput -Force | Out-Null
if (Test-Path -LiteralPath $resolvedStage) {
    Remove-Item -LiteralPath $resolvedStage -Recurse -Force
}

foreach ($oldFile in @($zipPath, $portableExePath, $checksumPath)) {
    if (Test-Path -LiteralPath $oldFile) {
        Remove-Item -LiteralPath $oldFile -Force
    }
}

New-Item -ItemType Directory -Path $resolvedStage | Out-Null
try {
    Copy-Item `
        -LiteralPath $publishedCompiler `
        -Destination (Join-Path $resolvedStage "clarp.exe")
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "corpus") `
        -Destination $resolvedStage `
        -Recurse
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "examples") `
        -Destination $resolvedStage `
        -Recurse
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "docs") `
        -Destination $resolvedStage `
        -Recurse
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "docs\QUICKSTART_BLOCK_8.md") `
        -Destination (Join-Path $resolvedStage "LEIA-ME.md")
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "AVISO-ALPHA.md") `
        -Destination $resolvedStage

    $release = [ordered]@{
        schemaVersion = 1
        product = "C Larp Compiler"
        compilerVersion = "0.1.0-alpha.8"
        languageVersion = "0.1"
        target = "windows-x64"
        distribution = "self-contained-single-file"
        dotnetRequired = $false
        experimental = $true
    }
    $utf8 = [Text.UTF8Encoding]::new($false)
    [IO.File]::WriteAllText(
        (Join-Path $resolvedStage "RELEASE.json"),
        ($release | ConvertTo-Json) + "`n",
        $utf8)

    $stagePrefix = $resolvedStage.TrimEnd(
        [IO.Path]::DirectorySeparatorChar) +
        [IO.Path]::DirectorySeparatorChar
    $manifestLines = @(
        Get-ChildItem -LiteralPath $resolvedStage -Recurse -File |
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
    [IO.File]::WriteAllText(
        (Join-Path $resolvedStage "MANIFEST-SHA256.txt"),
        ($manifestLines -join "`n") + "`n",
        $utf8)

    Compress-Archive `
        -Path (Join-Path $resolvedStage "*") `
        -DestinationPath $zipPath `
        -CompressionLevel Optimal

    Copy-Item `
        -LiteralPath $publishedCompiler `
        -Destination $portableExePath

    $zipHash = (
        Get-FileHash -LiteralPath $zipPath -Algorithm SHA256
    ).Hash
    $exeHash = (
        Get-FileHash -LiteralPath $portableExePath -Algorithm SHA256
    ).Hash
    $checksumLines = @(
        "$zipHash *$zipName",
        "$exeHash *$exeName"
    )
    [IO.File]::WriteAllText(
        $checksumPath,
        ($checksumLines -join "`n") + "`n",
        $utf8)
}
finally {
    if (Test-Path -LiteralPath $resolvedStage) {
        Remove-Item -LiteralPath $resolvedStage -Recurse -Force
    }
}

Write-Host ""
Write-Host "Pacote final criado."
Write-Host "ZIP:      $zipPath"
Write-Host "EXE:      $portableExePath"
Write-Host "SHA-256:  $checksumPath"
