[CmdletBinding()]
param(
    [ValidateSet("linux-x64", "linux-musl-x64")]
    [string]$RuntimeIdentifier = "linux-x64",
    [string]$OutputDirectory = "../outputs",
    [ValidatePattern('^\d+\.\d+\.\d+-alpha\.\d+$')]
    [string]$ReleaseVersion = "0.1.0-alpha.9",
    [ValidatePattern('^alpha-[0-9]+$')]
    [string]$ReleaseTag = "alpha-9",
    [string]$QuickStartFile =
        "docs/QUICKSTART_LINUX_X64.md"
)

$ErrorActionPreference = "Stop"
$projectRoot = [IO.Path]::GetFullPath(
    (Split-Path -Parent $PSScriptRoot))
$buildPropertiesPath = Join-Path $projectRoot "Directory.Build.props"
$buildProperties = [xml][IO.File]::ReadAllText($buildPropertiesPath)
$versionNodes = @(
    $buildProperties.SelectNodes("/Project/PropertyGroup/Version")
)
if ($versionNodes.Count -ne 1 `
    -or $versionNodes[0].InnerText -cne $ReleaseVersion) {
    $sourceVersion = if ($versionNodes.Count -eq 1) {
        $versionNodes[0].InnerText
    }
    else {
        "indeterminada"
    }
    throw (
        "A arvore fonte declara $sourceVersion, mas o script recebeu " +
        "$ReleaseVersion. O empacotamento foi interrompido antes de " +
        "apagar qualquer artefato.")
}
$releaseRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts/$ReleaseTag"))
$attestationPath = Join-Path `
    $releaseRoot `
    "$RuntimeIdentifier-publish.json"
$publish = Join-Path `
    $releaseRoot `
    "$RuntimeIdentifier-self-contained"
$stage = Join-Path `
    $releaseRoot `
    "$RuntimeIdentifier-package-root"
$temporaryTar = Join-Path `
    $releaseRoot `
    "$RuntimeIdentifier-package.tar"
$resolvedOutput = if ([IO.Path]::IsPathRooted($OutputDirectory)) {
    [IO.Path]::GetFullPath($OutputDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $OutputDirectory))
}
$label = if ($RuntimeIdentifier -ceq "linux-musl-x64") {
    "LINUX_MUSL_X64"
}
else {
    "LINUX_X64"
}
$releaseBase =
    "C_LARP_COMPILADOR_${ReleaseVersion}_$label"
$archiveName = "${releaseBase}_PORTATIL.tar.gz"
$binaryName = $releaseBase
$checksumName = "$releaseBase.sha256"
$archivePath = Join-Path $resolvedOutput $archiveName
$binaryPath = Join-Path $resolvedOutput $binaryName
$checksumPath = Join-Path $resolvedOutput $checksumName
$publishedCompiler = Join-Path $publish "clarp"
$utf8 = [Text.UTF8Encoding]::new($false)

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
    $comparison =
        if ([IO.Path]::DirectorySeparatorChar -eq [char]'\') {
            [StringComparison]::OrdinalIgnoreCase
        }
        else {
            [StringComparison]::Ordinal
        }
    if (-not $resolvedPath.StartsWith(
            $rootPrefix,
            $comparison)) {
        throw "$Description fora da raiz permitida: $resolvedPath"
    }
}

function Assert-LinuxElf64Amd64 {
    param([string]$Path)

    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 20 `
        -or $bytes[0] -ne 0x7F `
        -or $bytes[1] -ne [byte][char]'E' `
        -or $bytes[2] -ne [byte][char]'L' `
        -or $bytes[3] -ne [byte][char]'F' `
        -or $bytes[4] -ne 2 `
        -or $bytes[5] -ne 1 `
        -or [BitConverter]::ToUInt16($bytes, 18) -ne 0x003E) {
        throw "O compilador publicado nao e ELF64 AMD64: $Path"
    }
}

