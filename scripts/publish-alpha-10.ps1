[CmdletBinding()]
param(
    [string]$OutputDirectory =
        "artifacts\alpha-10\windows-x64-self-contained",
    [string]$NuGetSource =
        "https://api.nuget.org/v3/index.json"
)

$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "publish-alpha-9.ps1") `
    -OutputDirectory $OutputDirectory `
    -RuntimeIdentifier "win-x64" `
    -NuGetSource $NuGetSource `
    -ReleaseVersion "0.1.0-alpha.10" `
    -ReleaseTag "alpha-10"
