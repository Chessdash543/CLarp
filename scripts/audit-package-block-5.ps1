param(
    [string]$ZipPath = (Join-Path $PSScriptRoot "..\..\outputs\C_LARP_BLOCO_5_SEMANTICA_ALPHA_0.1.0.zip"),
    [string]$ExtractPath = (Join-Path $PSScriptRoot "..\artifacts\block-5\zip-smoke-test")
)

$ErrorActionPreference = "Stop"

$resolvedZipPath = [System.IO.Path]::GetFullPath($ZipPath)
$resolvedExtractPath = [System.IO.Path]::GetFullPath($ExtractPath)

if (-not (Test-Path -LiteralPath $resolvedZipPath -PathType Leaf)) {
    throw "Pacote nao encontrado: $resolvedZipPath"
}

if (Test-Path -LiteralPath $resolvedExtractPath) {
    throw "A pasta de auditoria ja existe. Remova-a manualmente antes de repetir: $resolvedExtractPath"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($resolvedZipPath)

try {
    $entryNames = @($archive.Entries | ForEach-Object { $_.FullName.Replace("\", "/") })
    $requiredEntries = @(
        "clarp.exe",
        "clarp.dll",
        "clarp.deps.json",
        "clarp.runtimeconfig.json",
        "LEIA-ME.md",
        "corpus/manifest.json",
        "corpus/diagnostics.json",
        "corpus/rejected/020_use_before_initialization.clarp",
        "corpus/rejected/027_argument_type_mismatch.clarp",
        "examples/hello.clarp",
        "docs/SEMANTIC_SPEC_V0.1.md",
        "docs/BLOCK_5_REPORT.md"
    )

    $missingEntries = @($requiredEntries | Where-Object { $_ -notin $entryNames })
    if ($missingEntries.Count -gt 0) {
        throw "Entradas obrigatorias ausentes do ZIP: $($missingEntries -join ', ')"
    }

    $sourceEntries = @($entryNames | Where-Object { $_.EndsWith(".clarp", [System.StringComparison]::OrdinalIgnoreCase) })
    if ($sourceEntries.Count -ne 52) {
        throw "Quantidade inesperada de fontes .clarp no ZIP: $($sourceEntries.Count); esperado: 52."
    }

    $entryCount = $entryNames.Count
}
finally {
    $archive.Dispose()
}

$extractParent = Split-Path -Parent $resolvedExtractPath
New-Item -ItemType Directory -Path $extractParent -Force | Out-Null
[System.IO.Compression.ZipFile]::ExtractToDirectory($resolvedZipPath, $resolvedExtractPath)

$compilerPath = Join-Path $resolvedExtractPath "clarp.exe"
$corpusPath = Join-Path $resolvedExtractPath "corpus"
$helloPath = Join-Path $resolvedExtractPath "examples\hello.clarp"
$semanticErrorPath = Join-Path $resolvedExtractPath "corpus\rejected\020_use_before_initialization.clarp"
$argumentErrorPath = Join-Path $resolvedExtractPath "corpus\rejected\027_argument_type_mismatch.clarp"

function Invoke-ExpectedSuccess {
    param(
        [string]$Label,
        [string[]]$Arguments,
        [string]$ExpectedText
    )

    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $output = @(& $compilerPath @Arguments 2>&1 | ForEach-Object { $_.ToString() })
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $previousPreference
    $text = $output -join "`n"

    if ($exitCode -ne 0) {
        throw "$Label retornou codigo $exitCode.`n$text"
    }

    if (-not $text.Contains($ExpectedText)) {
        throw "$Label nao apresentou o texto esperado '$ExpectedText'.`n$text"
    }

    Write-Host "[OK] $Label"
}

function Invoke-ExpectedFailure {
    param(
        [string]$Label,
        [string[]]$Arguments,
        [string]$ExpectedDiagnostic
    )

    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $output = @(& $compilerPath @Arguments 2>&1 | ForEach-Object { $_.ToString() })
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $previousPreference
    $text = $output -join "`n"

    if ($exitCode -eq 0) {
        throw "$Label deveria falhar, mas retornou codigo 0.`n$text"
    }

    if (-not $text.Contains($ExpectedDiagnostic)) {
        throw "$Label nao apresentou o diagnostico esperado '$ExpectedDiagnostic'.`n$text"
    }

    Write-Host "[OK] $Label"
}

Invoke-ExpectedSuccess -Label "versao do executavel empacotado" -Arguments @("--version") -ExpectedText "0.1.0-alpha.5"
Invoke-ExpectedSuccess -Label "estrutura do corpus" -Arguments @("corpus", "validate", $corpusPath) -ExpectedText "Corpus estruturalmente"
Invoke-ExpectedSuccess -Label "corpus lexico" -Arguments @("corpus", "lex", $corpusPath) -ExpectedText "Lexer em conformidade"
Invoke-ExpectedSuccess -Label "corpus sintatico" -Arguments @("corpus", "parse", $corpusPath) -ExpectedText "Parser em conformidade"
Invoke-ExpectedSuccess -Label "corpus semantico" -Arguments @("corpus", "semantic", $corpusPath) -ExpectedText "com o corpus."
Invoke-ExpectedSuccess -Label "check de programa valido" -Arguments @("check", $helloPath) -ExpectedText "Arquivo semanticamente"
Invoke-ExpectedFailure -Label "variavel nao inicializada" -Arguments @("check", $semanticErrorPath) -ExpectedDiagnostic "V4001"
Invoke-ExpectedFailure -Label "tipo de argumento invalido" -Arguments @("check", $argumentErrorPath) -ExpectedDiagnostic "T3008"

$hash = (Get-FileHash -LiteralPath $resolvedZipPath -Algorithm SHA256).Hash

Write-Host ""
Write-Host "Auditoria do pacote concluida."
Write-Host "Entradas no ZIP: $entryCount"
Write-Host "Fontes .clarp: $($sourceEntries.Count)"
Write-Host "SHA-256: $hash"
Write-Host "Extracao testada em: $resolvedExtractPath"