function Set-TarExecutableMode {
    param(
        [string]$TarPath,
        [string]$EntryName
    )

    $bytes = [IO.File]::ReadAllBytes($TarPath)
    $ascii = [Text.Encoding]::ASCII
    $offset = 0
    $found = $false
    while ($offset + 512 -le $bytes.Length) {
        $nonzero = $false
        for ($index = 0; $index -lt 512; $index++) {
            if ($bytes[$offset + $index] -ne 0) {
                $nonzero = $true
                break
            }
        }
        if (-not $nonzero) {
            break
        }

        $name = $ascii.GetString($bytes, $offset, 100).
            TrimEnd([char]0)
        $prefix = $ascii.GetString($bytes, $offset + 345, 155).
            TrimEnd([char]0)
        $fullName = if ($prefix.Length -eq 0) {
            $name
        }
        else {
            "$prefix/$name"
        }
        $normalized = $fullName.TrimStart(
            [char[]]@('.', '/'))

        if ($normalized -ceq $EntryName) {
            $mode = $ascii.GetBytes("0000755" + [char]0)
            [Array]::Copy($mode, 0, $bytes, $offset + 100, 8)
            for ($index = 0; $index -lt 8; $index++) {
                $bytes[$offset + 148 + $index] = 0x20
            }

            $checksum = 0
            for ($index = 0; $index -lt 512; $index++) {
                $checksum += $bytes[$offset + $index]
            }
            $checksumText =
                [Convert]::ToString($checksum, 8).
                    PadLeft(6, '0') +
                [char]0 +
                " "
            $checksumBytes = $ascii.GetBytes($checksumText)
            [Array]::Copy(
                $checksumBytes,
                0,
                $bytes,
                $offset + 148,
                8)
            $found = $true
        }

        $sizeText = $ascii.GetString(
            $bytes,
            $offset + 124,
            12).Trim([char[]]@([char]0, ' '))
        $size = if ($sizeText.Length -eq 0) {
            0L
        }
        else {
            [Convert]::ToInt64($sizeText, 8)
        }
        $dataBlocks = [Math]::Ceiling($size / 512.0)
        $offset += 512 + [int64]$dataBlocks * 512
    }

    if (-not $found) {
        throw "Entrada `$EntryName` nao encontrada no TAR."
    }
    [IO.File]::WriteAllBytes($TarPath, $bytes)
}

function Compress-Gzip {
    param(
        [string]$InputPath,
        [string]$OutputPath
    )

    $input = [IO.File]::OpenRead($InputPath)
    try {
        $output = [IO.File]::Create($OutputPath)
        try {
            $gzip = [IO.Compression.GZipStream]::new(
                $output,
                [IO.Compression.CompressionLevel]::Optimal,
                $true)
            try {
                $input.CopyTo($gzip)
            }
            finally {
                $gzip.Dispose()
            }
        }
        finally {
            $output.Dispose()
        }
    }
    finally {
        $input.Dispose()
    }
}

Assert-DescendantPath `
    -Path $publish `
    -Root $releaseRoot `
    -Description "Publish"
Assert-DescendantPath `
    -Path $stage `
    -Root $releaseRoot `
    -Description "Stage"
Assert-DescendantPath `
    -Path $temporaryTar `
    -Root $releaseRoot `
    -Description "TAR temporario"

$tarCommand = Get-Command tar -ErrorAction Stop
foreach ($requiredFile in @(
        $publishedCompiler,
        $attestationPath,
        (Join-Path $projectRoot $QuickStartFile),
        (Join-Path $projectRoot "AVISO-ALPHA.md"))) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Arquivo obrigatorio ausente: $requiredFile"
    }
}

$publishedFiles = @(
    Get-ChildItem -LiteralPath $publish -File
)
if ($publishedFiles.Count -ne 1 `
    -or $publishedFiles[0].Name -cne "clarp" `
    -or @(Get-ChildItem -LiteralPath $publish -Directory).Count -gt 0) {
    throw "O publish deve conter somente o arquivo `clarp`."
}
Assert-LinuxElf64Amd64 $publishedCompiler
$attestation = Get-Content `
    -LiteralPath $attestationPath `
    -Raw `
    -Encoding UTF8 |
    ConvertFrom-Json
