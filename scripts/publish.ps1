[CmdletBinding()]
param(
    [string]$OutputDirectory =
        "artifacts\block-8\windows-x64-self-contained",
    [string]$RuntimeIdentifier = "win-x64",
    [string]$NuGetSource = "https://api.nuget.org/v3/index.json"
)

$ErrorActionPreference = "Stop"
$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$blockRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts\block-8"))
$resolvedOutput = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot $OutputDirectory))
$localAppData = Join-Path $projectRoot ".appdata"
$localPackages = Join-Path $projectRoot ".packages"
$projectPath = Join-Path `
    $projectRoot `
    "src\CLarp.Cli\CLarp.Cli.csproj"
$nugetConfig = Join-Path $projectRoot "NuGet.Config"
$previousAppData = $env:APPDATA
$previousNugetPackages = $env:NUGET_PACKAGES

$blockPrefix = $blockRoot.TrimEnd(
    [IO.Path]::DirectorySeparatorChar) +
    [IO.Path]::DirectorySeparatorChar
if (-not $resolvedOutput.StartsWith(
        $blockPrefix,
        [StringComparison]::OrdinalIgnoreCase)) {
    throw "Output de publish fora de artifacts\block-8: $resolvedOutput"
}

if ($RuntimeIdentifier -cne "win-x64") {
    throw "A release Alpha 0.1 suporta somente o RID win-x64."
}

if (Test-Path -LiteralPath $resolvedOutput) {
    Remove-Item -LiteralPath $resolvedOutput -Recurse -Force
}

New-Item -ItemType Directory -Path $blockRoot -Force | Out-Null

Push-Location $projectRoot
try {
    $env:APPDATA = $localAppData
    $env:NUGET_PACKAGES = $localPackages

    dotnet restore $projectPath `
        --runtime $RuntimeIdentifier `
        --configfile $nugetConfig `
        --source $NuGetSource `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Restore win-x64 falhou com codigo $LASTEXITCODE."
    }

    dotnet publish $projectPath `
        -c Release `
        -r $RuntimeIdentifier `
        --self-contained true `
        --no-restore `
        -p:UseAppHost=true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:PublishTrimmed=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $resolvedOutput `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Publish self-contained falhou com codigo $LASTEXITCODE."
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
}

$compilerPath = Join-Path $resolvedOutput "clarp.exe"
if (-not (Test-Path -LiteralPath $compilerPath -PathType Leaf)) {
    throw "Publish nao produziu clarp.exe."
}

$unexpected = @(
    Get-ChildItem -LiteralPath $resolvedOutput -File |
        Where-Object { $_.Name -cne "clarp.exe" }
)
if ($unexpected.Count -gt 0) {
    $unexpectedNames = (
        $unexpected |
            ForEach-Object { $_.Name }
    ) -join ", "
    throw "Publish single-file deixou arquivos inesperados: $unexpectedNames"
}

$compiler = Get-Item -LiteralPath $compilerPath
Write-Host ""
Write-Host "Publish portatil concluido."
Write-Host "Arquivo: $($compiler.FullName)"
Write-Host "Bytes:   $($compiler.Length)"
