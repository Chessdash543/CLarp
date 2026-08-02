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
    dotnet build CLarp.slnx `
        -c $Configuration `
        --nologo `
        --configfile (Join-Path $projectRoot "NuGet.Config")
    if ($LASTEXITCODE -ne 0) {
        throw "A compilação falhou com código $LASTEXITCODE."
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
}
