[CmdletBinding()]
param(
    [ValidateSet("linux-x64", "linux-musl-x64")]
    [string]$RuntimeIdentifier = "linux-x64",
    [string]$OutputDirectory = "",
    [string]$NuGetSource =
        "https://api.nuget.org/v3/index.json",
    [ValidatePattern('^\d+\.\d+\.\d+-alpha\.\d+$')]
    [string]$ReleaseVersion = "0.1.0-alpha.9",
    [ValidatePattern('^alpha-[0-9]+$')]
    [string]$ReleaseTag = "alpha-9"
)

$ErrorActionPreference = "Stop"
$expectedVersionLine =
    "C Larp Compiler $ReleaseVersion (linux-x64)"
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
    (Join-Path $projectRoot "artifacts/$ReleaseTag"))
$attestationPath = Join-Path `
    $releaseRoot `
    "$RuntimeIdentifier-publish.json"
$defaultOutput =
    "artifacts/$ReleaseTag/$RuntimeIdentifier-self-contained"
$selectedOutput = if ([string]::IsNullOrWhiteSpace(
        $OutputDirectory)) {
    $defaultOutput
}
else {
    $OutputDirectory
}
$resolvedOutput = if ([IO.Path]::IsPathRooted($selectedOutput)) {
    [IO.Path]::GetFullPath($selectedOutput)
}
else {
    [IO.Path]::GetFullPath(
        (Join-Path $projectRoot $selectedOutput))
}
$projectPath = Join-Path `
    $projectRoot `
    "src/CLarp.Cli/CLarp.Cli.csproj"
$nugetConfig = Join-Path $projectRoot "NuGet.Config"
$localPackages = Join-Path $projectRoot ".packages"
$previousNugetPackages = $env:NUGET_PACKAGES
$utf8 = [Text.UTF8Encoding]::new($false)
$isWindowsHost =
    [IO.Path]::DirectorySeparatorChar -eq [char]'\'
$isLinuxHost =
    -not $isWindowsHost `
    -and [Environment]::OSVersion.Platform -eq
        [PlatformID]::Unix
$hasMuslLoader =
    Test-Path -LiteralPath "/lib/ld-musl-x86_64.so.1" `
    -PathType Leaf
