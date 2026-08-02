[CmdletBinding()]
param(
    [ValidateSet("Debug", "Release")]
    [string]$Configuration = "Release"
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
        --project tests/CLarp.SmokeTests/CLarp.SmokeTests.csproj `
        -c $Configuration `
        --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "Os testes falharam com código $LASTEXITCODE."
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
}
