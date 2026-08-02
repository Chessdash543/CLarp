using System.Runtime.InteropServices;
using CLarp.Compiler;
using CLarp.Compiler.Execution;

namespace CLarp.Studio;

public static class StudioLarpFetch
{
    private static readonly string[] Logo =
    [
    	" #####                              ",
		"#     # #        ##   #####  #####  ",
		"#       #       #  #  #    # #    # ",
		"#       #      #    # #    # #    # ",
		"#       #      ###### #####  #####  ",
		"#     # #      #    # #   #  #      ",
		" #####  ###### #    # #    # #      "
    ];

    private const int LogoColumnWidth = 35;

    public static void Render(StudioEditorBuffer? document)
    {
        IReadOnlyList<string> information =
            BuildInformation(document);
        int rows = Math.Max(Logo.Length, information.Count);
        Console.WriteLine();
        for (int row = 0; row < rows; row++)
        {
            string logoLine = row < Logo.Length
                ? Logo[row]
                : "";
            Console.ForegroundColor = row < 3
                ? TerminalTheme.Primary
                : TerminalTheme.Secondary;
            Console.Write(logoLine.PadRight(LogoColumnWidth));

            if (row < information.Count)
            {
                Console.ForegroundColor = row == 0
                    ? TerminalTheme.Primary
                    : row == 1
                        ? TerminalTheme.Secondary
                        : TerminalTheme.Accent;
                Console.Write(information[row]);
            }

            Console.WriteLine();
        }

        Console.ResetColor();
        Console.WriteLine();
        Console.ForegroundColor = TerminalTheme.Muted;
        Console.WriteLine(
            "Use `larpfetch <tema>` para trocar as cores desta sessão.");
        Console.WriteLine(
            "Use `larpfetch temas` para listar todas as opções.");
        Console.ResetColor();
    }

    public static IReadOnlyList<string> BuildInformation(
        StudioEditorBuffer? document)
    {
        string documentStatus = document is null
            ? "nenhum"
            : document.DisplayName
                + (document.IsDirty ? " (nao salvo)" : " (salvo)");
        string terminalSize = GetTerminalSize();

        return
        [
            ProductInfo.ProductName,
            new string('-', ProductInfo.ProductName.Length),
            $"Version:      {ProductInfo.Version}",
            $"Language:     Alpha {ProductInfo.LanguageVersion}",
            $"Target:       {NativeHostSupport.TargetMoniker}",
            $"Output:       {NativeHostSupport.ArtifactDescription} nativo",
            $"Host:         {SingleLine(RuntimeInformation.OSDescription)}",
            $" type:         {ArchitectureName(
                RuntimeInformation.ProcessArchitecture)}"
                + $" / SO {ArchitectureName(
                    RuntimeInformation.OSArchitecture)}",
            $" CPU logics:   {Environment.ProcessorCount}",
            $" Runtime:      {SingleLine(
                RuntimeInforation.FrameworkDescription)}",
            " library:        std.io (7 functions)",
            $" Terminal:     {terminalSize}",
            $" Document:     {documentStatus}",
            $" Theme:        {TerminalTheme.CurrentName}",
        ];
    }

    public static void ShowThemes()
    {
        Console.ForegroundColor = TerminalTheme.Primary;
        Console.WriteLine("Temas disponíveis do C Larp:");
        Console.ResetColor();
        foreach (string theme in TerminalTheme.AvailableNames)
        {
            Console.ForegroundColor =
                theme == TerminalTheme.CurrentName
                    ? TerminalTheme.Success
                    : TerminalTheme.Accent;
            Console.WriteLine(
                theme == TerminalTheme.CurrentName
                    ? $"  * {theme} (atual)"
                    : $"  - {theme}");
        }

        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("Exemplo: larpfetch roxo");
    }

    private static string GetTerminalSize()
    {
        if (Console.IsOutputRedirected)
        {
            return "saida redirecionada";
        }

        try
        {
            return $"{Console.WindowWidth}x{Console.WindowHeight}";
        }
        catch (Exception exception) when (
            exception is IOException
            or InvalidOperationException
            or PlatformNotSupportedException)
        {
            return "indisponivel";
        }
    }

    private static string ArchitectureName(
        Architecture architecture) =>
        architecture switch
        {
            Architecture.X64 => "x64",
            Architecture.X86 => "x86",
            Architecture.Arm64 => "arm64",
            Architecture.Arm => "arm",
            _ => architecture.ToString().ToLowerInvariant(),
        };

    private static string SingleLine(string value) =>
        value
            .Replace('\r', ' ')
            .Replace('\n', ' ')
            .Trim();
}