$hasGlibcLoader =
    (Test-Path -LiteralPath "/lib64/ld-linux-x86-64.so.2" `
        -PathType Leaf) `
    -or (Test-Path -LiteralPath "/lib/ld-linux-x86-64.so.2" `
        -PathType Leaf) `
    -or (Test-Path -LiteralPath "/usr/lib/ld-linux-x86-64.so.2" `
        -PathType Leaf) `
    -or (Test-Path -LiteralPath `
        "/lib/x86_64-linux-gnu/ld-linux-x86-64.so.2" `
        -PathType Leaf)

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
    $comparison = if ($isWindowsHost) {
        [StringComparison]::OrdinalIgnoreCase
    }
    else {
        [StringComparison]::Ordinal
    }
    if (-not $resolvedPath.StartsWith(
            $rootPrefix,
            $comparison)) {
        throw "$Description fora de artifacts/$ReleaseTag`: $resolvedPath"
    }
}

function Assert-LinuxElf64Amd64 {
    param([string]$Path)

    $bytes = [IO.File]::ReadAllBytes($Path)
    if ($bytes.Length -lt 20 `
        -or $bytes[0] -ne 0x7F `
        -or $bytes[1] -ne [byte][char]'E' `
        -or $bytes[2] -ne [byte][char]'L' `
        -or $bytes[3] -ne [byte][char]'F') {
        throw "Apphost sem assinatura ELF: $Path"
    }
    if ($bytes[4] -ne 2 -or $bytes[5] -ne 1) {
        throw "Apphost nao e ELF64 little-endian: $Path"
    }

    $machine = [BitConverter]::ToUInt16($bytes, 18)
    if ($machine -ne 0x003E) {
        throw "Apphost ELF nao usa a arquitetura AMD64: $Path"
    }
}

function Invoke-CapturedProcess {
    param(
        [string]$FileName,
        [string[]]$Arguments = @(),
        [int]$TimeoutMilliseconds = 30000
    )

    $startInfo = [Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $FileName
    $startInfo.WorkingDirectory = $resolvedOutput
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.CreateNoWindow = $true
    $startInfo.StandardOutputEncoding = [Text.Encoding]::UTF8
    $startInfo.StandardErrorEncoding = [Text.Encoding]::UTF8
    $startInfo.Arguments = $Arguments -join " "

    $process = [Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        [void]$process.Start()
        $process.StandardInput.Close()
        $stdoutTask = $process.StandardOutput.ReadToEndAsync()
        $stderrTask = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit($TimeoutMilliseconds)) {
            try {
                $process.Kill($true)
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

foreach ($requiredFile in @($projectPath, $nugetConfig)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Arquivo obrigatorio nao encontrado: $requiredFile"
    }
}

if (Test-Path -LiteralPath $attestationPath) {
    Remove-Item -LiteralPath $attestationPath -Force
}
if (Test-Path -LiteralPath $resolvedOutput) {
    Remove-Item -LiteralPath $resolvedOutput -Recurse -Force
}
New-Item -ItemType Directory -Path $releaseRoot -Force |
    Out-Null

Push-Location $projectRoot
try {
    $env:NUGET_PACKAGES = $localPackages

    dotnet restore $projectPath `
        --runtime $RuntimeIdentifier `
        --configfile $nugetConfig `
        --source $NuGetSource `
        --nologo
    if ($LASTEXITCODE -ne 0) {
        throw (
            "Restore $RuntimeIdentifier falhou com codigo " +
            "$LASTEXITCODE."
        )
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
        throw (
            "Publish $RuntimeIdentifier falhou com codigo " +
            "$LASTEXITCODE."
        )
    }
}
finally {
    $env:NUGET_PACKAGES = $previousNugetPackages
    Pop-Location
}

$compilerPath = Join-Path $resolvedOutput "clarp"
if (-not (Test-Path -LiteralPath $compilerPath -PathType Leaf)) {
    throw "Publish nao produziu o executavel `clarp`."
}

$publishedFiles = @(
    Get-ChildItem -LiteralPath $resolvedOutput -File
)
if ($publishedFiles.Count -ne 1 `
    -or $publishedFiles[0].Name -cne "clarp") {
    $publishedNames = (
        $publishedFiles |
            ForEach-Object { $_.Name }
    ) -join ", "
    throw "Publish nao e single-file exato. Arquivos: $publishedNames"
}
if (@(Get-ChildItem -LiteralPath $resolvedOutput -Directory).Count -gt 0) {
    throw "Publish deixou diretorios inesperados."
}

Assert-LinuxElf64Amd64 $compilerPath

$canExecute =
    $isLinuxHost `
    -and (
        ($RuntimeIdentifier -ceq "linux-x64" `
            -and $hasGlibcLoader) `
        -or ($RuntimeIdentifier -ceq "linux-musl-x64" `
            -and $hasMuslLoader)
    )
if ($canExecute) {
    & /bin/chmod "755" "--" $compilerPath
    if ($LASTEXITCODE -ne 0) {
        throw "Nao foi possivel marcar `clarp` como executavel."
    }

    $version = Invoke-CapturedProcess $compilerPath @("--version")
    if ($version.ExitCode -ne 0 `
        -or $version.Stdout.TrimEnd([char[]]"`r`n") -cne
            $expectedVersionLine `
        -or $version.Stderr -cne "") {
        throw "Versao publicada divergiu de $ReleaseVersion linux-x64."
    }
}
else {
    Write-Host (
        "Execucao omitida: o ELF foi validado estruturalmente, " +
        "mas o carregador de $RuntimeIdentifier nao esta neste host."
    )
}

$compiler = Get-Item -LiteralPath $compilerPath
$compilerHash = (
    Get-FileHash -LiteralPath $compilerPath -Algorithm SHA256
).Hash
$attestation = [ordered]@{
    schemaVersion = 1
    product = "C Larp Compiler"
    compilerVersion = $ReleaseVersion
    runtimeIdentifier = $RuntimeIdentifier
    compilerSha256 = $compilerHash
    compilerBytes = $compiler.Length
}
[IO.File]::WriteAllText(
    $attestationPath,
    ($attestation | ConvertTo-Json) + "`n",
    $utf8)
Write-Host ""
Write-Host "Publish portatil $RuntimeIdentifier concluido."
Write-Host "Arquivo: $($compiler.FullName)"
Write-Host "Bytes:   $($compiler.Length)"
Write-Host "SHA-256: $compilerHash"
Write-Host "Atestado: $attestationPath"
