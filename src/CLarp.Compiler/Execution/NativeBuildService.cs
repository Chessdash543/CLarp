using System.Text;
using CLarp.Compiler.Backend;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Execution;

public static class NativeBuildService
{
    public static NativeBuildResult BuildFile(
        string inputPath,
        string? requestedOutputPath = null)
    {
        NativeTarget target = NativeHostSupport.CurrentTarget;
        string resolvedInput;
        try
        {
            resolvedInput = Path.GetFullPath(inputPath);
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or NotSupportedException
            or PathTooLongException)
        {
            return new NativeBuildResult(
                NativeBuildFailure.InvalidInputPath,
                inputPath ?? "",
                "",
                ErrorMessage: exception.Message);
        }

        if (!string.Equals(
                Path.GetExtension(resolvedInput),
                ".clarp",
                StringComparison.OrdinalIgnoreCase))
        {
            return new NativeBuildResult(
                NativeBuildFailure.InvalidInputExtension,
                resolvedInput,
                "",
                ErrorMessage:
                    "a entrada precisa usar a extensão `.clarp`.");
        }

        string outputPath;
        try
        {
            outputPath = requestedOutputPath is null
                ? NativeHostSupport.GetDefaultOutputPath(resolvedInput)
                : Path.GetFullPath(requestedOutputPath);
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or NotSupportedException
            or PathTooLongException)
        {
            return new NativeBuildResult(
                NativeBuildFailure.InvalidOutputPath,
                resolvedInput,
                requestedOutputPath ?? "",
                ErrorMessage: exception.Message);
        }

        if (string.Equals(
                resolvedInput,
                outputPath,
                NativeHostSupport.PathComparison))
        {
            return new NativeBuildResult(
                NativeBuildFailure.InputOutputCollision,
                resolvedInput,
                outputPath,
                ErrorMessage:
                    "a saída não pode sobrescrever o arquivo-fonte.");
        }

        if (!HasValidOutputName(outputPath, target))
        {
            return new NativeBuildResult(
                NativeBuildFailure.InvalidOutputExtension,
                resolvedInput,
                outputPath,
                ErrorMessage: DescribeOutputNameRequirement(target));
        }

        FileStream sourceHandle;
        try
        {
            var inputInfo = new FileInfo(resolvedInput);
            if (inputInfo.LinkTarget is not null)
            {
                return new NativeBuildResult(
                    NativeBuildFailure.InputSymbolicLink,
                    resolvedInput,
                    outputPath,
                    ErrorMessage:
                        "a fonte não pode ser um link simbólico.");
            }

            sourceHandle = new FileStream(
                resolvedInput,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return new NativeBuildResult(
                NativeBuildFailure.SourceRead,
                resolvedInput,
                outputPath,
                ErrorMessage: exception.Message);
        }

        // Manter um handle sem FileShare.Delete impede que a gravação
        // atômica substitua a fonte por meio de um alias ou hard link.
        using FileStream protectedSource = sourceHandle;

        SourceText source;
        try
        {
            source = SourceText.Load(resolvedInput);
        }
        catch (DecoderFallbackException exception)
        {
            return new NativeBuildResult(
                NativeBuildFailure.SourceEncoding,
                resolvedInput,
                outputPath,
                ErrorMessage: exception.Message);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return new NativeBuildResult(
                NativeBuildFailure.SourceRead,
                resolvedInput,
                outputPath,
                ErrorMessage: exception.Message);
        }

        NativeCompilationResult compilation =
            CompileForTarget(source, target);
        if (!compilation.IrResult.SemanticResult.Success)
        {
            return new NativeBuildResult(
                NativeBuildFailure.FrontendRejected,
                resolvedInput,
                outputPath,
                source,
                compilation);
        }

        if (!compilation.Success || compilation.Image is null)
        {
            return new NativeBuildResult(
                NativeBuildFailure.BackendRejected,
                resolvedInput,
                outputPath,
                source,
                compilation);
        }

        string? outputDirectory = Path.GetDirectoryName(outputPath);
        if (string.IsNullOrEmpty(outputDirectory)
            || !Directory.Exists(outputDirectory))
        {
            return new NativeBuildResult(
                NativeBuildFailure.OutputDirectoryMissing,
                resolvedInput,
                outputPath,
                source,
                compilation,
                $"diretório de saída não existe: `{outputDirectory}`.");
        }

        string writeOutputPath = outputPath;
        if (target == NativeTarget.LinuxX64)
        {
            try
            {
                string physicalInputPath =
                    ResolvePathThroughDirectoryLinks(resolvedInput);
                writeOutputPath =
                    ResolvePathThroughDirectoryLinks(outputPath);
                if (string.Equals(
                        physicalInputPath,
                        writeOutputPath,
                        StringComparison.Ordinal))
                {
                    return new NativeBuildResult(
                        NativeBuildFailure.InputOutputCollision,
                        resolvedInput,
                        outputPath,
                        source,
                        compilation,
                        "a saída não pode sobrescrever o arquivo-fonte.");
                }
            }
            catch (Exception exception) when (
                exception is IOException
                or UnauthorizedAccessException
                or ArgumentException
                or NotSupportedException)
            {
                return new NativeBuildResult(
                    NativeBuildFailure.InvalidOutputPath,
                    resolvedInput,
                    outputPath,
                    source,
                    compilation,
                    "não foi possível validar o caminho físico da saída: "
                    + exception.Message);
            }
        }

        string temporaryPath =
            writeOutputPath + $".tmp-{Guid.NewGuid():N}";
        try
        {
            File.WriteAllBytes(temporaryPath, compilation.Image);
            if (target == NativeTarget.LinuxX64
                && OperatingSystem.IsLinux())
            {
                File.SetUnixFileMode(
                    temporaryPath,
                    UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead
                    | UnixFileMode.OtherExecute);
            }

            File.Move(
                temporaryPath,
                writeOutputPath,
                overwrite: true);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return new NativeBuildResult(
                NativeBuildFailure.OutputWrite,
                resolvedInput,
                outputPath,
                source,
                compilation,
                exception.Message);
        }
        finally
        {
            TryDeleteTemporaryFile(temporaryPath);
        }

        return new NativeBuildResult(
            NativeBuildFailure.None,
            resolvedInput,
            outputPath,
            source,
            compilation);
    }

    internal static string ResolvePathThroughDirectoryLinks(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory))
        {
            return fullPath;
        }

