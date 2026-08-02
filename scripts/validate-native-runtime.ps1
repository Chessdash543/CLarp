[CmdletBinding()]
param(
    [string]$OutputDirectory =
        "artifacts/block-7/runtime-corpus"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$resolvedOutput = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot $OutputDirectory))
$compilerDll = Join-Path `
    $projectRoot `
    "src\CLarp.Cli\bin\Release\net10.0\clarp.dll"
$manifestPath = Join-Path $projectRoot "corpus\manifest.json"

if (-not (Test-Path -LiteralPath $compilerDll -PathType Leaf)) {
    throw "Compilador nao encontrado. Execute scripts/build.ps1 primeiro."
}

if (Test-Path -LiteralPath $resolvedOutput) {
    throw "A pasta de validacao ja existe: $resolvedOutput"
}

New-Item -ItemType Directory -Path $resolvedOutput | Out-Null
$manifest = Get-Content `
    -LiteralPath $manifestPath `
    -Raw `
    -Encoding UTF8 | ConvertFrom-Json
$cases = @($manifest.cases | Where-Object { $_.expect -eq "accept" })
$compiled = 0
$executed = 0
$policyBlocked = 0
$mismatches = [Collections.Generic.List[string]]::new()

foreach ($case in $cases) {
    $sourcePath = Join-Path `
        (Join-Path $projectRoot "corpus") `
        $case.path
    $outputPath = Join-Path `
        $resolvedOutput `
        "$($case.id)_$($case.name).exe"

    $buildOutput = @(
        & dotnet $compilerDll build $sourcePath -o $outputPath 2>&1 |
            ForEach-Object { $_.ToString() }
    )
    if ($LASTEXITCODE -ne 0) {
        $message = "$($case.id): build retornou $LASTEXITCODE - " +
            ($buildOutput -join " ")
        $mismatches.Add($message)
        continue
    }

    $compiled++
    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $outputPath
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.CreateNoWindow = $true

    try {
        $process = [Diagnostics.Process]::Start($startInfo)
        $stdout = $process.StandardOutput.ReadToEnd()
        $stderr = $process.StandardError.ReadToEnd()
        $process.WaitForExit()
        $executed++
    }
    catch [ComponentModel.Win32Exception] {
        if ($_.Exception.NativeErrorCode -eq 4551) {
            $policyBlocked++
            Write-Host "[POLITICA] $($case.id) - binario sem assinatura"
            continue
        }

        throw
    }

    $expectedExit = if ($null -eq $case.expectedExit) {
        0
    }
    else {
        [int]$case.expectedExit
    }
    $expectedStdout = if ($null -eq $case.expectedStdout) {
        ""
    }
    else {
        [string]$case.expectedStdout
    }
    $expectedStderr = if ($null -eq $case.expectedStderr) {
        ""
    }
    else {
        [string]$case.expectedStderr
    }

    if ($process.ExitCode -ne $expectedExit) {
        $message = "$($case.id): exit $($process.ExitCode); " +
            "esperado $expectedExit"
        $mismatches.Add($message)
        continue
    }

    if ($stdout -cne $expectedStdout) {
        $stdoutBase64 = [Convert]::ToBase64String(
            [Text.Encoding]::UTF8.GetBytes($stdout))
        $message = "$($case.id): stdout divergiu; " +
            "recebido-base64=$stdoutBase64"
        $mismatches.Add($message)
        continue
    }

    if ($stderr -cne $expectedStderr) {
        $stderrBase64 = [Convert]::ToBase64String(
            [Text.Encoding]::UTF8.GetBytes($stderr))
        $message = "$($case.id): stderr divergiu; " +
            "recebido-base64=$stderrBase64"
        $mismatches.Add($message)
        continue
    }

    Write-Host "[OK] $($case.id) - $($case.name)"
}

Write-Host ""
Write-Host "C Larp Runtime Windows x64 x Corpus"
Write-Host "=================================="
Write-Host "Casos aceitos:                  $($cases.Count)"
Write-Host "Executaveis compilados:         $compiled"
Write-Host "Executados pelo Windows:        $executed"
Write-Host "Bloqueados pela politica local: $policyBlocked"
Write-Host "Divergencias de execucao:       $($mismatches.Count)"

if ($mismatches.Count -gt 0) {
    Write-Host ""
    $mismatches | ForEach-Object { Write-Host "- $_" }
    throw "A validacao nativa encontrou divergencias."
}

if ($executed -eq 0) {
    throw "Nenhum binario pode ser executado neste Windows."
}

Write-Host ""
Write-Host "Todos os binarios executados produziram o resultado esperado."
