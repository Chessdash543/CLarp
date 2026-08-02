[CmdletBinding()]
param(
    [string]$OutputDirectory = "..\outputs",
    [string]$PublishedDirectory =
        "artifacts\alpha-10\windows-x64-self-contained"
)

$ErrorActionPreference = "Stop"
& (Join-Path $PSScriptRoot "package-alpha-9.ps1") `
    -OutputDirectory $OutputDirectory `
    -PublishedDirectory $PublishedDirectory `
    -ReleaseVersion "0.1.0-alpha.10" `
    -ReleaseTag "alpha-10" `
    -QuickStartFile "docs\QUICKSTART_ALPHA_10.md"
