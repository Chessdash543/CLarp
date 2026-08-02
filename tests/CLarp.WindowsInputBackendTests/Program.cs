using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using CLarp.Compiler.Backend;
using CLarp.Compiler.Text;

if (args.Length == 2
    && args[0] == "--console-helper")
{
    return RealConsole.RunHelper(args[1]);
}

if (!OperatingSystem.IsWindows())
{
    Console.WriteLine("Windows input backend tests skipped outside Windows.");
    return 0;
}

Console.OutputEncoding = Encoding.UTF8;
var tests = new (string Name, Action Body)[]
{
    ("read_line_preserves_previous_values", ReadLinePreservesPreviousValues),
    ("read_line_preserves_utf8", ReadLinePreservesUtf8),
    ("read_line_truncates_and_drains", ReadLineTruncatesAndDrains),
    ("read_line_strips_cr_at_exact_limit", ReadLineStripsCrAtExactLimit),
    ("read_line_returns_empty_at_eof", ReadLineReturnsEmptyAtEof),
    ("read_line_handles_unicode_console", ReadLineHandlesUnicodeConsole),
    ("read_i32_validates_range_and_syntax", ReadI32ValidatesRangeAndSyntax),
    ("read_bool_accepts_only_lowercase_literals", ReadBoolAcceptsOnlyLowercase),
};

int passed = 0;
foreach ((string name, Action body) in tests)
{
    try
    {
        body();
        passed++;
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"FAIL {name}: {exception.Message}");
    }
}

Console.WriteLine($"{passed}/{tests.Length} Windows input backend tests passed.");
return passed == tests.Length ? 0 : 1;

static void ReadLinePreservesPreviousValues()
{
    Execution result = CompileAndRun(
        """
        get str as first = io::read_line();
        get str as second = io::read_line();
        io::write_line(first);
        io::write_line(second);
        """,
        "alpha\r\nbeta\n");
    Equal("alpha\nbeta\n", result.Output);
}

static void ReadLinePreservesUtf8()
{
    Execution result = CompileAndRun(
        """
        get str as value = io::read_line();
        io::write_line(value);
        """,
        "ação 🙂\n");
    Equal("ação 🙂\n", result.Output);
}

static void ReadLineTruncatesAndDrains()
{
    string first = new('x', 4096);
    Execution result = CompileAndRun(
        """
        get str as first = io::read_line();
        get str as second = io::read_line();
        io::write_line(first);
        io::write_line(second);
        """,
        first + "discarded\r\nnext\n");
    Equal(first + "\nnext\n", result.Output);
}

static void ReadLineStripsCrAtExactLimit()
{
    string first = new('z', 4095);
    Execution result = CompileAndRun(
        """
        get str as value = io::read_line();
        io::write_line(value);
        """,
        first + "\r\n");
    Equal(first + "\n", result.Output);
}

static void ReadLineReturnsEmptyAtEof()
{
    Execution result = CompileAndRun(
        """
        get str as value = io::read_line();
        io::write_line(value);
        """,
        "");
    Equal("\n", result.Output);
}

static void ReadLineHandlesUnicodeConsole()
{
    byte[] image = CompileImage(
        """
        get str as first = io::read_line();
        get str as second = io::read_line();
        io::write_line(first);
        io::write_line(second);
        finish to 0;
        """);
    string directory = Path.Combine(
        Path.GetTempPath(),
        "c-larp-windows-console-tests",
        Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    string executable = Path.Combine(directory, "console-program.exe");
    File.WriteAllBytes(executable, image);
    try
    {
        int exitCode = RealConsole.RunTest(executable);
        string capturedPath = executable + ".captured";
        string captured = File.Exists(capturedPath)
            ? File.ReadAllText(capturedPath, Encoding.UTF8)
            : "";
        string normalized =
            captured.Replace("\r\n", "\n", StringComparison.Ordinal);
        if (exitCode != 0
            || normalized != "Ação 🙂\nSegunda linha\n")
        {
            throw new InvalidOperationException(
                $"real console helper returned {exitCode}; "
                + $"captured={Escape(captured)}");
        }
    }
    finally
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException)
        {
            // A console host can retain the image briefly after exit.
        }
        catch (UnauthorizedAccessException)
        {
            // A console host can retain the image briefly after exit.
        }
    }
}

