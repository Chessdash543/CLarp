using CLarp.Compiler;
using CLarp.Compiler.Execution;

namespace CLarp.Studio;

public static class StudioBanner
{
    private const int InnerWidth = 76;

    public static string Render()
    {
        string[] lines =
        [
            Border("╔", "╗"),
            Center("C LARP COMPILER"),
            Center(
                $"{ProductInfo.Version} • "
                + NativeHostSupport.TargetMoniker),
            Border("╠", "╣"),
            Left(
                "Ctrl+N Novo   Ctrl+O Abrir   Ctrl+E Editar   "
                + "Ctrl+S Salvar"),
            Left(
                "F6 Verificar   F7 Compilar   F5 Executar   "
                + "F1 Ajuda"),
            Left("Ctrl+L Limpar   Ctrl+Q Sair"),
            Border("╚", "╝"),
        ];

        return string.Join(Environment.NewLine, lines);
    }

    private static string Border(string left, string right) =>
        left + new string('═', InnerWidth) + right;

    private static string Center(string text)
    {
        int leftPadding = (InnerWidth - text.Length) / 2;
        int rightPadding = InnerWidth - text.Length - leftPadding;
        return "║"
            + new string(' ', leftPadding)
            + text
            + new string(' ', rightPadding)
            + "║";
    }

    private static string Left(string text) =>
        "║ " + text.PadRight(InnerWidth - 1) + "║";
}