$publishedHash = (
    Get-FileHash -LiteralPath $publishedCompiler -Algorithm SHA256
).Hash
$publishedLength = (
    Get-Item -LiteralPath $publishedCompiler
).Length
if ($attestation.schemaVersion -ne 1 `
    -or $attestation.product -cne "C Larp Compiler" `
    -or $attestation.compilerVersion -cne $ReleaseVersion `
    -or $attestation.runtimeIdentifier -cne $RuntimeIdentifier `
    -or $attestation.compilerSha256 -cne $publishedHash `
    -or [int64]$attestation.compilerBytes -ne $publishedLength) {
    throw (
        "O atestado de publish nao corresponde ao executavel, a versao " +
        "e ao RID solicitados.")
}

New-Item -ItemType Directory -Path $resolvedOutput -Force |
    Out-Null
if (Test-Path -LiteralPath $stage) {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
foreach ($oldFile in @(
        $temporaryTar,
        $archivePath,
        $binaryPath,
        $checksumPath)) {
    if (Test-Path -LiteralPath $oldFile) {
        Remove-Item -LiteralPath $oldFile -Force
    }
}

New-Item -ItemType Directory -Path $stage |
    Out-Null
try {
    Copy-Item `
        -LiteralPath $publishedCompiler `
        -Destination (Join-Path $stage "clarp")
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "corpus") `
        -Destination $stage `
        -Recurse
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "examples") `
        -Destination $stage `
        -Recurse
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "docs") `
        -Destination $stage `
        -Recurse
    Copy-Item `
        -LiteralPath (Join-Path `
            $projectRoot `
            $QuickStartFile) `
        -Destination (Join-Path $stage "LEIA-ME-LINUX.md")
    Copy-Item `
        -LiteralPath (Join-Path $projectRoot "AVISO-ALPHA.md") `
        -Destination $stage
    Copy-Item `
        -LiteralPath $attestationPath `
        -Destination (Join-Path $stage "PUBLISH.json")

    $release = [ordered]@{
        schemaVersion = 1
        product = "C Larp Compiler"
        compilerVersion = $ReleaseVersion
        languageVersion = "0.1"
        host = $RuntimeIdentifier
        nativeTarget = "linux-x64-elf64"
        distribution = "self-contained-single-file"
        dotnetRequired = $false
        experimental = $true
        terminalEditor = $true
    }
    if ($ReleaseVersion -ceq "0.1.0-alpha.10") {
        $release["interactiveInput"] = $true
        $release["stdIoFunctions"] = 7
    }
    [IO.File]::WriteAllText(
        (Join-Path $stage "RELEASE.json"),
        ($release | ConvertTo-Json) + "`n",
        $utf8)

    $stagePrefix = [IO.Path]::GetFullPath($stage).
        TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar
    $manifestLines = @(
        Get-ChildItem -LiteralPath $stage -Recurse -File |
            Where-Object {
                $_.Name -cne "MANIFEST-SHA256.txt"
            } |
            ForEach-Object {
                $relative = $_.FullName.Substring(
                    $stagePrefix.Length).Replace("\", "/")
                $hash = (
                    Get-FileHash `
                        -LiteralPath $_.FullName `
                        -Algorithm SHA256
                ).Hash
                [pscustomobject]@{
                    Path = $relative
                    Line = "$hash *$relative"
                }
            } |
            Sort-Object Path |
            ForEach-Object { $_.Line }
    )
    [IO.File]::WriteAllText(
        (Join-Path $stage "MANIFEST-SHA256.txt"),
        ($manifestLines -join "`n") + "`n",
        $utf8)

    & $tarCommand.Source -cf $temporaryTar -C $stage "."
    if ($LASTEXITCODE -ne 0) {
        throw "Falha ao criar o arquivo TAR."
    }
    Set-TarExecutableMode `
        -TarPath $temporaryTar `
        -EntryName "clarp"
    Compress-Gzip `
        -InputPath $temporaryTar `
        -OutputPath $archivePath

    Copy-Item `
        -LiteralPath $publishedCompiler `
        -Destination $binaryPath
    $archiveHash = (
        Get-FileHash -LiteralPath $archivePath -Algorithm SHA256
    ).Hash
    $binaryHash = (
        Get-FileHash -LiteralPath $binaryPath -Algorithm SHA256
    ).Hash
    [IO.File]::WriteAllText(
        $checksumPath,
        ("$archiveHash *$archiveName`n" +
            "$binaryHash *$binaryName`n"),
        $utf8)
}
finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
    if (Test-Path -LiteralPath $temporaryTar) {
        Remove-Item -LiteralPath $temporaryTar -Force
    }
}

Write-Host ""
Write-Host "Pacote $RuntimeIdentifier concluido."
Write-Host "Pacote:     $archivePath"
Write-Host "Executavel: $binaryPath"
Write-Host "SHA-256:    $checksumPath"