static void ReadI32ValidatesRangeAndSyntax()
{
    Execution result = CompileAndRun(
        """
        get i32 as a = io::read_i32();
        get i32 as b = io::read_i32();
        get i32 as c = io::read_i32();
        get i32 as d = io::read_i32();
        get i32 as e = io::read_i32();
        io::write_i32(a);
        io::write_line("");
        io::write_i32(b);
        io::write_line("");
        io::write_i32(c);
        io::write_line("");
        io::write_i32(d);
        io::write_line("");
        io::write_i32(e);
        io::write_line("");
        """,
        " \t+42 \v\n-2147483648\r\n2147483647\n2147483648\n12x\n");
    Equal(
        "42\n-2147483648\n2147483647\n0\n0\n",
        result.Output);
}

static void ReadBoolAcceptsOnlyLowercase()
{
    Execution result = CompileAndRun(
        """
        get bool as a = io::read_bool();
        get bool as b = io::read_bool();
        get bool as c = io::read_bool();
        get bool as d = io::read_bool();
        io::write_bool(a);
        io::write_line("");
        io::write_bool(b);
        io::write_line("");
        io::write_bool(c);
        io::write_line("");
        io::write_bool(d);
        io::write_line("");
        """,
        " \ttrue \r\nfalse\nTRUE\ntrue x\n");
    Equal("true\nfalse\nfalse\nfalse\n", result.Output);
}

static Execution CompileAndRun(string body, string input)
{
    byte[] image = CompileImage(body);
    string directory = Path.Combine(
        Path.GetTempPath(),
        "c-larp-windows-input-tests",
        Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    string executable = Path.Combine(directory, "program.exe");
    File.WriteAllBytes(executable, image);

    try
    {
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executable,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            },
        };
        if (!process.Start())
        {
            throw new InvalidOperationException(
                "native process did not start");
        }

        process.StandardInput.Write(input);
        process.StandardInput.Close();
        string output = process.StandardOutput.ReadToEnd();
        string error = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(15_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("native process timed out");
        }

        if (process.ExitCode != 0 || error.Length != 0)
        {
            throw new InvalidOperationException(
                $"exit={process.ExitCode}; stderr={error}");
        }

        return new Execution(output);
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}

static byte[] CompileImage(string body)
{
    string source =
        "namespace tests.windows.input;\n"
        + "use<std.io> as io;\n\n"
        + "bi0 main() {\n"
        + body
        + "\n    finish to 0;\n"
        + "}\n";
    NativeCompilationResult compilation = WindowsX64Backend.Compile(
        new SourceText(source, "windows-input.clarp"));
    if (!compilation.Success || compilation.Image is null)
    {
        string details = string.Join(
            "; ",
            compilation.IrResult.SemanticResult.Diagnostics
                .Select(item => $"{item.Code}: {item.Message}")
                .Concat(
                    compilation.Diagnostics.Select(
                        item => $"{item.Code}: {item.Message}")));
        throw new InvalidOperationException(
            "native compilation failed: " + details);
    }

    IReadOnlyList<string> imageErrors =
        PeImageVerifier.Verify(compilation.Image);
    if (imageErrors.Count > 0)
    {
        throw new InvalidOperationException(
            "invalid PE image: " + string.Join("; ", imageErrors));
    }

    return compilation.Image;
}

static void Equal(string expected, string actual)
{
    if (!string.Equals(expected, actual, StringComparison.Ordinal))
    {
        throw new InvalidOperationException(
            $"expected {Escape(expected)}, actual {Escape(actual)}");
    }
}

static string Escape(string value) =>
    "\""
    + value
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\r", "\\r", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal)
        .Replace("\t", "\\t", StringComparison.Ordinal)
    + "\"";

internal sealed record Execution(string Output);

internal static class RealConsole
{
    private const uint CreateNewConsole = 0x00000010;
    private const ushort KeyEvent = 0x0001;

    public static int RunTest(string childExecutable)
    {
        string helper = Environment.ProcessPath
            ?? throw new InvalidOperationException(
                "test process path is unavailable");
        var commandLine = new StringBuilder(
            $"\"{helper}\" --console-helper \"{childExecutable}\"");
        var startup = new StartupInfo
        {
            Size = Marshal.SizeOf<StartupInfo>(),
            Flags = 1,
            ShowWindow = 0,
        };
        if (!CreateProcess(
                null,
                commandLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                CreateNewConsole,
                IntPtr.Zero,
                Path.GetDirectoryName(helper),
                ref startup,
                out ProcessInformation process))
        {
            throw new InvalidOperationException(
                "CreateProcessW failed with "
                + Marshal.GetLastWin32Error());
        }

        try
        {
            uint wait = WaitForSingleObject(process.Process, 15_000);
            if (wait != 0)
            {
                throw new TimeoutException(
                    $"console helper wait returned 0x{wait:X8}");
            }

            if (!GetExitCodeProcess(
                    process.Process,
                    out uint exitCode))
            {
                throw new InvalidOperationException(
                    "GetExitCodeProcess failed with "
                    + Marshal.GetLastWin32Error());
            }

            return unchecked((int)exitCode);
        }
        finally
        {
            CloseHandle(process.Thread);
            CloseHandle(process.Process);
        }
    }

