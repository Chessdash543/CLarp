using System.ComponentModel;
using System.Diagnostics;

namespace CLarp.Studio;

/// <summary>
/// Desativa temporariamente o controle de fluxo XON/XOFF do terminal
/// Unix para que Ctrl+S e Ctrl+Q cheguem ao editor.
/// </summary>
internal sealed class UnixConsoleInputMode : IDisposable
{
    private const int ProcessTimeoutMilliseconds = 2000;
    private readonly string? _sttyPath;
    private readonly string? _originalMode;
    private bool _disposed;

    private UnixConsoleInputMode(
        string? sttyPath,
        string? originalMode)
    {
        _sttyPath = sttyPath;
        _originalMode = originalMode;
    }

    public static UnixConsoleInputMode Enter()
    {
        if (!OperatingSystem.IsLinux()
            || Console.IsInputRedirected)
        {
            return new UnixConsoleInputMode(null, null);
        }

        string? sttyPath = FindStty();
        if (sttyPath is null
            || !TryRun(
                sttyPath,
                ["-g"],
                captureOutput: true,
                out string originalMode))
        {
            return new UnixConsoleInputMode(null, null);
        }

        originalMode = originalMode.Trim();
        if (originalMode.Length == 0
            || !TryRun(
                sttyPath,
                ["-ixon"],
                captureOutput: false,
                out _))
        {
            return new UnixConsoleInputMode(null, null);
        }

        return new UnixConsoleInputMode(
            sttyPath,
            originalMode);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        if (_sttyPath is not null
            && _originalMode is not null)
        {
            _ = TryRun(
                _sttyPath,
                [_originalMode],
                captureOutput: false,
                out _);
        }
    }

    private static string? FindStty()
    {
        string[] candidates =
        [
            "/usr/bin/stty",
            "/bin/stty",
        ];
        string? knownPath = candidates.FirstOrDefault(File.Exists);
        if (knownPath is not null)
        {
            return knownPath;
        }

        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
        {
            return null;
        }

        foreach (string directory in path.Split(Path.PathSeparator))
        {
            // Entradas vazias ou relativas apontariam para o diretório atual,
            // o que permitiria executar um "stty" não confiável por acidente.
            if (directory.Length == 0
                || !Path.IsPathFullyQualified(directory))
            {
                continue;
            }

            string candidate = Path.Combine(directory, "stty");
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    private static bool TryRun(
        string executable,
        IReadOnlyList<string> arguments,
        bool captureOutput,
        out string standardOutput)
    {
        standardOutput = "";
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                RedirectStandardOutput = captureOutput,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (string argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }

            using Process? process = Process.Start(startInfo);
            if (process is null)
            {
                return false;
            }

            string output = captureOutput
                ? process.StandardOutput.ReadToEnd()
                : "";
            _ = process.StandardError.ReadToEnd();
            if (!process.WaitForExit(ProcessTimeoutMilliseconds))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch (Exception exception) when (
                    exception is InvalidOperationException
                    or Win32Exception
                    or NotSupportedException)
                {
                }

                return false;
            }

            standardOutput = output;
            return process.ExitCode == 0;
        }
        catch (Exception exception) when (
            exception is IOException
            or InvalidOperationException
            or Win32Exception
            or NotSupportedException
            or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
