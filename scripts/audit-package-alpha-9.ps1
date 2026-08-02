[CmdletBinding()]
param(
    [string]$ZipPath = "",
    [string]$PortableExePath = "",
    [string]$ChecksumPath = "",
    [string]$ExtractPath = ""
)

$ErrorActionPreference = "Stop"
$releaseBase = "C_LARP_COMPILADOR_0.1.0-alpha.9_WINDOWS_X64"
$expectedVersionLine =
    "C Larp Compiler 0.1.0-alpha.9 (windows-x64)"
$maximumEntryCount = 10000
$maximumEntryBytes = 512MB
$maximumExpandedBytes = 1GB
$maximumCompressionRatio = 1000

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
        "..\artifacts\alpha-9\auditoria limpa com a$([char]0x00E7)ao & simbolos"
}

$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$releaseRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts\alpha-9"))

function Resolve-ProjectPath {
    param([string]$Path)

    if ([IO.Path]::IsPathRooted($Path)) {
        return [IO.Path]::GetFullPath($Path)
    }

    return [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $Path))
}

$resolvedZipPath = Resolve-ProjectPath $ZipPath
$resolvedPortableExe = Resolve-ProjectPath $PortableExePath
$resolvedChecksumPath = Resolve-ProjectPath $ChecksumPath
$resolvedExtractPath = Resolve-ProjectPath $ExtractPath
$validationScript = Join-Path `
    $projectRoot `
    "scripts\validate-end-to-end.ps1"
$quickStartSource = Join-Path `
    $projectRoot `
    "docs\QUICKSTART_ALPHA_9.md"

