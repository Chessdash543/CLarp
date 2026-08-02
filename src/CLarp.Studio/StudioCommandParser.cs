namespace CLarp.Studio;

public static class StudioCommandParser
{
    public static StudioCommandRequest Parse(string text)
    {
        string command = (text ?? "").Trim();
        if (command.Length == 0)
        {
            return new StudioCommandRequest(
                StudioCommandKind.Empty,
                OriginalText: command);
        }

        int separator = FindSeparator(command);
        string verb = separator < 0
            ? command
            : command[..separator];
        string argument = separator < 0
            ? ""
            : command[(separator + 1)..].Trim();
        StudioCommandKind kind = verb.ToLowerInvariant() switch
        {
            "new" or "novo" => StudioCommandKind.New,
            "open" => StudioCommandKind.Open,
            "edit" or "editar" => StudioCommandKind.Edit,
            "save" or "salvar" => StudioCommandKind.Save,
            "close" or "fechar" => StudioCommandKind.Close,
            "check" => StudioCommandKind.Check,
            "build" => StudioCommandKind.Build,
            "run" => StudioCommandKind.Run,
            "status" => StudioCommandKind.Status,
            "larpfetch" or "fetch" => StudioCommandKind.LarpFetch,
            "clear" => StudioCommandKind.Clear,
            "help" => StudioCommandKind.Help,
            "quit" or "exit" => StudioCommandKind.Quit,
            _ => StudioCommandKind.Unknown,
        };
        return new StudioCommandRequest(
            kind,
            argument,
            command);
    }

    private static int FindSeparator(string command)
    {
        for (int index = 0; index < command.Length; index++)
        {
            if (char.IsWhiteSpace(command[index]))
            {
                return index;
            }
        }

        return -1;
    }
}
