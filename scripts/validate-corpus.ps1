[CmdletBinding()]
param(
    [string]$CorpusDirectory = "corpus"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$localAppData = Join-Path $projectRoot ".appdata"
$previousAppData = $env:APPDATA
$previousNugetPackages = $env:NUGET_PACKAGES

Push-Location $projectRoot
try {
    $env:APPDATA = $localAppData
    $env:NUGET_PACKAGES = Join-Path $projectRoot ".packages"
    dotnet run `
        --project src/CLarp.Cli/CLarp.Cli.csproj `
        -c Release `
        --no-restore `
        -- corpus validate $CorpusDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "A validação do corpus falhou com código $LASTEXITCODE."
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
}

