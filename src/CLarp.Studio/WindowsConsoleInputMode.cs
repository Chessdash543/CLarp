using System.Runtime.InteropServices;

namespace CLarp.Studio;

internal sealed class WindowsConsoleInputMode : IDisposable
{
    private const int StandardInputHandle = -10;
    private const uint EnableProcessedInput = 0x0001;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint FileShareRead = 0x00000001;
    private const uint FileShareWrite = 0x00000002;
    private const uint OpenExisting = 3;
    private readonly nint _handle;
    private readonly uint _originalMode;
    private readonly bool _mustRestore;
    private readonly bool _ownsHandle;

    private WindowsConsoleInputMode(
        nint handle,
        uint originalMode,
        bool mustRestore,
        bool ownsHandle)
    {
        _handle = handle;
        _originalMode = originalMode;
        _mustRestore = mustRestore;
        _ownsHandle = ownsHandle;
    }

    public static WindowsConsoleInputMode Enter()
    {
        if (!OperatingSystem.IsWindows())
        {
            return new WindowsConsoleInputMode(
                0,
                0,
                mustRestore: false,
                ownsHandle: false);
        }

        nint handle = GetStdHandle(StandardInputHandle);
        bool ownsHandle = false;
        if (handle is 0 or -1
            || !GetConsoleMode(handle, out uint originalMode))
        {
            handle = CreateFile(
                "CONIN$",
                GenericRead | GenericWrite,
                FileShareRead | FileShareWrite,
                0,
                OpenExisting,
                0,
                0);
            ownsHandle = handle is not (0 or -1);
            if (!ownsHandle
                || !GetConsoleMode(handle, out originalMode))
            {
                if (ownsHandle)
                {
                    _ = CloseHandle(handle);
                }

                return new WindowsConsoleInputMode(
                    0,
                    0,
                    mustRestore: false,
                    ownsHandle: false);
            }
        }

        uint editorMode = originalMode & ~EnableProcessedInput;
        bool changed =
            editorMode != originalMode
            && SetConsoleMode(handle, editorMode);
        return new WindowsConsoleInputMode(
            handle,
            originalMode,
            changed,
            ownsHandle);
    }

    public void Dispose()
    {
        if (_mustRestore)
        {
            _ = SetConsoleMode(_handle, _originalMode);
        }

        if (_ownsHandle)
        {
            _ = CloseHandle(_handle);
        }
    }

    [DllImport(
        "kernel32.dll",
        SetLastError = true)]
    private static extern nint GetStdHandle(int standardHandle);

    [DllImport(
        "kernel32.dll",
        EntryPoint = "CreateFileW",
        CharSet = CharSet.Unicode,
        SetLastError = true)]
    private static extern nint CreateFile(
        string fileName,
        uint desiredAccess,
        uint shareMode,
        nint securityAttributes,
        uint creationDisposition,
        uint flagsAndAttributes,
        nint templateFile);

    [DllImport(
        "kernel32.dll",
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetConsoleMode(
        nint consoleHandle,
        out uint mode);

    [DllImport(
        "kernel32.dll",
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetConsoleMode(
        nint consoleHandle,
        uint mode);

    [DllImport(
        "kernel32.dll",
        SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(nint handle);
}
