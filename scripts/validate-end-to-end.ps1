[CmdletBinding()]
param(
    [string]$CorpusDirectory = "corpus",
    [string]$CompilerPath =
        "src\CLarp.Cli\bin\Release\net10.0\clarp.exe"
)

$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
$corpusRoot = if ([IO.Path]::IsPathRooted($CorpusDirectory)) {
    [IO.Path]::GetFullPath($CorpusDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $CorpusDirectory))
}
$manifestPath = Join-Path $corpusRoot "manifest.json"
$resolvedCompilerPath = if ([IO.Path]::IsPathRooted($CompilerPath)) {
    [IO.Path]::GetFullPath($CompilerPath)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $CompilerPath))
}

if (-not (Test-Path -LiteralPath $resolvedCompilerPath -PathType Leaf)) {
    throw "Compilador nao encontrado. Execute scripts/build.ps1 primeiro."
}

$manifest = Get-Content `
    -LiteralPath $manifestPath `
    -Raw `
    -Encoding UTF8 | ConvertFrom-Json
$accepted = @($manifest.cases | Where-Object { $_.expect -eq "accept" })
$rejected = @($manifest.cases | Where-Object { $_.expect -eq "reject" })
$executed = 0
$policyBlocked = 0
$rejectionsConfirmed = 0
$mismatches = [Collections.Generic.List[string]]::new()
$processTimeoutMilliseconds = 30000
$temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
$temporaryBefore = @(
    Get-ChildItem `
        -LiteralPath $temporaryRoot `
        -Directory `
        -Filter "clarp-run-*" `
        -ErrorAction SilentlyContinue |
        ForEach-Object { $_.FullName }
)

function Invoke-Run {
    param([string]$SourcePath)

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $resolvedCompilerPath
    $startInfo.Arguments = 'run "' + $SourcePath + '"'
    $startInfo.WorkingDirectory = Split-Path -Parent $SourcePath
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.CreateNoWindow = $true

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $outputTask = $process.StandardOutput.ReadToEndAsync()
        $errorTask = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($processTimeoutMilliseconds)) {
            try {
                $taskkillPath = Join-Path `
                    $env:SystemRoot `
                    "System32\taskkill.exe"
                & $taskkillPath `
                    /PID $process.Id `
                    /T `
                    /F *> $null
            }
            catch {
            }
            if (-not $process.WaitForExit(5000)) {
                try {
                    $process.Kill()
                }
                catch {
                }
                [void]$process.WaitForExit(2000)
            }
            throw (
                "Processo excedeu $processTimeoutMilliseconds ms: " +
                $SourcePath)
        }
        if (-not $outputTask.Wait(5000) `
            -or -not $errorTask.Wait(5000)) {
            throw "Captura de saida nao terminou: $SourcePath"
        }
        return [pscustomobject]@{
            ExitCode = $process.ExitCode
            Stdout = $outputTask.Result
            Stderr = $errorTask.Result
        }
    }
    finally {
        $process.Dispose()
    }
}

foreach ($case in $accepted) {
    $sourcePath = Join-Path `
        $corpusRoot `
        $case.path.Replace("/", [IO.Path]::DirectorySeparatorChar)
    $result = Invoke-Run $sourcePath
    if ($result.ExitCode -eq 5 `
        -and $result.Stderr.Contains("erro[CLI013]") `
        -and $result.Stderr.Contains("Integridade de Codigo".Replace(
            "Codigo",
            "C$([char]0x00F3)digo"))) {
        $policyBlocked++
        Write-Host "[POLITICA] $($case.id) - executavel sem assinatura"
        continue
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

    if ($result.ExitCode -ne $expectedExit `
        -or $result.Stdout -cne $expectedStdout `
        -or $result.Stderr -cne $expectedStderr) {
        $stdout64 = [Convert]::ToBase64String(
            [Text.Encoding]::UTF8.GetBytes($result.Stdout))
        $stderr64 = [Convert]::ToBase64String(
            [Text.Encoding]::UTF8.GetBytes($result.Stderr))
        $message = "$($case.id): exit=$($result.ExitCode), " +
            "stdout-base64=$stdout64, stderr-base64=$stderr64"
        $mismatches.Add($message)
        continue
    }

    $executed++
    Write-Host "[OK] $($case.id) - $($case.name)"
}

foreach ($case in $rejected) {
    $sourcePath = Join-Path `
        $corpusRoot `
        $case.path.Replace("/", [IO.Path]::DirectorySeparatorChar)
    $result = Invoke-Run $sourcePath
    if ($result.ExitCode -ne 1 `
        -or -not $result.Stderr.Contains($case.expectedDiagnostic)) {
        $message = "$($case.id): rejeicao divergiu; " +
            "exit=$($result.ExitCode), esperado=$($case.expectedDiagnostic)"
        $mismatches.Add($message)
        continue
    }

    $rejectionsConfirmed++
}

