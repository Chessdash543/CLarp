using System.Text;
using System.Security.Cryptography;
using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Execution;
using CLarp.Compiler.Semantics;
using CLarp.Compiler.Text;

namespace CLarp.Studio;

public sealed class StudioWorkspace
{
    private static readonly UTF8Encoding Utf8WithoutBom =
        new(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: true);

    public string? CurrentFile { get; private set; }

    public StudioOperationResult CreateDocument(
        string path,
        out StudioEditorBuffer? document)
    {
        document = null;
        StudioOperationResult? pathError = ResolveDocumentPath(
            path,
            requireExisting: false,
            out string? fullPath);
        if (pathError is not null)
        {
            return pathError;
        }

        if (File.Exists(fullPath) || Directory.Exists(fullPath))
        {
            return Error(
                $"o caminho já existe: {fullPath}. "
                + "Use `open` para editar o arquivo existente.");
        }

        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is null || !Directory.Exists(directory))
        {
            return Error(
                $"a pasta de destino não existe: {directory}");
        }

        document = new StudioEditorBuffer(
            fullPath!,
            CreateStarterTemplate(fullPath!),
            isDirty: true);
        document.ExpectNewFile();
        CurrentFile = fullPath;
        return new StudioOperationResult(
            true,
            $"novo arquivo preparado: {fullPath}");
    }

    public StudioOperationResult OpenDocument(
        string path,
        out StudioEditorBuffer? document)
    {
        document = null;
        StudioOperationResult? pathError = ResolveDocumentPath(
            path,
            requireExisting: true,
            out string? fullPath);
        if (pathError is not null)
        {
            return pathError;
        }

        SourceText? source = TryLoadDocumentSource(
            fullPath!,
            out string fileHash,
            out StudioOperationResult? loadError);
        if (source is null)
        {
            return loadError!;
        }

        document = new StudioEditorBuffer(
            fullPath!,
            source.Content);
        document.RecordDiskSnapshot(fileHash);
        CurrentFile = fullPath;
        return new StudioOperationResult(
            true,
            $"arquivo aberto no editor: {fullPath}");
    }

    public StudioOperationResult SaveDocument(
        StudioEditorBuffer document)
    {
        ArgumentNullException.ThrowIfNull(document);

        string fullPath = document.FilePath;
        StudioOperationResult? pathError =
            ValidateSaveDestination(
                fullPath,
                allowExisting: true);
        if (pathError is not null)
        {
            return pathError;
        }

        StudioOperationResult? conflict =
            DetectExternalFileChange(document);
        if (conflict is not null)
        {
            return conflict;
        }

        bool overwrite =
            !document.HasDiskSnapshot
            || document.ExpectedFileExists;
        return WriteDocument(
            document,
            fullPath,
            overwrite,
            changeDocumentPath: false);
    }

    public StudioOperationResult? InspectDocumentDiskState(
        StudioEditorBuffer document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return DetectExternalFileChange(document);
    }

    public StudioOperationResult SaveDocumentAs(
        StudioEditorBuffer document,
        string path)
    {
        ArgumentNullException.ThrowIfNull(document);
        StudioOperationResult? pathError = ResolveDocumentPath(
            path,
            requireExisting: false,
            out string? fullPath);
        if (pathError is not null)
        {
            return pathError;
        }

        if (string.Equals(
                document.FilePath,
                fullPath,
                NativeHostSupport.PathComparison))
        {
            return SaveDocument(document);
        }

        pathError = ValidateSaveDestination(
            fullPath!,
            allowExisting: false);
        return pathError
            ?? WriteDocument(
                document,
                fullPath!,
                overwrite: false,
                changeDocumentPath: true);
    }

    private StudioOperationResult WriteDocument(
        StudioEditorBuffer document,
        string fullPath,
        bool overwrite,
        bool changeDocumentPath)
    {
        string directory = Path.GetDirectoryName(fullPath)!;
        string temporaryPath = Path.Combine(
            directory,
            "." + Path.GetFileName(fullPath)
                + "." + Guid.NewGuid().ToString("N")
                + ".tmp");
        try
        {
            byte[] bytes = Utf8WithoutBom.GetBytes(document.Text);
            using (var stream = new FileStream(
                       temporaryPath,
                       FileMode.CreateNew,
                       FileAccess.Write,
                       FileShare.None,
                       bufferSize: 4096,
                       FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            File.Move(
                temporaryPath,
                fullPath,
                overwrite);
            if (changeDocumentPath)
            {
                document.ChangeFilePath(fullPath);
            }

            document.RecordDiskSnapshot(
                Convert.ToHexString(SHA256.HashData(bytes)));
            document.MarkSaved();
            CurrentFile = fullPath;
            return new StudioOperationResult(
                true,
                $"arquivo salvo em UTF-8: {fullPath}");
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or EncoderFallbackException
            or ArgumentException
            or NotSupportedException
            or PathTooLongException
            or System.Security.SecurityException)
        {
            return Error(
                $"não foi possível salvar `{fullPath}`: "
                + exception.Message);
        }
        finally
        {
            try
            {
                if (File.Exists(temporaryPath))
                {
                    File.Delete(temporaryPath);
                }
            }
            catch (Exception exception) when (
                exception is IOException
                or UnauthorizedAccessException)
            {
                // A falha principal já foi preservada. Um temporário
                // adjacente nunca é seguido nem removido recursivamente.
            }
        }
    }

    private static StudioOperationResult? ValidateSaveDestination(
        string fullPath,
        bool allowExisting)
    {
        if (!string.Equals(
                Path.GetExtension(fullPath),
                ".clarp",
                StringComparison.OrdinalIgnoreCase))
        {
            return Error(
                "o arquivo precisa usar a extensão `.clarp`.");
        }

        string? directory = Path.GetDirectoryName(fullPath);
        if (directory is null || !Directory.Exists(directory))
        {
            return Error(
                $"a pasta de destino não existe: {directory}");
        }

        if (Directory.Exists(fullPath))
        {
            return Error(
                $"não foi possível salvar `{fullPath}`: "
                + "o caminho é uma pasta.");
        }

        if (!File.Exists(fullPath))
        {
            return null;
        }

        if (!allowExisting)
        {
            return Error(
                $"o arquivo de destino já existe: {fullPath}. "
                + "Escolha outro nome.");
        }

        try
        {
            var destination = new FileInfo(fullPath);
            return destination.LinkTarget is null
                ? null
                : Error(
                    "o editor recusou salvar sobre um link "
                    + $"simbólico: {fullPath}");
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return Error(
                $"não foi possível inspecionar `{fullPath}`: "
                + exception.Message);
        }
    }

    public StudioOperationResult CheckDocument(
        StudioEditorBuffer document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return Analyze(
            new SourceText(document.Text, document.FilePath));
    }

    public StudioOperationResult BuildDocument(
        StudioEditorBuffer document,
        string? outputPath = null)
    {
        StudioOperationResult saved = SaveDocument(document);
        return saved.Completed
            ? Build(outputPath)
            : saved;
    }

    public StudioOperationResult RunDocument(
        StudioEditorBuffer document,
        TimeSpan? timeout = null,
        bool inheritConsole = false)
    {
        StudioOperationResult saved = SaveDocument(document);
        return saved.Completed
            ? Run(timeout, inheritConsole)
            : saved;
    }

    public void CloseDocument()
    {
        CurrentFile = null;
    }

    public StudioOperationResult Open(string path)
    {
        StudioOperationResult? pathError = ResolveDocumentPath(
            path,
            requireExisting: true,
            out string? fullPath);
        if (pathError is not null)
        {
            return pathError;
        }

        CurrentFile = fullPath;
        return new StudioOperationResult(
            true,
            $"arquivo selecionado: {CurrentFile}");
    }

    public StudioOperationResult Check()
    {
        StudioOperationResult? selectionError =
            RequireCurrentFile();
        if (selectionError is not null)
        {
            return selectionError;
        }

        SourceText? source = TryLoadSource(
            CurrentFile!,
            out StudioOperationResult? error);
        return source is null
            ? error!
            : Analyze(source);
    }

    public StudioOperationResult Build(string? outputPath = null)
    {
        StudioOperationResult? selectionError =
            RequireCurrentFile();
        if (selectionError is not null)
        {
            return selectionError;
        }

        NativeBuildResult result = NativeBuildService.BuildFile(
            CurrentFile!,
            string.IsNullOrWhiteSpace(outputPath)
                ? null
                : RemoveOuterQuotes(outputPath.Trim()));
        if (!result.Success)
        {
            return FormatBuildFailure(result);
        }

        return new StudioOperationResult(
            true,
            "C Larp Build"
            + Environment.NewLine
            + "============"
            + Environment.NewLine
            + $"Entrada: {result.Source!.Path}"
            + Environment.NewLine
            + $"Saída:   {result.OutputPath}"
            + Environment.NewLine
            + $"Alvo:    {NativeHostSupport.ArtifactDescription}"
            + Environment.NewLine
            + $"Bytes:   {result.ImageSize}",
            ArtifactPath: result.OutputPath);
    }

    public StudioOperationResult Run(
        TimeSpan? timeout = null,
        bool inheritConsole = false)
    {
        StudioOperationResult? selectionError =
            RequireCurrentFile();
        if (selectionError is not null)
        {
            return selectionError;
        }

        NativeExecutionResult result =
            NativeExecutionService.RunFile(
                CurrentFile!,
                timeout,
                inheritConsole);
        StudioOperationResult operation;
        if (result.Failure
            == NativeExecutionFailure.UnsupportedHost)
        {
            operation = Error(
                "a execução nativa requer Windows x64 ou Linux x64.");
        }
        else if (result.Failure
                 == NativeExecutionFailure.BuildRejected)
        {
            operation = FormatBuildFailure(result.Build!);
        }
        else if (result.Failure
                 == NativeExecutionFailure.TemporaryStorage)
        {
            operation = Error(
                "não foi possível preparar a execução temporária: "
                + result.ErrorMessage);
        }
        else if (result.PolicyBlocked)
        {
            operation = Error(
                "a compilação terminou, mas a política de Integridade "
                + "de Código do Windows bloqueou o executável sem "
                + "assinatura. A proteção não foi desativada.");
        }
        else if (result.Failure
                 == NativeExecutionFailure.ProcessStart)
        {
            string nativeCode = result.NativeErrorCode is null
                ? ""
                : $" Código nativo: {result.NativeErrorCode}.";
            operation = Error(
                "o sistema operacional não iniciou o programa: "
                + result.ErrorMessage
                + nativeCode);
        }
        else if (result.Failure
                 == NativeExecutionFailure.Timeout)
        {
            operation = new StudioOperationResult(
                false,
                result.StandardOutput,
                AppendMessage(
                    result.StandardError,
                    result.ErrorMessage),
                IsProgramExecution: true);
        }
        else if (result.Failure
                 == NativeExecutionFailure.OutputLimit)
        {
            operation = new StudioOperationResult(
                false,
                result.StandardOutput,
                AppendMessage(
                    result.StandardError,
                    result.ErrorMessage),
                IsProgramExecution: true);
        }
        else if (result.Failure
                 == NativeExecutionFailure.StreamCapture)
        {
            operation = new StudioOperationResult(
                false,
                result.StandardOutput,
                AppendMessage(
                    result.StandardError,
                    result.ErrorMessage),
                IsProgramExecution: true,
                ProgramExitCode: result.ExitCode);
        }
        else
        {
            operation = new StudioOperationResult(
                true,
                result.StandardOutput,
                result.StandardError,
                IsProgramExecution: true,
                ProgramExitCode: result.ExitCode);
        }

        return result.CleanupWarning.Length == 0
            ? operation
            : operation with
            {
                StandardError = AppendMessage(
                    operation.StandardError,
                    "aviso de limpeza: " + result.CleanupWarning),
            };
    }

    private StudioOperationResult? RequireCurrentFile()
    {
        if (CurrentFile is null)
        {
            return Error(
                "nenhum arquivo selecionado. Use `new`, `open` "
                + "ou Ctrl+N/Ctrl+O.");
        }

        if (!File.Exists(CurrentFile))
        {
            return Error(
                $"o arquivo selecionado não existe: {CurrentFile}. "
                + "Salve o documento antes de compilar.");
        }

        return null;
    }

    private static StudioOperationResult Analyze(SourceText source)
    {
        SemanticAnalysisResult result =
            SemanticAnalyzer.Analyze(source);
        return new StudioOperationResult(
            result.Success,
            SemanticFormatter.Format(result),
            result.Success
                ? ""
                : DiagnosticFormatter.FormatAll(result.Diagnostics));
    }

    private static SourceText? TryLoadSource(
        string path,
        out StudioOperationResult? error)
    {
        try
        {
            error = null;
            return SourceText.Load(path);
        }
        catch (DecoderFallbackException)
        {
            error = Error(
                $"o arquivo `{path}` não contém UTF-8 válido.");
            return null;
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            error = Error(
                $"não foi possível ler `{path}`: "
                + exception.Message);
            return null;
        }
    }

    private static SourceText? TryLoadDocumentSource(
        string path,
        out string fileHash,
        out StudioOperationResult? error)
    {
        fileHash = "";
        try
        {
            byte[] bytes = File.ReadAllBytes(path);
            int offset =
                bytes.Length >= 3
                && bytes[0] == 0xEF
                && bytes[1] == 0xBB
                && bytes[2] == 0xBF
                    ? 3
                    : 0;
            string content = Utf8WithoutBom.GetString(
                bytes,
                offset,
                bytes.Length - offset);
            fileHash = Convert.ToHexString(
                SHA256.HashData(bytes));
            error = null;
            return new SourceText(content, path);
        }
        catch (DecoderFallbackException)
        {
            error = Error(
                $"o arquivo `{path}` não contém UTF-8 válido.");
            return null;
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            error = Error(
                $"não foi possível ler `{path}`: "
                + exception.Message);
            return null;
        }
    }

    private static StudioOperationResult? DetectExternalFileChange(
        StudioEditorBuffer document)
    {
        if (!document.HasDiskSnapshot)
        {
            return null;
        }

        bool exists = File.Exists(document.FilePath);
        if (!document.ExpectedFileExists)
        {
            return exists
                ? Error(
                    "o arquivo foi criado fora do editor desde `new`: "
                    + $"{document.FilePath}. "
                    + "Use outro nome ou abra a versão existente.")
                : null;
        }

        if (!exists)
        {
            return Error(
                "o arquivo foi removido fora do editor: "
                + $"{document.FilePath}. "
                + "Use `new` para recriá-lo conscientemente.");
        }

        try
        {
            string currentHash = Convert.ToHexString(
                SHA256.HashData(
                    File.ReadAllBytes(document.FilePath)));
            return string.Equals(
                    currentHash,
                    document.ExpectedFileHash,
                    StringComparison.Ordinal)
                ? null
                : Error(
                    "o arquivo foi alterado fora do editor: "
                    + $"{document.FilePath}. "
                    + "O salvamento foi cancelado para não perder dados.");
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return Error(
                $"não foi possível confirmar o estado de `{document.FilePath}`: "
                + exception.Message);
        }
    }

    private static StudioOperationResult? ResolveDocumentPath(
        string path,
        bool requireExisting,
        out string? fullPath)
    {
        fullPath = null;
        string cleanedPath = RemoveOuterQuotes((path ?? "").Trim());
        if (cleanedPath.Length == 0)
        {
            return Error(
                "informe um arquivo `.clarp`.");
        }

        try
        {
            fullPath = Path.GetFullPath(cleanedPath);
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or NotSupportedException
            or PathTooLongException)
        {
            return Error(
                "caminho de arquivo inválido: " + exception.Message);
        }

        if (!string.Equals(
                Path.GetExtension(fullPath),
                ".clarp",
                StringComparison.OrdinalIgnoreCase))
        {
            return Error(
                "o arquivo precisa usar a extensão `.clarp`.");
        }

        if (requireExisting && !File.Exists(fullPath))
        {
            return Error($"arquivo não encontrado: {fullPath}");
        }

        return null;
    }

    private static StudioOperationResult FormatBuildFailure(
        NativeBuildResult result)
    {
        if (result.Failure == NativeBuildFailure.FrontendRejected)
        {
            return new StudioOperationResult(
                false,
                "Executável não gerado.",
                DiagnosticFormatter.FormatAll(
                    result.Compilation!.IrResult.SemanticResult
                        .Diagnostics));
        }

        if (result.Failure == NativeBuildFailure.BackendRejected)
        {
            return new StudioOperationResult(
                false,
                "Executável não gerado.",
                string.Join(
                    Environment.NewLine,
                    result.Compilation!.Diagnostics));
        }

        string message = result.Failure switch
        {
            NativeBuildFailure.SourceEncoding =>
                $"o arquivo `{result.InputPath}` não contém UTF-8 válido.",
            NativeBuildFailure.SourceRead
                or NativeBuildFailure.InvalidInputPath =>
                $"não foi possível ler `{result.InputPath}`: "
                    + result.ErrorMessage,
            NativeBuildFailure.OutputWrite =>
                $"não foi possível escrever `{result.OutputPath}`: "
                    + result.ErrorMessage,
            _ => result.ErrorMessage,
        };
        return Error(message);
    }

    private static StudioOperationResult Error(string message) =>
        new(false, StandardError: message);

    private static string RemoveOuterQuotes(string value)
    {
        if (value.Length >= 2
            && value[0] == '"'
            && value[^1] == '"')
        {
            return value[1..^1];
        }

        return value;
    }

    private static string AppendMessage(
        string current,
        string message)
    {
        if (message.Length == 0)
        {
            return current;
        }

        string separator =
            current.Length == 0 || current.EndsWith('\n')
                ? ""
                : Environment.NewLine;
        return current + separator + message;
    }

    private static string CreateStarterTemplate(string path)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        var identifier = new StringBuilder(
            capacity: name.Length + 9);
        identifier.Append("programa_");
        foreach (char character in name)
        {
            identifier.Append(
                character is >= 'A' and <= 'Z'
                    or >= 'a' and <= 'z'
                    or >= '0' and <= '9'
                    or '_'
                    ? character
                    : '_');
        }

        return "namespace " + identifier + ";\n"
            + "\n"
            + "use<std.io> as io;\n"
            + "\n"
            + "bi0 main() {\n"
            + "    io::write_line(\"Olá, C Larp!\");\n"
            + "    finish to 0;\n"
            + "}\n";
    }
}
