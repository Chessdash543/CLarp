[CmdletBinding()]
param(
    [string]$OutputDirectory = "..\outputs",
    [string]$PublishedDirectory =
        "artifacts\alpha-9\windows-x64-self-contained",
    [ValidatePattern('^\d+\.\d+\.\d+-alpha\.\d+$')]
    [string]$ReleaseVersion = "0.1.0-alpha.9",
    [ValidatePattern('^alpha-[0-9]+$')]
    [string]$ReleaseTag = "alpha-9",
    [string]$QuickStartFile = "docs\QUICKSTART_ALPHA_9.md"
)

$ErrorActionPreference = "Stop"
$releaseBase = "C_LARP_COMPILADOR_${ReleaseVersion}_WINDOWS_X64"
$expectedVersionLine =
    "C Larp Compiler $ReleaseVersion (windows-x64)"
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
    (Join-Path $projectRoot "artifacts\$ReleaseTag"))
$stage = Join-Path $releaseRoot "package-root"
$publish = if ([IO.Path]::IsPathRooted($PublishedDirectory)) {
    [IO.Path]::GetFullPath($PublishedDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $PublishedDirectory))
}
$resolvedOutput = if ([IO.Path]::IsPathRooted($OutputDirectory)) {
    [IO.Path]::GetFullPath($OutputDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $OutputDirectory))
}
$zipName = "$releaseBase`_PORTATIL.zip"
$exeName = "$releaseBase.exe"
$checksumName = "$releaseBase.sha256"
$zipPath = Join-Path $resolvedOutput $zipName
$portableExePath = Join-Path $resolvedOutput $exeName
$checksumPath = Join-Path $resolvedOutput $checksumName
$publishedCompiler = Join-Path $publish "clarp.exe"
$quickStart = Join-Path $projectRoot $QuickStartFile
$alphaNotice = Join-Path $projectRoot "AVISO-ALPHA.md"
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
    if (-not $resolvedPath.StartsWith(
            $rootPrefix,
            [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description fora de artifacts\$ReleaseTag`: $resolvedPath"
    }
}

function Invoke-Version {
    param([string]$CompilerPath)

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $CompilerPath
    $startInfo.Arguments = "--version"
    $startInfo.WorkingDirectory = $publish
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.CreateNoWindow = $true
    $startInfo.StandardOutputEncoding = [Text.Encoding]::UTF8
    $startInfo.StandardErrorEncoding = [Text.Encoding]::UTF8

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $process.StandardInput.Close()
        $stdoutTask = $process.StandardOutput.ReadToEndAsync()
        $stderrTask = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(30000)) {
            try {
                $process.Kill()
            }
            catch {
            }

            throw "clarp.exe excedeu 30000 ms ao consultar a versao."
        }

        $stdoutTask.Wait()
        $stderrTask.Wait()
        if ($process.ExitCode -ne 0 `
            -or $stdoutTask.Result.TrimEnd([char[]]"`r`n") -cne
                $expectedVersionLine `
            -or $stderrTask.Result -cne "") {
            throw "O publish informado nao e da versao $ReleaseVersion."
        }
    }
    finally {
        $process.Dispose()
    }
}

Assert-DescendantPath `
    -Path $stage `
    -Root $releaseRoot `
    -Description "Stage"
Assert-DescendantPath `
    -Path $publish `
    -Root $releaseRoot `
    -Description "Diretorio publicado"

foreach ($requiredFile in @(
        $publishedCompiler,
        $quickStart,
        $alphaNotice)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Arquivo obrigatorio nao encontrado: $requiredFile"
    }
}

$publishFiles = @(
    Get-ChildItem -LiteralPath $publish -File
)
if ($publishFiles.Count -ne 1 `
    -or $publishFiles[0].Name -cne "clarp.exe") {
    throw "Diretorio publicado nao contem somente clarp.exe."
}
if (@(Get-ChildItem -LiteralPath $publish -Directory).Count -gt 0) {
    throw "Diretorio publicado contem subdiretorios inesperados."
}

Invoke-Version $publishedCompiler

New-Item -ItemType Directory -Path $resolvedOutput -Force | Out-Null
if (Test-Path -LiteralPath $stage) {
    Remove-Item -LiteralPath $stage -Recurse -Force
}

foreach ($oldFile in @($zipPath, $portableExePath, $checksumPath)) {
    if (Test-Path -LiteralPath $oldFile) {
        Remove-Item -LiteralPath $oldFile -Force
    }
}

New-Item -ItemType Directory -Path $stage | Out-Null
try {
    Copy-Item `
        -LiteralPath $publishedCompiler `
        -Destination (Join-Path $stage "clarp.exe")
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
        -LiteralPath $quickStart `
        -Destination (Join-Path $stage "LEIA-ME.md")
    Copy-Item `
        -LiteralPath $alphaNotice `
        -Destination $stage

    $release = [ordered]@{
        schemaVersion = 1
        product = "C Larp Compiler"
        compilerVersion = $ReleaseVersion
        languageVersion = "0.1"
        target = "windows-x64"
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

    $stagePrefix = [IO.Path]::GetFullPath($stage).TrimEnd([char[]]@(
            [IO.Path]::DirectorySeparatorChar,
            [IO.Path]::AltDirectorySeparatorChar)) +
        [IO.Path]::DirectorySeparatorChar
    $manifestLines = @(
        Get-ChildItem -LiteralPath $stage -Recurse -File |
            Where-Object { $_.Name -cne "MANIFEST-SHA256.txt" } |
            ForEach-Object {
                $relative = $_.FullName.Substring(
                    $stagePrefix.Length).Replace("\", "/")
                $hash = (
                    Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256
                ).Hash
                [pscustomobject]@{
                    Path = $relative
                    Line = "$hash *$relative"
                }
            } |
            Sort-Object Path |
            ForEach-Object { $_.Line }
    )
    if ($manifestLines.Count -eq 0) {
        throw "Stage vazio; manifesto nao pode ser criado."
    }
    [IO.File]::WriteAllText(
        (Join-Path $stage "MANIFEST-SHA256.txt"),
        ($manifestLines -join "`n") + "`n",
        $utf8)

    Compress-Archive `
        -Path (Join-Path $stage "*") `
        -DestinationPath $zipPath `
        -CompressionLevel Optimal

    Copy-Item `
        -LiteralPath $publishedCompiler `
        -Destination $portableExePath

    $zipHash = (
        Get-FileHash -LiteralPath $zipPath -Algorithm SHA256
    ).Hash
    $exeHash = (
        Get-FileHash -LiteralPath $portableExePath -Algorithm SHA256
    ).Hash
    $checksumLines = @(
        "$zipHash *$zipName",
        "$exeHash *$exeName"
    )
    [IO.File]::WriteAllText(
        $checksumPath,
        ($checksumLines -join "`n") + "`n",
        $utf8)
}
finally {
    if (Test-Path -LiteralPath $stage) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}

foreach ($artifact in @($zipPath, $portableExePath, $checksumPath)) {
    if (-not (Test-Path -LiteralPath $artifact -PathType Leaf)) {
        throw "Artefato final nao foi criado: $artifact"
    }
}

Write-Host ""
Write-Host "Pacote final de $ReleaseVersion criado."
Write-Host "ZIP:      $zipPath"
Write-Host "EXE:      $portableExePath"
Write-Host "SHA-256:  $checksumPath"
