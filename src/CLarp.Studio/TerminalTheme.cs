namespace CLarp.Studio;

public static class TerminalTheme
{
    private static readonly string[] ThemeNames =
    [
        "padrao",
        "roxo",
        "azul",
        "verde",
        "ambar",
        "vermelho",
        "mono",
    ];

    private static readonly IReadOnlyList<string> ReadOnlyThemeNames =
        Array.AsReadOnly(ThemeNames);

    private static readonly IReadOnlyDictionary<string, TerminalPalette>
        Palettes = CreatePalettes();

    private static TerminalPalette _current = Palettes["padrao"];

    public static ConsoleColor Primary => _current.Primary;

    public static ConsoleColor Secondary => _current.Secondary;

    public static ConsoleColor Accent => _current.Accent;

    public static ConsoleColor Muted => _current.Muted;

    public static ConsoleColor Error => _current.Error;

    public static ConsoleColor Success => _current.Success;

    public static ConsoleColor Warning => _current.Warning;

    public static string CurrentName => _current.Name;

    public static IReadOnlyList<string> AvailableNames =>
        ReadOnlyThemeNames;

    public static bool TryApply(
        string name,
        out string selectedName)
    {
        string key = (name ?? "").Trim().ToLowerInvariant();
        key = key switch
        {
            "padrão" or "default" => "padrao",
            "purple" => "roxo",
            "blue" => "azul",
            "green" => "verde",
            "âmbar" or "amarelo" or "yellow" => "ambar",
            "red" => "vermelho",
            "monocromatico" or "monocromático"
                or "cinza" or "gray" => "mono",
            _ => key,
        };

        if (!Palettes.TryGetValue(
                key,
                out TerminalPalette? palette))
        {
            selectedName = CurrentName;
            return false;
        }

        _current = palette;
        selectedName = palette.Name;
        return true;
    }

    private static IReadOnlyDictionary<string, TerminalPalette>
        CreatePalettes()
    {
        return new Dictionary<string, TerminalPalette>(
            StringComparer.Ordinal)
        {
            ["padrao"] = new(
                "padrao",
                ConsoleColor.Cyan,
                ConsoleColor.DarkCyan,
                ConsoleColor.White,
                ConsoleColor.DarkGray,
                ConsoleColor.Red,
                ConsoleColor.Green,
                ConsoleColor.Yellow),
            ["roxo"] = new(
                "roxo",
                ConsoleColor.Magenta,
                ConsoleColor.DarkMagenta,
                ConsoleColor.White,
                ConsoleColor.DarkGray,
                ConsoleColor.Red,
                ConsoleColor.Green,
                ConsoleColor.Yellow),
            ["azul"] = new(
                "azul",
                ConsoleColor.Blue,
                ConsoleColor.DarkBlue,
                ConsoleColor.Cyan,
                ConsoleColor.DarkGray,
                ConsoleColor.Red,
                ConsoleColor.Green,
                ConsoleColor.Yellow),
            ["verde"] = new(
                "verde",
                ConsoleColor.Green,
                ConsoleColor.DarkGreen,
                ConsoleColor.White,
                ConsoleColor.DarkGray,
                ConsoleColor.Red,
                ConsoleColor.Cyan,
                ConsoleColor.Yellow),
            ["ambar"] = new(
                "ambar",
                ConsoleColor.Yellow,
                ConsoleColor.DarkYellow,
                ConsoleColor.White,
                ConsoleColor.DarkGray,
                ConsoleColor.Red,
                ConsoleColor.Green,
                ConsoleColor.DarkYellow),
            ["vermelho"] = new(
                "vermelho",
                ConsoleColor.Red,
                ConsoleColor.DarkRed,
                ConsoleColor.White,
                ConsoleColor.DarkGray,
                ConsoleColor.Yellow,
                ConsoleColor.Green,
                ConsoleColor.Yellow),
            ["mono"] = new(
                "mono",
                ConsoleColor.White,
                ConsoleColor.Gray,
                ConsoleColor.White,
                ConsoleColor.DarkGray,
                ConsoleColor.White,
                ConsoleColor.Gray,
                ConsoleColor.White),
        };
    }

    private sealed record TerminalPalette(
        string Name,
        ConsoleColor Primary,
        ConsoleColor Secondary,
        ConsoleColor Accent,
        ConsoleColor Muted,
        ConsoleColor Error,
        ConsoleColor Success,
        ConsoleColor Warning);
}
