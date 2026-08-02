using System.Runtime.InteropServices;

namespace CLarp.Compiler.Execution;

public static class NativeHostSupport
{
    public static NativeTarget CurrentTarget =>
        EvaluateTarget(
            OperatingSystem.IsWindows(),
            OperatingSystem.IsLinux(),
            RuntimeInformation.OSArchitecture);

    public static bool IsSupported =>
        CurrentTarget != NativeTarget.Unsupported;

    public static bool IsWindowsX64 =>
        CurrentTarget == NativeTarget.WindowsX64;

    public static bool IsLinuxX64 =>
        CurrentTarget == NativeTarget.LinuxX64;

    public static string TargetMoniker =>
        CurrentTarget switch
        {
            NativeTarget.WindowsX64 => "windows-x64",
            NativeTarget.LinuxX64 => "linux-x64",
            _ => "unsupported-host",
        };

    public static string ArtifactDescription =>
        CurrentTarget switch
        {
            NativeTarget.WindowsX64 => "Windows x64 PE32+ nativo",
            NativeTarget.LinuxX64 => "Linux x64 ELF64 nativo",
            _ => "nenhum alvo nativo disponível",
        };

    public static string DefaultExecutableFileName =>
        CurrentTarget == NativeTarget.WindowsX64
            ? "program.exe"
            : "program";

    public static string DefaultOutputExtension =>
        CurrentTarget == NativeTarget.WindowsX64
            ? ".exe"
            : "";

    public static string OutputPathExample =>
        CurrentTarget == NativeTarget.WindowsX64
            ? "saida.exe"
            : "saida";

    public static string GetDefaultOutputPath(string sourcePath) =>
        CurrentTarget == NativeTarget.WindowsX64
            ? Path.ChangeExtension(sourcePath, ".exe")
            : Path.ChangeExtension(sourcePath, null);

    public static StringComparison PathComparison =>
        OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    // Mantido para preservar a API usada pelos testes da versão Windows.
    internal static bool Evaluate(
        bool isWindows,
        Architecture architecture) =>
        EvaluateTarget(
            isWindows,
            isLinux: false,
            architecture) == NativeTarget.WindowsX64;

    internal static NativeTarget EvaluateTarget(
        bool isWindows,
        bool isLinux,
        Architecture architecture)
    {
        if (architecture != Architecture.X64)
        {
            return NativeTarget.Unsupported;
        }

        if (isWindows)
        {
            return NativeTarget.WindowsX64;
        }

        if (isLinux)
        {
            return NativeTarget.LinuxX64;
        }

        return NativeTarget.Unsupported;
    }
}
