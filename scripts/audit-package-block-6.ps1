param(
    [string]$ZipPath = (Join-Path $PSScriptRoot "..\..\outputs\C_LARP_BLOCO_6_IR_TIPADA_ALPHA_0.1.0.zip"),
    [string]$ExtractPath = (Join-Path $PSScriptRoot "..\artifacts\block-6\zip-smoke-test")
)

$ErrorActionPreference = "Stop"
$resolvedZipPath = [System.IO.Path]::GetFullPath($ZipPath)
$resolvedExtractPath = [System.IO.Path]::GetFullPath($ExtractPath)

if (-not (Test-Path -LiteralPath $resolvedZipPath -PathType Leaf)) {
    throw "Pacote não encontrado: $resolvedZipPath"
}

if (Test-Path -LiteralPath $resolvedExtractPath) {
    throw "A pasta de auditoria já existe: $resolvedExtractPath"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead($resolvedZipPath)
try {
    $entryNames = @(
        $archive.Entries |
            ForEach-Object { $_.FullName.Replace("\", "/") }
    )
    $requiredEntries = @(
        "clarp.exe",
        "clarp.dll",
        "clarp.deps.json",
        "clarp.runtimeconfig.json",
        "LEIA-ME.md",
        "corpus/manifest.json",
        "corpus/diagnostics.json",
        "examples/hello.clarp",
        "docs/SEMANTIC_SPEC_V0.1.md",
        "docs/TYPED_IR_SPEC_V0.1.md",
        "docs/BLOCK_6_REPORT.md"
    )
    $missingEntries = @(
        $requiredEntries |
            Where-Object { $_ -notin $entryNames }
    )
    if ($missingEntries.Count -gt 0) {
        throw "Entradas obrigatórias ausentes: $($missingEntries -join ', ')"
    }

    $sourceEntries = @(
        $entryNames |
            Where-Object {
                $_.EndsWith(
                    ".clarp",
                    [System.StringComparison]::OrdinalIgnoreCase)
            }
    )
    if ($sourceEntries.Count -ne 52) {
        throw "Fontes .clarp no ZIP: $($sourceEntries.Count); esperado: 52."
    }

    $entryCount = $entryNames.Count
}
finally {
    $archive.Dispose()
}

$extractParent = Split-Path -Parent $resolvedExtractPath
New-Item -ItemType Directory -Path $extractParent -Force | Out-Null
[System.IO.Compression.ZipFile]::ExtractToDirectory(
    $resolvedZipPath,
    $resolvedExtractPath)

$compilerPath = Join-Path $resolvedExtractPath "clarp.exe"
$corpusPath = Join-Path $resolvedExtractPath "corpus"
$helloPath = Join-Path $resolvedExtractPath "examples\hello.clarp"
$invalidPath = Join-Path `
    $resolvedExtractPath `
    "corpus\rejected\027_argument_type_mismatch.clarp"

function Invoke-Compiler {
    param(
        [string]$Label,
        [string[]]$Arguments,
        [int]$ExpectedExitCode,
        [string]$ExpectedText
    )

    $previousPreference = $ErrorActionPreference
    $ErrorActionPreference = "Continue"
    $output = @(
        & $compilerPath @Arguments 2>&1 |
            ForEach-Object { $_.ToString() }
    )
    $exitCode = $LASTEXITCODE
    $ErrorActionPreference = $previousPreference
    $text = $output -join "`n"

    if ($exitCode -ne $ExpectedExitCode) {
        throw "$Label retornou $exitCode; esperado $ExpectedExitCode.`n$text"
    }

    if (-not $text.Contains($ExpectedText)) {
        throw "$Label não apresentou '$ExpectedText'.`n$text"
    }

    Write-Host "[OK] $Label"
}

Invoke-Compiler "versão" @("--version") 0 "0.1.0-alpha.6"
Invoke-Compiler "estrutura do corpus" @("corpus", "validate", $corpusPath) 0 "Corpus estruturalmente"
Invoke-Compiler "corpus léxico" @("corpus", "lex", $corpusPath) 0 "Lexer em conformidade"
Invoke-Compiler "corpus sintático" @("corpus", "parse", $corpusPath) 0 "Parser em conformidade"
Invoke-Compiler "corpus semântico" @("corpus", "semantic", $corpusPath) 0 "com o corpus."
Invoke-Compiler "corpus da IR" @("corpus", "ir", $corpusPath) 0 "IR tipada em conformidade"
Invoke-Compiler "check válido" @("check", $helloPath) 0 "Arquivo semanticamente"
Invoke-Compiler "emissão da IR" @("emit", "typed-ir", $helloPath) 0 "typed-ir 1"
Invoke-Compiler "erro antes da IR" @("emit", "typed-ir", $invalidPath) 1 "T3008"

$hash = (Get-FileHash -LiteralPath $resolvedZipPath -Algorithm SHA256).Hash

Write-Host ""
Write-Host "Auditoria do Bloco 6 concluída."
Write-Host "Entradas no ZIP: $entryCount"
Write-Host "Fontes .clarp: $($sourceEntries.Count)"
Write-Host "SHA-256: $hash"
Write-Host "Extração testada em: $resolvedExtractPath"
