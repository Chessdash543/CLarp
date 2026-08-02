using System.Runtime.InteropServices;
using CLarp.Compiler.Execution;

namespace CLarp.Cli;

public static class EnvironmentDoctor
{
    public static string CreateReport()
    {
        string os = RuntimeInformation.OSDescription.Trim();
        string architecture = RuntimeInformation.OSArchitecture.ToString();
        string framework = RuntimeInformation.FrameworkDescription.Trim();
        bool supportedOs =
            OperatingSystem.IsWindows() || OperatingSystem.IsLinux();
        bool supportedArchitecture =
            RuntimeInformation.OSArchitecture == Architecture.X64;
        bool supportedHost = NativeHostSupport.IsSupported;
        string operatingSystemFamily = OperatingSystem.IsWindows()
            ? "Windows"
            : OperatingSystem.IsLinux()
                ? "Linux"
                : "não suportada";
        string optionalLinker = OperatingSystem.IsWindows()
            ? "lld-link"
            : "ld.lld";
        string nativeRuntimeNote =
            NativeHostSupport.CurrentTarget switch
            {
                NativeTarget.WindowsX64 =>
                    "O executável PE32+ é nativo para Windows x64.",
                NativeTarget.LinuxX64 =>
                    "O programa C Larp gerado em ELF64 usa o kernel "
                    + "Linux diretamente e não depende da distribuição "
                    + "nem de libc.",
                _ =>
                    "Use um host Windows x64 ou Linux x64 para gerar "
                    + "e executar programas nativos.",
            };

        string[] lines =
        [
            "C Larp Doctor",
            "==============",
            $"Sistema:       {os}",
            $"Família:       {operatingSystemFamily}",
            $"Arquitetura:   {architecture}",
            $"Bootstrap:     {framework}",
            $"Windows/Linux: {Status(supportedOs)}",
            $"Arquitetura x64: {Status(supportedArchitecture)}",
            $"Alvo nativo:   {NativeHostSupport.TargetMoniker}",
            $"Formato:       {NativeHostSupport.ArtifactDescription}",
            $"LLVM:          {ToolStatus("llvm-config")}",
            $"LLD:           {ToolStatus(optionalLinker)}",
            "",
            supportedHost
                ? "Ambiente aprovado para compilar e executar C Larp."
                : "Ambiente não corresponde aos alvos "
                    + "windows-x64 ou linux-x64.",
            nativeRuntimeNote,
        ];

        return string.Join(Environment.NewLine, lines);
    }

    private static string Status(bool available) =>
        available ? "ok" : "indisponível";

    private static string ToolStatus(string executable) =>
        FindOnPath(executable) is { } path
            ? $"encontrado ({path})"
            : "não instalado; necessário apenas no backend LLVM futuro";

    private static string? FindOnPath(string executable)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        string[] extensions = OperatingSystem.IsWindows()
            ? [".exe", ".cmd", ".bat", ""]
            : [""];

        foreach (string directory in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                continue;
            }

            foreach (string extension in extensions)
            {
                string candidate = Path.Combine(
                    directory.Trim(),
                    executable + extension);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
