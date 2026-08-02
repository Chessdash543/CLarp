[CmdletBinding()]
param(
    [string]$ZipPath = "",
    [string]$PortableExePath = "",
    [string]$ChecksumPath = "",
    [string]$ExtractPath = ""
)

$ErrorActionPreference = "Stop"
$releaseBase = "C_LARP_COMPILADOR_0.1.0-alpha.8_WINDOWS_X64"
if ([string]::IsNullOrWhiteSpace($ZipPath)) {
    $ZipPath = Join-Path `
        $PSScriptRoot `
        "..\..\outputs\$releaseBase`_PORTATIL.zip"
}
if ([string]::IsNullOrWhiteSpace($PortableExePath)) {
    $PortableExePath = Join-Path `
        $PSScriptRoot `
        "..\..\outputs\$releaseBase.exe"
}
if ([string]::IsNullOrWhiteSpace($ChecksumPath)) {
    $ChecksumPath = Join-Path `
        $PSScriptRoot `
        "..\..\outputs\$releaseBase.sha256"
}
if ([string]::IsNullOrWhiteSpace($ExtractPath)) {
    $ExtractPath = Join-Path `
        $PSScriptRoot `
        "..\artifacts\block-8\auditoria limpa com a$([char]0x00E7)ao & simbolos"
}

$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$blockRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts\block-8"))
$resolvedZipPath = [IO.Path]::GetFullPath($ZipPath)
$resolvedPortableExe = [IO.Path]::GetFullPath($PortableExePath)
$resolvedChecksumPath = [IO.Path]::GetFullPath($ChecksumPath)
$resolvedExtractPath = [IO.Path]::GetFullPath($ExtractPath)
$validationScript = Join-Path `
    $projectRoot `
    "scripts\validate-end-to-end.ps1"

$blockPrefix = $blockRoot.TrimEnd(
    [IO.Path]::DirectorySeparatorChar) +
    [IO.Path]::DirectorySeparatorChar
if (-not $resolvedExtractPath.StartsWith(
        $blockPrefix,
        [StringComparison]::OrdinalIgnoreCase)) {
    throw "Extracao de auditoria fora de artifacts\block-8."
}

foreach ($requiredFile in @(
        $resolvedZipPath,
        $resolvedPortableExe,
        $resolvedChecksumPath)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Artefato final nao encontrado: $requiredFile"
    }
}

if (Test-Path -LiteralPath $resolvedExtractPath) {
    Remove-Item -LiteralPath $resolvedExtractPath -Recurse -Force
}