$pathCasePassed = 0
$pathRoot = Join-Path `
    $temporaryRoot `
    ("clarp-e2e-" + [Guid]::NewGuid().ToString("N"))
try {
    $pathDirectory = Join-Path $pathRoot "fonte com espacos & (simbolos)"
    New-Item -ItemType Directory -Path $pathDirectory | Out-Null
    $pathSource = Join-Path $pathDirectory "programa teste.clarp"
    Copy-Item `
        -LiteralPath (Join-Path $corpusRoot "accepted\018_std_io_write_i32.clarp") `
        -Destination $pathSource
    $sentinelPath = [IO.Path]::ChangeExtension($pathSource, ".exe")
    $sentinel = [byte[]](0x43, 0x4C, 0x41, 0x52, 0x50)
    [IO.File]::WriteAllBytes($sentinelPath, $sentinel)

    $pathResult = Invoke-Run $pathSource
    $sentinelAfter = [IO.File]::ReadAllBytes($sentinelPath)
    $sentinelEqual =
        [BitConverter]::ToString($sentinel) -ceq
        [BitConverter]::ToString($sentinelAfter)
    if ($pathResult.ExitCode -eq 0 `
        -and $pathResult.Stdout -ceq "42" `
        -and $pathResult.Stderr -ceq "" `
        -and $sentinelEqual) {
        $pathCasePassed = 1
        Write-Host "[OK] caminho com espacos/simbolos e .exe persistente intacto"
    }
    else {
        $mismatches.Add(
            "caminho especial ou isolamento do .exe persistente divergiu")
    }
}
finally {
    if (Test-Path -LiteralPath $pathRoot) {
        $resolvedPathRoot = [IO.Path]::GetFullPath($pathRoot)
        $temporaryPrefix = $temporaryRoot.TrimEnd(
            [IO.Path]::DirectorySeparatorChar) +
            [IO.Path]::DirectorySeparatorChar
        if (-not $resolvedPathRoot.StartsWith(
                $temporaryPrefix,
                [StringComparison]::OrdinalIgnoreCase) `
            -or -not [IO.Path]::GetFileName($resolvedPathRoot).StartsWith(
                "clarp-e2e-",
                [StringComparison]::Ordinal)) {
            throw "Limpeza recusou caminho inesperado: $resolvedPathRoot"
        }

        Remove-Item -LiteralPath $resolvedPathRoot -Recurse -Force
    }
}

$temporaryAfter = @(
    Get-ChildItem `
        -LiteralPath $temporaryRoot `
        -Directory `
        -Filter "clarp-run-*" `
        -ErrorAction SilentlyContinue |
        ForEach-Object { $_.FullName }
)
$leaked = @(
    $temporaryAfter |
        Where-Object { $_ -notin $temporaryBefore }
)
if ($leaked.Count -gt 0) {
    $mismatches.Add(
        "diretorios temporarios vazaram: " + ($leaked -join ", "))
}

Write-Host ""
Write-Host "C Larp Bloco 8 - Validacao ponta a ponta"
Write-Host "========================================"
Write-Host "Casos aceitos:                  $($accepted.Count)"
Write-Host "Executados com oraculo exato:   $executed"
Write-Host "Bloqueados pela politica local: $policyBlocked"
Write-Host "Rejeicoes confirmadas:          $rejectionsConfirmed"
Write-Host "Caminho/isolamento aprovados:   $pathCasePassed"
Write-Host "Temporarios vazados:            $($leaked.Count)"
Write-Host "Divergencias:                   $($mismatches.Count)"

if ($mismatches.Count -gt 0) {
    Write-Host ""
    $mismatches | ForEach-Object { Write-Host "- $_" }
    throw "A validacao ponta a ponta encontrou divergencias."
}

if ($executed -eq 0) {
    throw "Nenhum executavel foi autorizado pela politica deste Windows."
}

Write-Host ""
Write-Host "Fluxo fonte -> run -> processo validado."
