[CmdletBinding()]
param(
    [string]$OutputDirectory = "..\outputs"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$stage = Join-Path $projectRoot "artifacts\block-6\package-root"
$publish = Join-Path `
    $projectRoot `
    "artifacts\block-6\windows-x64-framework-dependent"
$resolvedOutput = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot $OutputDirectory))
$zipPath = Join-Path `
    $resolvedOutput `
    "C_LARP_BLOCO_6_IR_TIPADA_ALPHA_0.1.0.zip"

if (Test-Path -LiteralPath $stage) {
    throw "O diretório de estágio já existe: $stage"
}

if (Test-Path -LiteralPath $zipPath) {
    throw "O pacote já existe: $zipPath"
}

New-Item -ItemType Directory -Path $stage | Out-Null
New-Item -ItemType Directory -Path (Join-Path $stage "docs") | Out-Null

@(
    "clarp.exe",
    "clarp.dll",
    "clarp.deps.json",
    "clarp.runtimeconfig.json"
) | ForEach-Object {
    Copy-Item `
        -LiteralPath (Join-Path $publish $_) `
        -Destination $stage
}

Copy-Item `
    -LiteralPath (Join-Path $projectRoot "corpus") `
    -Destination $stage `
    -Recurse
Copy-Item `
    -LiteralPath (Join-Path $projectRoot "examples") `
    -Destination $stage `
    -Recurse
Copy-Item `
    -LiteralPath (Join-Path $projectRoot "docs\QUICKSTART_BLOCK_6.md") `
    -Destination (Join-Path $stage "LEIA-ME.md")

@(
    "SCOPE_V0.1.md",
    "LEXICAL_SPEC_V0.1.md",
    "SYNTAX_SPEC_V0.1.md",
    "SEMANTIC_SPEC_V0.1.md",
    "TYPED_IR_SPEC_V0.1.md",
    "DIAGNOSTICS_V0.1.md",
    "STATUS.md"
) | ForEach-Object {
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "docs\$_") `
        -Destination (Join-Path $stage "docs")
}

Copy-Item `
    -LiteralPath (Join-Path $projectRoot "docs\reports\BLOCK_6_REPORT.md") `
    -Destination (Join-Path $stage "docs")

New-Item -ItemType Directory -Path $resolvedOutput -Force | Out-Null
Compress-Archive `
    -Path (Join-Path $stage "*") `
    -DestinationPath $zipPath `
    -CompressionLevel Optimal

Get-Item -LiteralPath $zipPath
