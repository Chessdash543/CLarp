[CmdletBinding()]
param(
    [ValidateSet("linux-x64", "linux-musl-x64")]
    [string]$RuntimeIdentifier = "linux-x64",
    [string]$OutputDirectory = "../outputs"
)

$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "package-linux-x64.ps1") `
    -RuntimeIdentifier $RuntimeIdentifier `
    -OutputDirectory $OutputDirectory `
    -ReleaseVersion "0.1.0-alpha.10" `
    -ReleaseTag "alpha-10" `
    -QuickStartFile "docs/QUICKSTART_LINUX_X64_ALPHA_10.md"