    public static int RunHelper(string childExecutable)
    {
        IntPtr input = GetStdHandle(-10);
        if (!GetConsoleMode(input, out _))
        {
            return 201;
        }

        string text = "Ação 🙂\rSegunda linha\r";
        var records = new List<InputRecord>();
        foreach (char character in text)
        {
            ushort virtualKey =
                character == '\r' ? (ushort)0x0D : (ushort)0;
            records.Add(
                InputRecord.Create(
                    keyDown: true,
                    character,
                    virtualKey));
            records.Add(
                InputRecord.Create(
                    keyDown: false,
                    character,
                    virtualKey));
        }

        InputRecord[] buffer = records.ToArray();
        if (!WriteConsoleInput(
                input,
                buffer,
                checked((uint)buffer.Length),
                out uint written)
            || written != buffer.Length)
        {
            return 202;
        }

        using var child = Process.Start(
            new ProcessStartInfo
            {
                FileName = childExecutable,
                UseShellExecute = false,
                CreateNoWindow = false,
                RedirectStandardOutput = true,
                StandardOutputEncoding = Encoding.UTF8,
            });
        if (child is null)
        {
            return 203;
        }

        string output = child.StandardOutput.ReadToEnd();
        if (!child.WaitForExit(10_000))
        {
            child.Kill(entireProcessTree: true);
            return 204;
        }

        File.WriteAllText(
            childExecutable + ".captured",
            output,
            new UTF8Encoding(false));
        return child.ExitCode;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public IntPtr Reserved;
        public IntPtr Desktop;
        public IntPtr Title;
        public int X;
        public int Y;
        public int XSize;
        public int YSize;
        public int XCountChars;
        public int YCountChars;
        public int FillAttribute;
        public int Flags;
        public short ShowWindow;
        public short Reserved2Size;
        public IntPtr Reserved2;
        public IntPtr StandardInput;
        public IntPtr StandardOutput;
        public IntPtr StandardError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct ProcessInformation
    {
        public readonly IntPtr Process;
        public readonly IntPtr Thread;
        public readonly uint ProcessId;
        public readonly uint ThreadId;
    }

    [StructLayout(LayoutKind.Explicit, CharSet = CharSet.Unicode)]
    private struct InputRecord
    {
        [FieldOffset(0)]
        public ushort EventType;

        [FieldOffset(4)]
        public KeyEventRecord KeyEvent;

        public static InputRecord Create(
            bool keyDown,
            char character,
            ushort virtualKey) =>
            new()
            {
                EventType = RealConsole.KeyEvent,
                KeyEvent = new KeyEventRecord
                {
                    KeyDown = keyDown,
                    RepeatCount = 1,
                    VirtualKeyCode = virtualKey,
                    UnicodeCharacter = character,
                },
            };
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct KeyEventRecord
    {
        [MarshalAs(UnmanagedType.Bool)]
        public bool KeyDown;
        public ushort RepeatCount;
        public ushort VirtualKeyCode;
        public ushort VirtualScanCode;
        public char UnicodeCharacter;
        public uint ControlKeyState;
    }

    [DllImport(
        "kernel32.dll",
        EntryPoint = "CreateProcessW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcess(
        string? applicationName,
        StringBuilder commandLine,
        IntPtr processAttributes,
        IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint creationFlags,
        IntPtr environment,
        string? currentDirectory,
        ref StartupInfo startupInfo,
        out ProcessInformation processInformation);

    [DllImport(
        "kernel32.dll",
        EntryPoint = "WriteConsoleInputW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WriteConsoleInput(
        IntPtr consoleInput,
        InputRecord[] buffer,
        uint length,
        out uint written);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(
        IntPtr consoleHandle,
        out uint mode);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern uint WaitForSingleObject(
        IntPtr handle,
        uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(
        IntPtr process,
        out uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);
}