function Assert-DescendantPath {
    param(
        [string]$Path,
        [string]$Root,
        [string]$Description
    )

    $resolvedPath = [IO.Path]::GetFullPath($Path)
    $resolvedRoot = [IO.Path]::GetFullPath($Root)
    $rootPrefix = $resolvedRoot.TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar
    if (-not $resolvedPath.StartsWith(
            $rootPrefix,
            [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description fora de artifacts\alpha-9: $resolvedPath"
    }
}

function Get-RelativeFileNames {
    param(
        [string]$Root,
        [string]$Prefix
    )

    if (-not (Test-Path -LiteralPath $Root -PathType Container)) {
        throw "Diretorio obrigatorio nao encontrado: $Root"
    }

    $resolvedRoot = [IO.Path]::GetFullPath($Root)
    $rootPrefix = $resolvedRoot.TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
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

function Assert-SourceTreeMatches {
    param(
        [string]$SourceRoot,
        [string]$DestinationRoot,
        [string]$Description
    )

    $resolvedSource = [IO.Path]::GetFullPath($SourceRoot)
    $resolvedDestination = [IO.Path]::GetFullPath($DestinationRoot)
    $sourcePrefix = $resolvedSource.TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar
    $sourceFiles = @(
        Get-ChildItem -LiteralPath $resolvedSource -Recurse -File
    )
    $destinationFiles = @(
        Get-ChildItem -LiteralPath $resolvedDestination -Recurse -File
    )
    if ($sourceFiles.Count -ne $destinationFiles.Count) {
        throw "$Description divergiu na quantidade de arquivos."
    }

    foreach ($sourceFile in $sourceFiles) {
        $relative = $sourceFile.FullName.Substring(
            $sourcePrefix.Length)
        $destinationPath = Join-Path $resolvedDestination $relative
        if (-not (Test-Path -LiteralPath $destinationPath -PathType Leaf)) {
            throw "$Description nao contem: $relative"
        }
        $sourceHash = (
            Get-FileHash -LiteralPath $sourceFile.FullName -Algorithm SHA256
        ).Hash
        $destinationHash = (
            Get-FileHash -LiteralPath $destinationPath -Algorithm SHA256
        ).Hash
        if ($sourceHash -cne $destinationHash) {
            throw "$Description divergiu do fonte: $relative"
        }
    }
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
    $missingRuntime = Join-Path `
        $resolvedExtractPath `
        "__runtime_inexistente__"
    foreach ($runtimeVariable in @(
            "DOTNET_ROOT",
            "DOTNET_ROOT_X64",
            "DOTNET_ROOT_X86",
            "DOTNET_ROOT_ARM64",
            "DOTNET_ROOT(x86)")) {
        $startInfo.EnvironmentVariables[$runtimeVariable] =
            $missingRuntime
    }
    $startInfo.EnvironmentVariables["DOTNET_MULTILEVEL_LOOKUP"] = "0"
    $startInfo.EnvironmentVariables["DOTNET_ROLL_FORWARD"] = "Disable"

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $process.StandardInput.Close()
        $stdoutTask = $process.StandardOutput.ReadToEndAsync()
        $stderrTask = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($TimeoutMilliseconds)) {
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

            throw "Processo excedeu $TimeoutMilliseconds ms: $FileName"
        }

        if (-not $stdoutTask.Wait(5000) `
            -or -not $stderrTask.Wait(5000)) {
            throw "Captura de saida nao terminou: $FileName"
        }
        [pscustomobject]@{
            ExitCode = $process.ExitCode
            Stdout = $stdoutTask.Result
            Stderr = $stderrTask.Result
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

    $optionalStart = $peOffset + 24
    [pscustomobject]@{
        Machine = [BitConverter]::ToUInt16(
            $bytes,
            $peOffset + 4)
        OptionalMagic = [BitConverter]::ToUInt16(
            $bytes,
            $optionalStart)
        ClrRva = [BitConverter]::ToUInt32(
            $bytes,
            $optionalStart + 224)
        Length = $bytes.Length
    }
}

function Get-SafeArchivePath {
    param(
        [string]$EntryName,
        [bool]$IsDirectory
    )

    if ([string]::IsNullOrEmpty($EntryName) `
        -or $EntryName.IndexOf([char]0) -ge 0) {
        throw "Entrada vazia ou com NUL no ZIP."
    }

    $normalized = $EntryName.Replace("\", "/")
    if ($normalized.StartsWith("/") `
        -or $normalized.StartsWith("//") `
        -or $normalized -match '^[A-Za-z]:') {
        throw "Entrada absoluta no ZIP: $EntryName"
    }

    if ($IsDirectory) {
        $normalized = $normalized.TrimEnd("/")
    }
    elseif ($normalized.EndsWith("/")) {
        throw "Entrada de arquivo termina em separador: $EntryName"
    }

    if ([string]::IsNullOrEmpty($normalized) `
        -or $normalized.Contains("//")) {
        throw "Entrada com caminho vazio no ZIP: $EntryName"
    }

    $segments = @($normalized.Split("/"))
    foreach ($segment in $segments) {
        if ([string]::IsNullOrEmpty($segment) `
            -or $segment -eq "." `
            -or $segment -eq ".." `
            -or $segment.EndsWith(".") `
            -or $segment.EndsWith(" ") `
            -or $segment -match '[<>:"|?*]' `
            -or $segment -match
                '^(?i:CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(?:\..*)?$') {
            throw "Entrada insegura para Windows no ZIP: $EntryName"
        }
    }

    return $normalized
}

Assert-DescendantPath `
    -Path $resolvedExtractPath `
    -Root $releaseRoot `
    -Description "Extracao de auditoria"

foreach ($requiredFile in @(
        $resolvedZipPath,
        $resolvedPortableExe,
        $resolvedChecksumPath,
        $validationScript,
        $quickStartSource)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Arquivo obrigatorio nao encontrado: $requiredFile"
    }
}

if (Test-Path -LiteralPath $resolvedExtractPath) {
    Remove-Item -LiteralPath $resolvedExtractPath -Recurse -Force
}

$zipName = [IO.Path]::GetFileName($resolvedZipPath)
$exeName = [IO.Path]::GetFileName($resolvedPortableExe)
$checksumName = [IO.Path]::GetFileName($resolvedChecksumPath)
if ($zipName -cne "$releaseBase`_PORTATIL.zip" `
    -or $exeName -cne "$releaseBase.exe" `
    -or $checksumName -cne "$releaseBase.sha256") {
    throw "Nomes dos artefatos nao correspondem a Alpha 9."
}

$zipHash = (
    Get-FileHash -LiteralPath $resolvedZipPath -Algorithm SHA256
).Hash
$exeHash = (
    Get-FileHash -LiteralPath $resolvedPortableExe -Algorithm SHA256
).Hash
$checksumLines = @(
    Get-Content `
        -LiteralPath $resolvedChecksumPath `
        -Encoding UTF8 |
        Where-Object { $_.Length -gt 0 }
)
if ($checksumLines.Count -ne 2) {
    throw "Arquivo SHA-256 deve conter exatamente duas linhas."
}

$externalHashes = @{}
foreach ($line in $checksumLines) {
    if ($line -cnotmatch '^([A-F0-9]{64}) \*([^/\\]+)$') {
        throw "Linha invalida no SHA-256 externo: $line"
    }
    if ($externalHashes.ContainsKey($Matches[2])) {
        throw "Nome duplicado no SHA-256 externo: $($Matches[2])"
    }

    $externalHashes.Add($Matches[2], $Matches[1])
}
if ($externalHashes.Count -ne 2 `
    -or -not $externalHashes.ContainsKey($zipName) `
    -or -not $externalHashes.ContainsKey($exeName) `
    -or $externalHashes[$zipName] -cne $zipHash `
    -or $externalHashes[$exeName] -cne $exeHash) {
    throw "Arquivo SHA-256 nao corresponde exatamente aos artefatos."
}
Write-Host "[OK] hashes externos e nomes dos artefatos"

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
$expectedSet = [Collections.Generic.HashSet[string]]::new(
    [StringComparer]::Ordinal)
$expectedDirectorySet =
    [Collections.Generic.HashSet[string]]::new(
        [StringComparer]::OrdinalIgnoreCase)
foreach ($expectedEntry in $expectedEntries) {
    if (-not $expectedSet.Add($expectedEntry)) {
        throw "Allowlist contem caminho duplicado: $expectedEntry"
    }

    $segments = @($expectedEntry.Split("/"))
    for ($index = 1; $index -lt $segments.Count; $index++) {
        [void]$expectedDirectorySet.Add(
            ($segments[0..($index - 1)] -join "/"))
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($resolvedZipPath)
try {
    if ($archive.Entries.Count -gt $maximumEntryCount) {
        throw "ZIP excede $maximumEntryCount entradas."
    }

    $archiveNames = [Collections.Generic.HashSet[string]]::new(
        [StringComparer]::OrdinalIgnoreCase)
    $fileEntries = @()
    [long]$expandedBytes = 0
    foreach ($entry in $archive.Entries) {
        $isDirectory = [string]::IsNullOrEmpty($entry.Name)
        $safeName = Get-SafeArchivePath `
            -EntryName $entry.FullName `
            -IsDirectory $isDirectory
        if (-not $archiveNames.Add($safeName)) {
            throw "ZIP contem caminho duplicado ou ambiguo: $safeName"
        }
        if ($isDirectory `
            -and -not $expectedDirectorySet.Contains($safeName)) {
            throw "ZIP contem diretorio vazio ou inesperado: $safeName"
        }

        $unixFileType = (
            ($entry.ExternalAttributes -shr 16) -band 0xF000)
        $windowsAttributes = $entry.ExternalAttributes -band 0xFFFF
        if ($unixFileType -eq 0xA000 `
            -or ($windowsAttributes -band 0x0400) -ne 0) {
            throw "ZIP contem link ou reparse point: $safeName"
        }

        if (-not $isDirectory) {
            if ($entry.Length -gt $maximumEntryBytes) {
                throw "Entrada excede $maximumEntryBytes bytes: $safeName"
            }
            $expandedBytes += $entry.Length
            if ($expandedBytes -gt $maximumExpandedBytes) {
                throw "ZIP excede $maximumExpandedBytes bytes expandidos."
            }
            if ($entry.Length -gt 0 `
                -and $entry.CompressedLength -eq 0) {
                throw "Entrada comprimida invalida: $safeName"
            }
            if ($entry.CompressedLength -gt 0 `
                -and ($entry.Length / $entry.CompressedLength) -gt
                    $maximumCompressionRatio) {
                throw "Taxa de compressao excessiva: $safeName"
            }

            $fileEntries += [pscustomobject]@{
                Entry = $entry
                Name = $safeName
            }
        }
    }

    $actualSet = [Collections.Generic.HashSet[string]]::new(
        [StringComparer]::Ordinal)
    foreach ($fileEntry in $fileEntries) {
        [void]$actualSet.Add($fileEntry.Name)
    }
    $missing = @(
        $expectedEntries |
            Where-Object { -not $actualSet.Contains($_) }
    )
    $unexpected = @(
        $fileEntries.Name |
            Where-Object { -not $expectedSet.Contains($_) }
    )
    if ($missing.Count -gt 0 -or $unexpected.Count -gt 0) {
        throw (
            "Conteudo do ZIP divergiu. Ausentes: " +
            ($missing -join ", ") +
            "; inesperados: " +
            ($unexpected -join ", "))
    }

    $entryCount = $fileEntries.Count
    $sourceCount = @(
        $fileEntries.Name |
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
Write-Host "[OK] allowlist exata, ZIP seguro e limites de expansao"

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
    if ($line -cnotmatch '^([A-F0-9]{64}) \*(.+)$') {
        throw "Linha invalida no manifesto interno: $line"
    }

    $expectedHash = $Matches[1]
    $relative = Get-SafeArchivePath `
        -EntryName $Matches[2] `
        -IsDirectory $false
    if ($relative -ceq "MANIFEST-SHA256.txt") {
        throw "Manifesto interno nao deve listar a si mesmo."
    }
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

$extractPrefix = $resolvedExtractPath.TrimEnd([char[]]@(
        [IO.Path]::DirectorySeparatorChar,
        [IO.Path]::AltDirectorySeparatorChar)) +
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
Write-Host "[OK] manifesto SHA-256 interno completo"

foreach ($tree in @(
        @{
            Name = "corpus"
            Source = Join-Path $projectRoot "corpus"
        },
        @{
            Name = "examples"
            Source = Join-Path $projectRoot "examples"
        },
        @{
            Name = "docs"
            Source = Join-Path $projectRoot "docs"
        })) {
    Assert-SourceTreeMatches `
        -SourceRoot $tree.Source `
        -DestinationRoot (Join-Path $resolvedExtractPath $tree.Name) `
        -Description $tree.Name
}
$noticeSource = Join-Path $projectRoot "AVISO-ALPHA.md"
$noticePackaged = Join-Path $resolvedExtractPath "AVISO-ALPHA.md"
if ((Get-FileHash -LiteralPath $noticeSource -Algorithm SHA256).Hash -cne
        (Get-FileHash -LiteralPath $noticePackaged -Algorithm SHA256).Hash) {
    throw "AVISO-ALPHA.md divergiu da arvore-fonte."
}
Write-Host "[OK] corpus, exemplos, documentos e aviso identicos ao fonte"

$releasePath = Join-Path $resolvedExtractPath "RELEASE.json"
$release = Get-Content `
    -LiteralPath $releasePath `
    -Raw `
    -Encoding UTF8 |
    ConvertFrom-Json
$releasePropertyNames = @(
    $release.PSObject.Properties |
        ForEach-Object { $_.Name } |
        Sort-Object
)
$expectedReleaseProperties = @(
    "compilerVersion",
    "distribution",
    "dotnetRequired",
    "experimental",
    "languageVersion",
    "product",
    "schemaVersion",
    "target",
    "terminalEditor"
) | Sort-Object
if (($releasePropertyNames -join "`n") -cne
        ($expectedReleaseProperties -join "`n") `
    -or $release.schemaVersion -ne 1 `
    -or $release.product -cne "C Larp Compiler" `
    -or $release.compilerVersion -cne "0.1.0-alpha.9" `
    -or $release.languageVersion -cne "0.1" `
    -or $release.target -cne "windows-x64" `
    -or $release.distribution -cne "self-contained-single-file" `
    -or $release.dotnetRequired -ne $false `
    -or $release.experimental -ne $true `
    -or $release.terminalEditor -ne $true) {
    throw "RELEASE.json nao descreve exatamente a Alpha 9."
}

$quickStartPackaged = Join-Path $resolvedExtractPath "LEIA-ME.md"
$quickStartHash = (
    Get-FileHash -LiteralPath $quickStartSource -Algorithm SHA256
).Hash
$packagedQuickStartHash = (
    Get-FileHash -LiteralPath $quickStartPackaged -Algorithm SHA256
).Hash
if ($quickStartHash -cne $packagedQuickStartHash) {
    throw "LEIA-ME.md nao e copia exata de QUICKSTART_ALPHA_9.md."
}
Write-Host "[OK] metadados da release e LEIA-ME da Alpha 9"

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
Write-Host "[OK] executaveis identicos e clarp.exe PE32+ AMD64"

$temporaryBaseline = [Collections.Generic.HashSet[string]]::new(
    [StringComparer]::OrdinalIgnoreCase)
foreach ($temporaryDirectory in @(
        Get-ChildItem `
            -LiteralPath ([IO.Path]::GetTempPath()) `
            -Directory `
            -Filter "clarp-run-*" `
            -ErrorAction SilentlyContinue)) {
    [void]$temporaryBaseline.Add($temporaryDirectory.FullName)
}

$version = Invoke-CapturedProcess `
    $compilerPath `
    @("--version") `
    $releaseRoot
if ($version.ExitCode -ne 0 `
    -or $version.Stdout.TrimEnd([char[]]"`r`n") -cne
        $expectedVersionLine `
    -or $version.Stderr -cne "") {
    throw "Versao do compilador extraido divergiu."
}
Write-Host "[OK] versao e independencia do runtime global"

$help = Invoke-CapturedProcess `
    $compilerPath `
    @("--help") `
    $releaseRoot
if ($help.ExitCode -ne 0 -or $help.Stderr -cne "") {
    throw "Ajuda publica falhou."
}
foreach ($expectedCommand in @(
        "clarp --version",
        "clarp --help",
        "clarp doctor",
        "clarp corpus validate",
        "clarp corpus lex",
        "clarp corpus parse",
        "clarp corpus semantic",
        "clarp corpus ir",
        "clarp corpus backend",
        "clarp check <arquivo>",
        "clarp emit tokens <arq>",
        "clarp emit ast <arquivo>",
        "clarp emit typed-ir <arq>",
        "clarp build <arq> [-o exe]",
        "clarp run <arquivo>")) {
    if (-not $help.Stdout.Contains($expectedCommand)) {
        throw "Ajuda publica nao contem: $expectedCommand"
    }
}
Write-Host "[OK] todos os comandos publicos documentados"

$banner = Invoke-CapturedProcess $compilerPath @() $releaseRoot
if ($banner.ExitCode -ne 0 `
    -or $banner.Stderr -cne "" `
    -or -not $banner.Stdout.Contains("C LARP COMPILER") `
    -or -not $banner.Stdout.Contains("0.1.0-alpha.9") `
    -or -not $banner.Stdout.Contains("Ctrl+N") `
    -or -not $banner.Stdout.Contains("Ctrl+S") `
    -or -not $banner.Stdout.Contains("F5") `
    -or -not $banner.Stdout.Contains("F6") `
    -or -not $banner.Stdout.Contains("F7")) {
    throw "Terminal Alpha 9 nao apresentou editor e atalhos esperados."
}
Write-Host "[OK] terminal Alpha 9 e atalhos do editor"

$doctor = Invoke-CapturedProcess $compilerPath @("doctor") $releaseRoot
if ($doctor.ExitCode -ne 0 `
    -or -not $doctor.Stdout.Contains(
        "Ambiente aprovado para compilar e executar C Larp.")) {
    throw "Doctor nao aprovou o host da auditoria."
}
Write-Host "[OK] doctor"

$defaultCorpus = Invoke-CapturedProcess `
    $compilerPath `
    @("corpus", "validate") `
    $releaseRoot
if ($defaultCorpus.ExitCode -ne 0 `
    -or -not $defaultCorpus.Stdout.Contains("Casos:       51")) {
    throw "Corpus padrao ao lado do executavel nao foi localizado."
}
Write-Host "[OK] corpus padrao fora do diretorio extraido"

$examplesRoot = Join-Path $resolvedExtractPath "examples"
foreach ($example in Get-ChildItem `
        -LiteralPath $examplesRoot `
        -Filter "*.clarp" `
        -File) {
    $checked = Invoke-CapturedProcess `
        $compilerPath `
        @("check", $example.FullName) `
        $releaseRoot
    if ($checked.ExitCode -ne 0 `
        -or $checked.Stderr -cne "") {
        throw "Exemplo invalido no pacote: $($example.Name)"
    }
}
Write-Host "[OK] todos os exemplos verificados"

$corpusPath = Join-Path $resolvedExtractPath "corpus"
& $validationScript `
    -CorpusDirectory $corpusPath `
    -CompilerPath $compilerPath
# O validador e um script PowerShell e sinaliza falhas com terminating error;
# $LASTEXITCODE pertence a processos nativos anteriores e nao e confiavel aqui.
Write-Host "[OK] corpus e fluxo ponta a ponta pelo pacote"

$helloPath = Join-Path $examplesRoot "hello.clarp"
$outputDirectory = Join-Path $resolvedExtractPath "programa gerado"
New-Item -ItemType Directory -Path $outputDirectory | Out-Null
$helloExe = Join-Path $outputDirectory "hello.exe"
$build = Invoke-CapturedProcess `
    $compilerPath `
    @("build", $helloPath, "-o", $helloExe) `
    $releaseRoot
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
    $releaseRoot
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
    $releaseRoot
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
    $releaseRoot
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
    $releaseRoot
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
        -ErrorAction SilentlyContinue |
        Where-Object { -not $temporaryBaseline.Contains($_.FullName) }
)
if ($temporaryLeaks.Count -gt 0) {
    throw "Novos temporarios clarp-run permaneceram: $($temporaryLeaks.Count)"
}
Write-Host "[OK] nenhuma fuga temporaria nova"

$signature = Get-AuthenticodeSignature -LiteralPath $compilerPath
Write-Host ""
Write-Host "Auditoria final da Alpha 9 concluida."
Write-Host "Entradas no ZIP:      $entryCount"
Write-Host "Fontes .clarp:         $sourceCount"
Write-Host "Bytes expandidos:      $expandedBytes"
Write-Host "Compilador portatil:   $($compilerPe.Length) bytes"
Write-Host "Assinatura digital:    $($signature.Status)"
Write-Host "SHA-256 ZIP:           $zipHash"
Write-Host "SHA-256 EXE:           $exeHash"
Write-Host "Extracao auditada em:  $resolvedExtractPath"