        string root = Path.GetPathRoot(directory)
            ?? throw new IOException(
                $"o caminho `{path}` não possui uma raiz válida.");
        string current = root;
        string relativeDirectory = directory[root.Length..];
        string[] components = relativeDirectory.Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
            StringSplitOptions.RemoveEmptyEntries);

        foreach (string component in components)
        {
            current = Path.Combine(current, component);
            var directoryInfo = new DirectoryInfo(current);
            if (directoryInfo.LinkTarget is null)
            {
                continue;
            }

            FileSystemInfo resolvedTarget =
                directoryInfo.ResolveLinkTarget(returnFinalTarget: true)
                ?? throw new IOException(
                    $"não foi possível resolver o diretório `{current}`.");
            current = Path.GetFullPath(resolvedTarget.FullName);
        }

        return Path.Combine(current, Path.GetFileName(fullPath));
    }

    private static bool HasValidOutputName(
        string outputPath,
        NativeTarget target) =>
        target switch
        {
            NativeTarget.WindowsX64 =>
                string.Equals(
                    Path.GetExtension(outputPath),
                    ".exe",
                    StringComparison.OrdinalIgnoreCase),
            NativeTarget.LinuxX64 => true,
            _ => true,
        };

    private static string DescribeOutputNameRequirement(
        NativeTarget target) =>
        target switch
        {
            NativeTarget.WindowsX64 =>
                "a saída nativa precisa usar a extensão `.exe`.",
            NativeTarget.LinuxX64 =>
                "o nome de saída Linux não pôde ser aceito.",
            _ =>
                "não existe formato de saída para este host.",
        };

    private static NativeCompilationResult CompileForTarget(
        SourceText source,
        NativeTarget target) =>
        target switch
        {
            NativeTarget.WindowsX64 =>
                WindowsX64Backend.Compile(source),
            NativeTarget.LinuxX64 =>
                LinuxX64Backend.Compile(source),
            _ => CreateUnsupportedHostResult(source),
        };

    private static NativeCompilationResult CreateUnsupportedHostResult(
        SourceText source)
    {
        TypedIrResult irResult = TypedIrLowerer.Lower(source);
        IReadOnlyList<NativeBackendDiagnostic> diagnostics =
            irResult.SemanticResult.Success
                ? [
                    new NativeBackendDiagnostic(
                        "B0001",
                        "o host atual não possui backend nativo; "
                        + "use Windows x64 ou Linux x64."),
                ]
                : [];
        return new NativeCompilationResult(
            irResult,
            image: null,
            diagnostics);
    }

    private static void TryDeleteTemporaryFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException)
        {
            // A falha original de escrita tem prioridade. O temporário usa
            // nome único e nunca é tratado como artefato concluído.
        }
    }
}
