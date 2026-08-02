using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace CLarp.Compiler.Execution;

public static class NativeExecutionService
{
    public static readonly TimeSpan DefaultTimeout =
        TimeSpan.FromSeconds(30);

    public const int MaximumCapturedCharacters = 4 * 1024 * 1024;

    private const int CaptureDrainMilliseconds = 2000;

    private const int CaptureCancelMilliseconds = 1000;

    public static NativeExecutionResult RunFile(
        string inputPath,
        TimeSpan? timeout = null,
        bool inheritConsole = false)
    {
        TimeSpan? effectiveTimeout = timeout
            ?? (inheritConsole ? null : DefaultTimeout);
        if (effectiveTimeout is { } selectedTimeout
            && (selectedTimeout <= TimeSpan.Zero
                || selectedTimeout.TotalMilliseconds > int.MaxValue))
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.TemporaryStorage,
                ErrorMessage:
                    "o tempo limite precisa estar entre 1 ms "
                    + $"e {int.MaxValue} ms.");
        }

        if (!NativeHostSupport.IsSupported)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.UnsupportedHost,
                ErrorMessage:
                    "a execução nativa requer Windows x64 "
                    + "ou Linux x64.");
        }

        string temporaryDirectory;
        try
        {
            temporaryDirectory =
                Directory.CreateTempSubdirectory("clarp-run-").FullName;
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.TemporaryStorage,
                ErrorMessage: exception.Message);
        }

        NativeExecutionResult result = new(
            NativeExecutionFailure.TemporaryStorage,
            ErrorMessage: "a execução não foi iniciada.",
            TemporaryDirectory: temporaryDirectory);
        string cleanupWarning = "";
        try
        {
            string executablePath = Path.Combine(
                temporaryDirectory,
                NativeHostSupport.DefaultExecutableFileName);
            NativeBuildResult build =
                NativeBuildService.BuildFile(inputPath, executablePath);
            result = !build.Success
                ? new NativeExecutionResult(
                    NativeExecutionFailure.BuildRejected,
                    build,
                    TemporaryDirectory: temporaryDirectory)
                : ExecuteProcess(
                    build,
                    effectiveTimeout ?? DefaultTimeout,
                    temporaryDirectory,
                    inheritConsole,
                    timeoutWasExplicit: timeout is not null);
        }
        finally
        {
            cleanupWarning =
                TryDeleteTemporaryDirectory(temporaryDirectory);
        }

        return result with { CleanupWarning = cleanupWarning };
    }

    private static NativeExecutionResult ExecuteProcess(
        NativeBuildResult build,
        TimeSpan timeout,
        string temporaryDirectory,
        bool inheritConsole,
        bool timeoutWasExplicit)
    {
        string? workingDirectory =
            Path.GetDirectoryName(build.InputPath);
        var startInfo = new ProcessStartInfo
        {
            FileName = build.OutputPath,
            WorkingDirectory = string.IsNullOrEmpty(workingDirectory)
                ? Environment.CurrentDirectory
                : workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = !inheritConsole,
            RedirectStandardOutput = !inheritConsole,
            RedirectStandardError = !inheritConsole,
        };
        if (!inheritConsole)
        {
            startInfo.StandardOutputEncoding = Encoding.UTF8;
            startInfo.StandardErrorEncoding = Encoding.UTF8;
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return new NativeExecutionResult(
                    NativeExecutionFailure.ProcessStart,
                    build,
                    ErrorMessage:
                        "o sistema operacional não iniciou "
                        + "o processo nativo.",
                    TemporaryDirectory: temporaryDirectory);
            }
        }
        catch (Win32Exception exception)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.ProcessStart,
                build,
                ErrorMessage: exception.Message,
                NativeErrorCode: exception.NativeErrorCode,
                TemporaryDirectory: temporaryDirectory);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException
            or IOException
            or UnauthorizedAccessException)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.ProcessStart,
                build,
                ErrorMessage: exception.Message,
                TemporaryDirectory: temporaryDirectory);
        }

        if (inheritConsole)
        {
            return WaitForInteractiveProcess(
                process,
                build,
                timeoutWasExplicit ? timeout : null,
                temporaryDirectory);
        }

        using var captureCancellation =
            new CancellationTokenSource();
        Task<StreamCapture> outputTask = CaptureStream(
            process.StandardOutput,
            captureCancellation.Token);
        Task<StreamCapture> errorTask = CaptureStream(
            process.StandardError,
            captureCancellation.Token);
        var timer = Stopwatch.StartNew();
        bool timedOut = false;
        bool outputLimitExceeded = false;
        while (!process.WaitForExit(20))
        {
            if (CaptureLimitExceeded(outputTask)
                || CaptureLimitExceeded(errorTask))
            {
                outputLimitExceeded = true;
                bool terminated = TryKill(process);
                if (!terminated)
                {
                    return CreateUnterminatedResult(
                        NativeExecutionFailure.OutputLimit,
                        build,
                        outputTask,
                        errorTask,
                        "o programa excedeu o limite de saída, "
                        + "mas o sistema operacional não confirmou "
                        + "seu encerramento.",
                        temporaryDirectory);
                }

                break;
            }

            if (timer.Elapsed >= timeout)
            {
                timedOut = true;
                bool terminated = TryKill(process);
                if (!terminated)
                {
                    return CreateUnterminatedResult(
                        NativeExecutionFailure.Timeout,
                        build,
                        outputTask,
                        errorTask,
                        "o programa excedeu o timeout, mas o sistema "
                        + "operacional não confirmou seu encerramento.",
                        temporaryDirectory);
                }

                break;
            }
        }

        CapturePair captures = FinishCaptures(
            process,
            outputTask,
            errorTask,
            captureCancellation);
        StreamCapture output = captures.Output;
        StreamCapture error = captures.Error;
        outputLimitExceeded |=
            output.LimitExceeded || error.LimitExceeded;

        string captureError = DescribeCaptureFailure(captures);
        if (captureError.Length > 0
            && !timedOut
            && !outputLimitExceeded)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.StreamCapture,
                build,
                process.HasExited ? process.ExitCode : null,
                output.Text,
                error.Text,
                captureError,
                TemporaryDirectory: temporaryDirectory);
        }

        if (outputLimitExceeded)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.OutputLimit,
                build,
                StandardOutput: output.Text,
                StandardError: error.Text,
                ErrorMessage:
                    "o programa excedeu o limite de "
                    + $"{MaximumCapturedCharacters} caracteres "
                    + "em stdout ou stderr."
                    + AppendCaptureFailure(captureError),
                TemporaryDirectory: temporaryDirectory);
        }

        if (timedOut)
        {
            return new NativeExecutionResult(
                NativeExecutionFailure.Timeout,
                build,
                StandardOutput: output.Text,
                StandardError: error.Text,
                ErrorMessage:
                    $"o programa excedeu {timeout.TotalMilliseconds:0} ms."
                    + AppendCaptureFailure(captureError),
                TemporaryDirectory: temporaryDirectory);
        }

        return new NativeExecutionResult(
            NativeExecutionFailure.None,
            build,
            process.ExitCode,
            output.Text,
            error.Text,
            TemporaryDirectory: temporaryDirectory);
    }

    private static NativeExecutionResult WaitForInteractiveProcess(
        Process process,
        NativeBuildResult build,
        TimeSpan? timeout,
        string temporaryDirectory)
    {
        var timer = Stopwatch.StartNew();
        while (!process.WaitForExit(20))
        {
            if (timeout is null
                || timer.Elapsed < timeout.Value)
            {
                continue;
            }

            bool terminated = TryKill(process);
            string message = terminated
                ? "o programa excedeu "
                    + $"{timeout.Value.TotalMilliseconds:0} ms."
                : "o programa excedeu o timeout, mas o sistema "
                    + "operacional não confirmou seu encerramento.";
            return new NativeExecutionResult(
                NativeExecutionFailure.Timeout,
                build,
                ErrorMessage: message,
                TemporaryDirectory: temporaryDirectory);
        }

        return new NativeExecutionResult(
            NativeExecutionFailure.None,
            build,
            process.ExitCode,
            TemporaryDirectory: temporaryDirectory);
    }

    private static async Task<StreamCapture> CaptureStream(
        StreamReader reader,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        char[] buffer = new char[4096];
        try
        {
            while (true)
            {
                int count = await reader.ReadAsync(
                    buffer.AsMemory(),
                    cancellationToken);
                if (count == 0)
                {
                    return new StreamCapture(
                        builder.ToString(),
                        false);
                }

                int available =
                    MaximumCapturedCharacters - builder.Length;
                if (count > available)
                {
                    if (available > 0)
                    {
                        builder.Append(buffer, 0, available);
                    }

                    return new StreamCapture(
                        builder.ToString(),
                        true);
                }

                builder.Append(buffer, 0, count);
            }
        }
        catch (OperationCanceledException)
        {
            return new StreamCapture(
                builder.ToString(),
                false,
                "captura cancelada após o prazo de drenagem.");
        }
        catch (Exception exception) when (
            exception is IOException
            or ObjectDisposedException
            or InvalidOperationException)
        {
            return new StreamCapture(
                builder.ToString(),
                false,
                "falha ao ler o stream: " + exception.Message);
        }
    }

    private static bool CaptureLimitExceeded(
        Task<StreamCapture> task) =>
        task.IsCompletedSuccessfully
        && task.Result.LimitExceeded;

    private static CapturePair FinishCaptures(
        Process process,
        Task<StreamCapture> outputTask,
        Task<StreamCapture> errorTask,
        CancellationTokenSource cancellation)
    {
        Task[] tasks = [outputTask, errorTask];
        bool completed = WaitAll(tasks, CaptureDrainMilliseconds);
        if (!completed)
        {
            cancellation.Cancel();
            TryCloseReader(process.StandardOutput);
            TryCloseReader(process.StandardError);
            completed = WaitAll(tasks, CaptureCancelMilliseconds);
        }

        StreamCapture output = CaptureIfCompleted(outputTask);
        StreamCapture error = CaptureIfCompleted(errorTask);
        return new CapturePair(
            output,
            error,
            DrainDeadlineExceeded: !completed);
    }

    private static bool WaitAll(
        Task[] tasks,
        int milliseconds)
    {
        try
        {
            return Task.WaitAll(tasks, milliseconds);
        }
        catch (AggregateException)
        {
            return true;
        }
    }

    private static void TryCloseReader(StreamReader reader)
    {
        try
        {
            reader.Close();
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private static NativeExecutionResult CreateUnterminatedResult(
        NativeExecutionFailure failure,
        NativeBuildResult build,
        Task<StreamCapture> outputTask,
        Task<StreamCapture> errorTask,
        string message,
        string temporaryDirectory)
    {
        StreamCapture output = CaptureIfCompleted(outputTask);
        StreamCapture error = CaptureIfCompleted(errorTask);
        return new NativeExecutionResult(
            failure,
            build,
            StandardOutput: output.Text,
            StandardError: error.Text,
            ErrorMessage: message,
            TemporaryDirectory: temporaryDirectory);
    }

    private static StreamCapture CaptureIfCompleted(
        Task<StreamCapture> task)
    {
        if (!task.IsCompleted)
        {
            return new StreamCapture(
                "",
                false,
                "captura não terminou dentro do prazo.");
        }

        if (task.IsCompletedSuccessfully)
        {
            return task.Result;
        }

        string message = task.Exception?.GetBaseException().Message
            ?? "captura terminou em estado inválido.";
        return new StreamCapture(
            "",
            false,
            "falha ao capturar stream: " + message);
    }

    private static string DescribeCaptureFailure(
        CapturePair captures)
    {
        var messages = new List<string>();
        if (captures.DrainDeadlineExceeded)
        {
            messages.Add("a drenagem dos streams excedeu o prazo");
        }

        if (captures.Output.ErrorMessage.Length > 0)
        {
            messages.Add(
                "stdout: " + captures.Output.ErrorMessage);
        }

        if (captures.Error.ErrorMessage.Length > 0)
        {
            messages.Add(
                "stderr: " + captures.Error.ErrorMessage);
        }

        return string.Join("; ", messages);
    }

    private static string AppendCaptureFailure(string message) =>
        message.Length == 0 ? "" : " " + message;

    private static bool TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }

            return process.WaitForExit(5000);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException
            or Win32Exception
            or NotSupportedException)
        {
            // O processo já pode ter terminado entre o timeout e o kill.
            try
            {
                return process.HasExited;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }
    }

    private static string TryDeleteTemporaryDirectory(string path)
    {
        string fullPath;
        string tempRoot;
        try
        {
            fullPath = Path.GetFullPath(path);
            tempRoot = Path.GetFullPath(Path.GetTempPath());
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or NotSupportedException
            or PathTooLongException)
        {
            return "o caminho temporário não pôde ser validado: "
                + exception.Message;
        }

        string rootPrefix = tempRoot.EndsWith(
            Path.DirectorySeparatorChar)
            ? tempRoot
            : tempRoot + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(
                rootPrefix,
                NativeHostSupport.PathComparison)
            || !Path.GetFileName(fullPath).StartsWith(
                "clarp-run-",
                StringComparison.Ordinal))
        {
            return "a limpeza recusou um caminho fora da raiz temporária "
                + $"controlada: `{fullPath}`.";
        }

        try
        {
            if (Directory.Exists(fullPath))
            {
                FileAttributes attributes =
                    File.GetAttributes(fullPath);
                bool reparsePoint =
                    (attributes & FileAttributes.ReparsePoint) != 0;
                Directory.Delete(
                    fullPath,
                    recursive: !reparsePoint);
            }

            return "";
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException)
        {
            return "não foi possível remover o diretório temporário "
                + $"`{path}`: {exception.Message}";
        }
    }

    private sealed record StreamCapture(
        string Text,
        bool LimitExceeded,
        string ErrorMessage = "");

    private sealed record CapturePair(
        StreamCapture Output,
        StreamCapture Error,
        bool DrainDeadlineExceeded);
}