function Get-RelativeFileNames {
    param(
        [string]$Root,
        [string]$Prefix
    )

    $resolvedRoot = [IO.Path]::GetFullPath($Root)
    $rootPrefix = $resolvedRoot.TrimEnd(
        [IO.Path]::DirectorySeparatorChar) +
        [IO.Path]::DirectorySeparatorChar
    @(
        Get-ChildItem -LiteralPath $resolvedRoot -Recurse -File |
            ForEach-Object {
                $relative = $_.FullName.Substring(
                    $rootPrefix.Length).Replace("\", "/")
                if ([string]::IsNullOrEmpty($Prefix)) {
                    $relative
                }
                else {
                    "$Prefix/$relative"
                }
            }
    )
}

function Quote-ProcessArgument {
    param([string]$Value)

    if ($Value.Length -eq 0) {
        return '""'
    }

    if ($Value -notmatch '[\s"]') {
        return $Value
    }

    if ($Value.Contains('"')) {
        throw "Argumento de processo contem aspas nao suportadas."
    }

    return '"' + $Value + '"'
}

function Invoke-CapturedProcess {
    param(
        [string]$FileName,
        [string[]]$Arguments = @(),
        [string]$WorkingDirectory = $resolvedExtractPath,
        [int]$TimeoutMilliseconds = 120000
    )

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $FileName
    $startInfo.Arguments = (
        $Arguments |
            ForEach-Object { Quote-ProcessArgument $_ }
    ) -join " "
    $startInfo.WorkingDirectory = $WorkingDirectory
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.CreateNoWindow = $true
    $startInfo.StandardOutputEncoding = [Text.Encoding]::UTF8
    $startInfo.StandardErrorEncoding = [Text.Encoding]::UTF8
    $startInfo.EnvironmentVariables["DOTNET_ROOT"] =
        (Join-Path $resolvedExtractPath "__runtime_inexistente__")
    $startInfo.EnvironmentVariables["DOTNET_MULTILEVEL_LOOKUP"] = "0"
    $startInfo.EnvironmentVariables["DOTNET_ROLL_FORWARD"] = "Disable"

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $process.StandardInput.Close()
        $outputTask = $process.StandardOutput.ReadToEndAsync()
        $errorTask = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($TimeoutMilliseconds)) {
            try {
                $process.Kill()
            }
            catch {
            }

            throw "Processo excedeu $TimeoutMilliseconds ms: $FileName"
        }

        $outputTask.Wait()
        $errorTask.Wait()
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

function Get-PeInformation {
    param([string]$Path)

    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 256 `
        -or $bytes[0] -ne [byte][char]'M' `
        -or $bytes[1] -ne [byte][char]'Z') {
        throw "Imagem sem assinatura MZ: $Path"
    }

    $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
    if ($peOffset -lt 0 `
        -or $peOffset + 256 -gt $bytes.Length `
        -or $bytes[$peOffset] -ne 0x50 `
        -or $bytes[$peOffset + 1] -ne 0x45 `
        -or $bytes[$peOffset + 2] -ne 0 `
        -or $bytes[$peOffset + 3] -ne 0) {
        throw "Cabecalho PE invalido: $Path"
    }

    $machine = [BitConverter]::ToUInt16($bytes, $peOffset + 4)
    $optionalStart = $peOffset + 24
    $optionalMagic = [BitConverter]::ToUInt16(
        $bytes,
        $optionalStart)
    $clrRva = [BitConverter]::ToUInt32(
        $bytes,
        $optionalStart + 224)
    [pscustomobject]@{
        Machine = $machine
        OptionalMagic = $optionalMagic
        ClrRva = $clrRva
        Length = $bytes.Length
    }
}

$zipName = [IO.Path]::GetFileName($resolvedZipPath)
$exeName = [IO.Path]::GetFileName($resolvedPortableExe)
$zipHash = (
    Get-FileHash -LiteralPath $resolvedZipPath -Algorithm SHA256
).Hash
$exeHash = (
    Get-FileHash -LiteralPath $resolvedPortableExe -Algorithm SHA256
).Hash
$checksumText = Get-Content `
    -LiteralPath $resolvedChecksumPath `
    -Raw `
    -Encoding UTF8
if (-not $checksumText.Contains("$zipHash *$zipName") `
    -or -not $checksumText.Contains("$exeHash *$exeName")) {
    throw "Arquivo SHA-256 nao corresponde aos artefatos finais."
}
Write-Host "[OK] hashes externos conferidos"

$expectedEntries = @(
    "AVISO-ALPHA.md",
    "LEIA-ME.md",
    "MANIFEST-SHA256.txt",
    "RELEASE.json",
    "clarp.exe"
) + @(
    Get-RelativeFileNames `
        (Join-Path $projectRoot "corpus") `
        "corpus"
) + @(
    Get-RelativeFileNames `
        (Join-Path $projectRoot "examples") `
        "examples"
) + @(
    Get-RelativeFileNames `
        (Join-Path $projectRoot "docs") `
        "docs"
)
$expectedEntries = @($expectedEntries | Sort-Object -Unique)

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($resolvedZipPath)
try {
    $fileEntries = @(
        $archive.Entries |
            Where-Object { -not [string]::IsNullOrEmpty($_.Name) }
    )
    $entryNames = @(
        $fileEntries |
            ForEach-Object { $_.FullName.Replace("\", "/") }
    )
    $duplicates = @(
        $entryNames |
            Group-Object |
            Where-Object { $_.Count -gt 1 }
    )
    if ($duplicates.Count -gt 0) {
        throw "ZIP contem entradas duplicadas."
    }

    foreach ($entryName in $entryNames) {
        $segments = @($entryName.Split("/"))
        if ($entryName.StartsWith("/") `
            -or $entryName.StartsWith("\") `
            -or $entryName -match '^[A-Za-z]:' `
            -or ".." -in $segments) {
            throw "Entrada insegura no ZIP: $entryName"
        }
    }

    $missing = @(
        $expectedEntries |
            Where-Object { $_ -notin $entryNames }
    )
    $unexpected = @(
        $entryNames |
            Where-Object { $_ -notin $expectedEntries }
    )
    if ($missing.Count -gt 0 -or $unexpected.Count -gt 0) {
        $missingText = $missing -join ", "
        $unexpectedText = $unexpected -join ", "
        throw "Conteudo do ZIP divergiu. Ausentes: $missingText; inesperados: $unexpectedText"
    }

    $entryCount = $entryNames.Count
    $sourceCount = @(
        $entryNames |
            Where-Object {
                $_.EndsWith(
                    ".clarp",
                    [StringComparison]::OrdinalIgnoreCase)
            }
    ).Count
}
finally {
    $archive.Dispose()
}
Write-Host "[OK] allowlist exata e caminhos do ZIP aprovados"

$extractParent = Split-Path -Parent $resolvedExtractPath
New-Item -ItemType Directory -Path $extractParent -Force | Out-Null
[IO.Compression.ZipFile]::ExtractToDirectory(
    $resolvedZipPath,
    $resolvedExtractPath)

$manifestPath = Join-Path $resolvedExtractPath "MANIFEST-SHA256.txt"
$manifestLines = @(
    Get-Content -LiteralPath $manifestPath -Encoding UTF8 |
        Where-Object { $_.Length -gt 0 }
)
$manifestPaths = [Collections.Generic.HashSet[string]]::new(
    [StringComparer]::Ordinal)
foreach ($line in $manifestLines) {
    if ($line -notmatch '^([A-F0-9]{64}) \*(.+)$') {
        throw "Linha invalida no manifesto interno: $line"
    }

    $expectedHash = $Matches[1]
    $relative = $Matches[2]
    if (-not $manifestPaths.Add($relative)) {
        throw "Caminho duplicado no manifesto: $relative"
    }

    $fullPath = Join-Path `
        $resolvedExtractPath `
        $relative.Replace("/", "\")
    if (-not (Test-Path -LiteralPath $fullPath -PathType Leaf)) {
        throw "Arquivo do manifesto ausente: $relative"
    }

    $actualHash = (
        Get-FileHash -LiteralPath $fullPath -Algorithm SHA256
    ).Hash
    if ($actualHash -cne $expectedHash) {
        throw "Hash interno divergiu: $relative"
    }
}

$extractPrefix = $resolvedExtractPath.TrimEnd(
    [IO.Path]::DirectorySeparatorChar) +
    [IO.Path]::DirectorySeparatorChar
$filesWithoutManifest = @(
    Get-ChildItem -LiteralPath $resolvedExtractPath -Recurse -File |
        Where-Object { $_.FullName -cne $manifestPath } |
        ForEach-Object {
            $_.FullName.Substring(
                $extractPrefix.Length).Replace("\", "/")
        }
)
$unlistedFiles = @(
    $filesWithoutManifest |
        Where-Object { -not $manifestPaths.Contains($_) }
)
if ($unlistedFiles.Count -gt 0 `
    -or $manifestPaths.Count -ne $filesWithoutManifest.Count) {
    throw "Manifesto interno nao cobre exatamente todos os arquivos."
}
Write-Host "[OK] manifesto SHA-256 interno aprovado"

$compilerPath = Join-Path $resolvedExtractPath "clarp.exe"
$packageCompilerHash = (
    Get-FileHash -LiteralPath $compilerPath -Algorithm SHA256
).Hash
if ($packageCompilerHash -cne $exeHash) {
    throw "EXE direto e clarp.exe do ZIP nao sao identicos."
}

$compilerPe = Get-PeInformation $compilerPath
if ($compilerPe.Machine -ne 0x8664 `
    -or $compilerPe.OptionalMagic -ne 0x020B) {
    throw "clarp.exe nao e PE32+ AMD64."
}
Write-Host "[OK] clarp.exe portatil e PE32+ AMD64"

$version = Invoke-CapturedProcess `
    $compilerPath `
    @("--version") `
    $blockRoot
if ($version.ExitCode -ne 0 `
    -or $version.Stdout.TrimEnd([char[]]"`r`n") -cne
        "C Larp Compiler 0.1.0-alpha.8 (windows-x64)" `
    -or $version.Stderr -cne "") {
    throw "Versao do compilador extraido divergiu."
}
Write-Host "[OK] versao e independencia do runtime global"

$help = Invoke-CapturedProcess $compilerPath @("--help") $blockRoot
if ($help.ExitCode -ne 0 `
    -or -not $help.Stdout.Contains("clarp run <arquivo>") `
    -or -not $help.Stdout.Contains(".\clarp.exe")) {
    throw "Ajuda do compilador extraido divergiu."
}
Write-Host "[OK] ajuda publica"

$banner = Invoke-CapturedProcess $compilerPath @() $blockRoot
if ($banner.ExitCode -ne 0 `
    -or -not $banner.Stdout.Contains("C LARP COMPILER") `
    -or -not $banner.Stdout.Contains("0.1.0-alpha.8") `
    -or -not $banner.Stdout.Contains("Ctrl+O Abrir")) {
    throw "Terminal sem argumentos nao apresentou o banner esperado."
}
Write-Host "[OK] terminal sem argumentos"

$doctor = Invoke-CapturedProcess $compilerPath @("doctor") $blockRoot
if ($doctor.ExitCode -ne 0 `
    -or -not $doctor.Stdout.Contains(
        "Ambiente aprovado para compilar e executar C Larp.")) {
    throw "Doctor nao aprovou o host da auditoria."
}
Write-Host "[OK] doctor"

$defaultCorpus = Invoke-CapturedProcess `
    $compilerPath `
    @("corpus", "validate") `
    $blockRoot
if ($defaultCorpus.ExitCode -ne 0 `
    -or -not $defaultCorpus.Stdout.Contains("Casos:       51")) {
    throw "Corpus padrao ao lado do executavel nao foi localizado."
}
Write-Host "[OK] corpus padrao fora do diretorio do pacote"

$examplesRoot = Join-Path $resolvedExtractPath "examples"
foreach ($example in Get-ChildItem `
        -LiteralPath $examplesRoot `
        -Filter "*.clarp" `
        -File) {
    $checked = Invoke-CapturedProcess `
        $compilerPath `
        @("check", $example.FullName) `
        $blockRoot
    if ($checked.ExitCode -ne 0) {
        throw "Exemplo invalido no pacote: $($example.Name)"
    }
}
Write-Host "[OK] todos os exemplos verificados"

$corpusPath = Join-Path $resolvedExtractPath "corpus"
& $validationScript `
    -CorpusDirectory $corpusPath `
    -CompilerPath $compilerPath
Write-Host "[OK] fluxo ponta a ponta pelo pacote"

$helloPath = Join-Path $examplesRoot "hello.clarp"
$outputDirectory = Join-Path $resolvedExtractPath "programa gerado"
New-Item -ItemType Directory -Path $outputDirectory | Out-Null
$helloExe = Join-Path $outputDirectory "hello.exe"
$build = Invoke-CapturedProcess `
    $compilerPath `
    @("build", $helloPath, "-o", $helloExe) `
    $blockRoot
if ($build.ExitCode -ne 0 `
    -or -not $build.Stdout.Contains("Windows x64 PE32+")) {
    throw "Build pelo compilador empacotado falhou."
}

$helloPe = Get-PeInformation $helloExe
if ($helloPe.Machine -ne 0x8664 `
    -or $helloPe.OptionalMagic -ne 0x020B `
    -or $helloPe.ClrRva -ne 0) {
    throw "Programa C Larp nao e PE32+ AMD64 nativo sem CLR."
}
Write-Host "[OK] PE C Larp AMD64/PE32+ sem CLR"

$hello = Invoke-CapturedProcess $helloExe @() $outputDirectory
$expectedHello = "Ol$([char]0x00E1), C Larp!`n"
if ($hello.ExitCode -ne 0 `
    -or $hello.Stdout -cne $expectedHello `
    -or $hello.Stderr -cne "") {
    throw "Programa hello.exe divergiu."
}
Write-Host "[OK] programa persistente executado"

$exit42Path = Join-Path `
    $corpusPath `
    "accepted\002_exit_42.clarp"
$exit42 = Invoke-CapturedProcess `
    $compilerPath `
    @("run", $exit42Path) `
    $blockRoot
if ($exit42.ExitCode -ne 42 `
    -or $exit42.Stdout -cne "" `
    -or $exit42.Stderr -cne "") {
    throw "run nao preservou exit code 42."
}

$noNewlinePath = Join-Path `
    $corpusPath `
    "accepted\018_std_io_write_i32.clarp"
$noNewline = Invoke-CapturedProcess `
    $compilerPath `
    @("run", $noNewlinePath) `
    $blockRoot
if ($noNewline.ExitCode -ne 0 `
    -or $noNewline.Stdout -cne "42" `
    -or $noNewline.Stderr -cne "") {
    throw "run nao preservou stdout sem newline."
}

$stderrPath = Join-Path `
    $corpusPath `
    "accepted\022_std_io_write_error.clarp"
$stderrResult = Invoke-CapturedProcess `
    $compilerPath `
    @("run", $stderrPath) `
    $blockRoot
if ($stderrResult.ExitCode -ne 0 `
    -or $stderrResult.Stdout -cne "" `
    -or $stderrResult.Stderr -cne "Falha controlada`n") {
    throw "run nao preservou stderr exato."
}
Write-Host "[OK] run preservou exit, stdout e stderr exatos"

$invalidPath = Join-Path `
    $corpusPath `
    "rejected\027_argument_type_mismatch.clarp"
$invalid = Invoke-CapturedProcess `
    $compilerPath `
    @("run", $invalidPath) `
    $blockRoot
if ($invalid.ExitCode -ne 1 `
    -or -not $invalid.Stderr.Contains("T3008")) {
    throw "Programa invalido nao foi rejeitado antes da execucao."
}
Write-Host "[OK] rejeicao antes da execucao"

$temporaryLeaks = @(
    Get-ChildItem `
        -LiteralPath ([IO.Path]::GetTempPath()) `
        -Directory `
        -Filter "clarp-run-*" `
        -ErrorAction SilentlyContinue
)
if ($temporaryLeaks.Count -gt 0) {
    throw "Temporarios clarp-run permaneceram: $($temporaryLeaks.Count)"
}

$signature = Get-AuthenticodeSignature -LiteralPath $compilerPath
Write-Host ""
Write-Host "Auditoria final da Alpha 0.1 concluida."
Write-Host "Entradas no ZIP:      $entryCount"
Write-Host "Fontes .clarp:         $sourceCount"
Write-Host "Compilador portatil:   $($compilerPe.Length) bytes"
Write-Host "Assinatura digital:    $($signature.Status)"
Write-Host "SHA-256 ZIP:           $zipHash"
Write-Host "SHA-256 EXE:           $exeHash"
Write-Host "Extracao auditada em:  $resolvedExtractPath"
