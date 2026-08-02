param(
    [string]$ZipPath = (Join-Path $PSScriptRoot "..\..\outputs\C_LARP_BLOCO_7_BACKEND_NATIVO_ALPHA_0.1.0.zip"),
    [string]$ExtractPath = (Join-Path $PSScriptRoot "..\artifacts\block-7\zip-smoke-test")
)

$ErrorActionPreference = "Stop"
$resolvedZipPath = [System.IO.Path]::GetFullPath($ZipPath)
$resolvedExtractPath = [System.IO.Path]::GetFullPath($ExtractPath)

if (-not (Test-Path -LiteralPath $resolvedZipPath -PathType Leaf)) {
    throw "Pacote nao encontrado: $resolvedZipPath"
}

if (Test-Path -LiteralPath $resolvedExtractPath) {
    throw "A pasta de auditoria ja existe: $resolvedExtractPath"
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
        "docs/NATIVE_BACKEND_SPEC_V0.1.md",
        "docs/BLOCK_7_REPORT.md"
    )
    $missingEntries = @(
        $requiredEntries |
            Where-Object { $_ -notin $entryNames }
    )
    if ($missingEntries.Count -gt 0) {
        throw "Entradas obrigatorias ausentes: $($missingEntries -join ', ')"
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
$helloExe = Join-Path $resolvedExtractPath "hello.exe"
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
        throw "$Label nao apresentou '$ExpectedText'.`n$text"
    }

    Write-Host "[OK] $Label"
}

Invoke-Compiler "versao" @("--version") 0 "0.1.0-alpha.7"
Invoke-Compiler "estrutura do corpus" @("corpus", "validate", $corpusPath) 0 "Corpus estruturalmente"
Invoke-Compiler "corpus lexico" @("corpus", "lex", $corpusPath) 0 "Lexer em conformidade"
Invoke-Compiler "corpus sintatico" @("corpus", "parse", $corpusPath) 0 "Parser em conformidade"
Invoke-Compiler "corpus semantico" @("corpus", "semantic", $corpusPath) 0 "com o corpus."
Invoke-Compiler "corpus da IR" @("corpus", "ir", $corpusPath) 0 "IR tipada em conformidade"
Invoke-Compiler "corpus do backend" @("corpus", "backend", $corpusPath) 0 "Backend Windows x64 em conformidade"
Invoke-Compiler "check valido" @("check", $helloPath) 0 "Arquivo semanticamente"
Invoke-Compiler "emissao da IR" @("emit", "typed-ir", $helloPath) 0 "typed-ir 1"
Invoke-Compiler "erro antes do backend" @("build", $invalidPath) 1 "T3008"
Invoke-Compiler "build nativo" @("build", $helloPath, "-o", $helloExe) 0 "Windows x64 PE32+"

$image = [IO.File]::ReadAllBytes($helloExe)
if ($image.Length -lt 2 `
    -or $image[0] -ne [byte][char]'M' `
    -or $image[1] -ne [byte][char]'Z') {
    throw "O build empacotado nao produziu uma imagem MZ."
}
Write-Host "[OK] imagem PE32+ produzida pelo pacote"

$execution = "nao executado"
$startInfo = [Diagnostics.ProcessStartInfo]::new()
$startInfo.FileName = $helloExe
$startInfo.UseShellExecute = $false
$startInfo.RedirectStandardOutput = $true
$startInfo.RedirectStandardError = $true
$startInfo.CreateNoWindow = $true
try {
    $process = [Diagnostics.Process]::Start($startInfo)
    $stdout = $process.StandardOutput.ReadToEnd()
    $stderr = $process.StandardError.ReadToEnd()
    $process.WaitForExit()
    if ($process.ExitCode -ne 0 `
        -or $stdout -cne "Ola, C Larp!`n".Replace("Ola", "Ol$([char]0x00E1)") `
        -or $stderr -cne "") {
        throw "O hello.exe divergiu do resultado esperado."
    }

    $execution = "aprovado"
    Write-Host "[OK] hello.exe executado"
}
catch [ComponentModel.Win32Exception] {
    if ($_.Exception.NativeErrorCode -ne 4551) {
        throw
    }

    $execution = "bloqueado pela politica local de assinatura"
    Write-Host "[POLITICA] hello.exe sem assinatura foi bloqueado"
}

$hash = (Get-FileHash -LiteralPath $resolvedZipPath -Algorithm SHA256).Hash

Write-Host ""
Write-Host "Auditoria do Bloco 7 concluida."
Write-Host "Entradas no ZIP: $entryCount"
Write-Host "Fontes .clarp: $($sourceEntries.Count)"
Write-Host "Execucao nativa: $execution"
Write-Host "SHA-256: $hash"
Write-Host "Extracao testada em: $resolvedExtractPath"

