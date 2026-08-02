[CmdletBinding()]
param(
    [string]$OutputDirectory = "..\outputs"
)

$ErrorActionPreference = "Stop"
$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$resolvedOutput = if ([IO.Path]::IsPathRooted($OutputDirectory)) {
    [IO.Path]::GetFullPath($OutputDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $OutputDirectory))
}
$publishedCompiler = Join-Path `
    $projectRoot `
    "artifacts\alpha-9\windows-x64-self-contained\clarp.exe"
$portableCompiler = Join-Path `
    $resolvedOutput `
    "C_LARP_COMPILADOR_0.1.0-alpha.9_WINDOWS_X64.exe"
$portableZip = Join-Path `
    $resolvedOutput `
    "C_LARP_COMPILADOR_0.1.0-alpha.9_WINDOWS_X64_PORTATIL.zip"
$portableChecksum = Join-Path `
    $resolvedOutput `
    "C_LARP_COMPILADOR_0.1.0-alpha.9_WINDOWS_X64.sha256"
$previousAppData = $env:APPDATA
$previousNugetPackages = $env:NUGET_PACKAGES
$approvedAlpha8 = @{
    "C_LARP_COMPILADOR_0.1.0-alpha.8_WINDOWS_X64_PORTATIL.zip" =
        "EB18D073DD8E8DE712D6FFA9D266BE55F2B810FC7AB79F00E4530B06A490F35B"
    "C_LARP_COMPILADOR_0.1.0-alpha.8_WINDOWS_X64.exe" =
        "614452063B48E62D48076D9270465881FD9F24D52CB7FE61937E9EEC4E9B1541"
    "C_LARP_COMPILADOR_0.1.0-alpha.8_WINDOWS_X64.sha256" =
        "D2A7AEC1C079B297C70F43A00C9C397E2D7639B9C0495B191A5F2AC94AE8C83E"
    "C_LARP_COMPILADOR_0.1.0-alpha.8_RELATORIO_FINAL.md" =
        "7A2077DD22FB1FEF400458F2F813BB62F18E2456B484E67EB5F6463DC3BA533F"
}

function Invoke-ReleaseStep {
    param(
        [string]$Name,
        [scriptblock]$Action
    )

    Write-Host ""
    Write-Host "=== $Name ===" -ForegroundColor Cyan
    & $Action
}

function Assert-ApprovedAlpha8 {
    if (-not (Test-Path -LiteralPath $resolvedOutput -PathType Container)) {
        throw "A pasta que contem os artefatos Alpha 8 nao existe."
    }

    $actualFiles = @(
        Get-ChildItem `
            -LiteralPath $resolvedOutput `
            -File `
            -Filter "*alpha.8*"
    )
    if ($actualFiles.Count -ne $approvedAlpha8.Count) {
        throw (
            "O conjunto historico Alpha 8 divergiu: esperado " +
            "$($approvedAlpha8.Count), encontrado $($actualFiles.Count).")
    }

    foreach ($entry in $approvedAlpha8.GetEnumerator()) {
        $path = Join-Path $resolvedOutput $entry.Key
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "Artefato historico Alpha 8 ausente: $($entry.Key)"
        }
        $actualHash = (
            Get-FileHash -LiteralPath $path -Algorithm SHA256
        ).Hash
        if ($actualHash -cne $entry.Value) {
            throw "Hash historico Alpha 8 divergiu: $($entry.Key)"
        }
    }
}

Assert-ApprovedAlpha8
Push-Location $projectRoot
try {
    $env:APPDATA = Join-Path $projectRoot ".appdata"
    $env:NUGET_PACKAGES = Join-Path $projectRoot ".packages"

    Invoke-ReleaseStep "1/13 Compilar toda a solucao" {
        & (Join-Path $PSScriptRoot "build.ps1") -Configuration Release
    }
    Invoke-ReleaseStep "2/13 Executar smoke tests" {
        & (Join-Path $PSScriptRoot "test.ps1") -Configuration Release
    }
    Invoke-ReleaseStep "3/13 Validar corpus" {
        & (Join-Path $PSScriptRoot "validate-corpus.ps1")
    }
    Invoke-ReleaseStep "4/13 Validar lexer" {
        & (Join-Path $PSScriptRoot "validate-lexer.ps1")
    }
    Invoke-ReleaseStep "5/13 Validar parser" {
        & (Join-Path $PSScriptRoot "validate-parser.ps1")
    }
    Invoke-ReleaseStep "6/13 Validar semantica" {
        & (Join-Path $PSScriptRoot "validate-semantics.ps1")
    }
    Invoke-ReleaseStep "7/13 Validar IR tipada" {
        & (Join-Path $PSScriptRoot "validate-ir.ps1")
    }
    Invoke-ReleaseStep "8/13 Validar backend nativo" {
        & (Join-Path $PSScriptRoot "validate-backend.ps1")
    }
    Invoke-ReleaseStep "9/13 Validar fluxo ponta a ponta" {
        & (Join-Path $PSScriptRoot "validate-end-to-end.ps1")
    }
    Invoke-ReleaseStep "10/13 Publicar executavel autocontido" {
        & (Join-Path $PSScriptRoot "publish-alpha-9.ps1")
        if (-not (Test-Path -LiteralPath $publishedCompiler -PathType Leaf)) {
            throw "Executavel publicado nao foi encontrado."
        }
    }
    Invoke-ReleaseStep "11/13 Empacotar a Alpha 9" {
        & (Join-Path $PSScriptRoot "package-alpha-9.ps1") `
            -OutputDirectory $OutputDirectory
    }
    Invoke-ReleaseStep "12/13 Testar o EXE final no terminal real" {
        dotnet run `
            --project tools/CLarp.TerminalHarness/CLarp.TerminalHarness.csproj `
            -c Release `
            --no-build `
            -- `
            $portableCompiler `
            --timeout 120
        if ($LASTEXITCODE -ne 0) {
            throw "O editor terminal do EXE final falhou no teste ConPTY."
        }
    }
    Invoke-ReleaseStep "13/13 Auditar o pacote final" {
        & (Join-Path $PSScriptRoot "audit-package-alpha-9.ps1") `
            -ZipPath $portableZip `
            -PortableExePath $portableCompiler `
            -ChecksumPath $portableChecksum
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
    Assert-ApprovedAlpha8
}

Write-Host ""
Write-Host "RELEASE ALPHA 9 APROVADA" -ForegroundColor Green
Write-Host "Artefatos: $resolvedOutput"
Write-Host "Os artefatos Alpha 8 permaneceram inalterados."
