[CmdletBinding()]
param(
    [ValidateSet("linux-x64", "linux-musl-x64")]
    [string]$RuntimeIdentifier = "linux-x64",
    [string]$OutputDirectory = "",
    [string]$NuGetSource =
        "https://api.nuget.org/v3/index.json"
)

$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "publish-linux-x64.ps1") `
    -RuntimeIdentifier $RuntimeIdentifier `
    -OutputDirectory $OutputDirectory `
    -NuGetSource $NuGetSource `
    -ReleaseVersion "0.1.0-alpha.10" `
    -ReleaseTag "alpha-10"
