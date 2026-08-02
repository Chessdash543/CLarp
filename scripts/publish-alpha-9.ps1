[CmdletBinding()]
param(
    [string]$OutputDirectory =
        "artifacts\alpha-9\windows-x64-self-contained",
    [string]$RuntimeIdentifier = "win-x64",
    [string]$NuGetSource = "https://api.nuget.org/v3/index.json",
    [ValidatePattern('^\d+\.\d+\.\d+-alpha\.\d+$')]
    [string]$ReleaseVersion = "0.1.0-alpha.9",
    [ValidatePattern('^alpha-[0-9]+$')]
    [string]$ReleaseTag = "alpha-9"
)

$ErrorActionPreference = "Stop"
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
        "$ReleaseVersion. A publicacao foi interrompida antes de apagar " +
        "qualquer artefato.")
}
$releaseRoot = [IO.Path]::GetFullPath(
    (Join-Path $projectRoot "artifacts\$ReleaseTag"))
$resolvedOutput = if ([IO.Path]::IsPathRooted($OutputDirectory)) {
    [IO.Path]::GetFullPath($OutputDirectory)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $OutputDirectory))
}
$localAppData = Join-Path $projectRoot ".appdata"
$localPackages = Join-Path $projectRoot ".packages"
$projectPath = Join-Path `
    $projectRoot `
    "src\CLarp.Cli\CLarp.Cli.csproj"
$nugetConfig = Join-Path $projectRoot "NuGet.Config"
$previousAppData = $env:APPDATA
$previousNugetPackages = $env:NUGET_PACKAGES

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

    [pscustomobject]@{
        Machine = [BitConverter]::ToUInt16(
            $bytes,
            $peOffset + 4)
        OptionalMagic = [BitConverter]::ToUInt16(
            $bytes,
            $peOffset + 24)
        Length = $bytes.Length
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
        [int]$TimeoutMilliseconds = 30000
    )

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $FileName
    $startInfo.Arguments = (
        $Arguments |
            ForEach-Object { Quote-ProcessArgument $_ }
    ) -join " "
    $startInfo.WorkingDirectory = $resolvedOutput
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
        if (-not $process.WaitForExit($TimeoutMilliseconds)) {
            try {
                $process.Kill()
            }
            catch {
            }

            throw "Processo excedeu $TimeoutMilliseconds ms: $FileName"
        }

        $stdoutTask.Wait()
        $stderrTask.Wait()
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

Assert-DescendantPath `
    -Path $resolvedOutput `
    -Root $releaseRoot `
    -Description "Output de publish"

if ($RuntimeIdentifier -cne "win-x64") {
    throw "A release $ReleaseVersion suporta somente o RID win-x64."
}

foreach ($requiredFile in @($projectPath, $nugetConfig)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Arquivo obrigatorio nao encontrado: $requiredFile"
    }
}

if (Test-Path -LiteralPath $resolvedOutput) {
    Remove-Item -LiteralPath $resolvedOutput -Recurse -Force
}

New-Item -ItemType Directory -Path $releaseRoot -Force | Out-Null

Push-Location $projectRoot
try {
    $env:APPDATA = $localAppData
    $env:NUGET_PACKAGES = $localPackages

    dotnet restore $projectPath `
        --runtime $RuntimeIdentifier `
        --configfile $nugetConfig `
        --source $NuGetSource `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Restore win-x64 falhou com codigo $LASTEXITCODE."
    }

    dotnet publish $projectPath `
        -c Release `
        -r $RuntimeIdentifier `
        --self-contained true `
        --no-restore `
        -p:UseAppHost=true `
        -p:PublishSingleFile=true `
        -p:IncludeNativeLibrariesForSelfExtract=true `
        -p:EnableCompressionInSingleFile=true `
        -p:PublishTrimmed=false `
        -p:DebugType=None `
        -p:DebugSymbols=false `
        -o $resolvedOutput `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw "Publish self-contained falhou com codigo $LASTEXITCODE."
    }
}
finally {
    $env:APPDATA = $previousAppData
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
}

$compilerPath = Join-Path $resolvedOutput "clarp.exe"
if (-not (Test-Path -LiteralPath $compilerPath -PathType Leaf)) {
    throw "Publish nao produziu clarp.exe."
}

$publishedFiles = @(
    Get-ChildItem -LiteralPath $resolvedOutput -File
)
if ($publishedFiles.Count -ne 1 `
    -or $publishedFiles[0].Name -cne "clarp.exe") {
    $publishedNames = (
        $publishedFiles |
            ForEach-Object { $_.Name }
    ) -join ", "
    throw "Publish nao e single-file exato. Arquivos: $publishedNames"
}

$unexpectedDirectories = @(
    Get-ChildItem -LiteralPath $resolvedOutput -Directory
)
if ($unexpectedDirectories.Count -gt 0) {
    $directoryNames = (
        $unexpectedDirectories |
            ForEach-Object { $_.Name }
    ) -join ", "
    throw "Publish deixou diretorios inesperados: $directoryNames"
}

$pe = Get-PeInformation $compilerPath
if ($pe.Machine -ne 0x8664 `
    -or $pe.OptionalMagic -ne 0x020B) {
    throw "clarp.exe publicado nao e PE32+ AMD64."
}

$version = Invoke-CapturedProcess $compilerPath @("--version")
if ($version.ExitCode -ne 0 `
    -or $version.Stdout.TrimEnd([char[]]"`r`n") -cne
        $expectedVersionLine `
    -or $version.Stderr -cne "") {
    throw "Versao publicada divergiu de $ReleaseVersion."
}

$help = Invoke-CapturedProcess $compilerPath @("--help")
foreach ($expectedCommand in @(
        "clarp check <arquivo>",
        "clarp build <arq> [-o saida.exe]",
        "clarp run <arquivo>",
        "clarp corpus validate",
        "clarp doctor")) {
    if ($help.ExitCode -ne 0 `
        -or -not $help.Stdout.Contains($expectedCommand)) {
        throw "Ajuda publicada nao contem: $expectedCommand"
    }
}

$compiler = Get-Item -LiteralPath $compilerPath
$compilerHash = (
    Get-FileHash -LiteralPath $compilerPath -Algorithm SHA256
).Hash
Write-Host ""
Write-Host "Publish portatil de $ReleaseVersion concluido."
Write-Host "Arquivo: $($compiler.FullName)"
Write-Host "Bytes:   $($compiler.Length)"
Write-Host "SHA-256: $compilerHash"
