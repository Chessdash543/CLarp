namespace CLarp.Studio;

public static class StudioActionRouter
{
    public static StudioCommandKind FromShortcut(
        StudioShortcut shortcut) =>
        shortcut switch
        {
            StudioShortcut.Help => StudioCommandKind.Help,
            StudioShortcut.New => StudioCommandKind.New,
            StudioShortcut.Open => StudioCommandKind.Open,
            StudioShortcut.Edit => StudioCommandKind.Edit,
            StudioShortcut.Save => StudioCommandKind.Save,
            StudioShortcut.Check => StudioCommandKind.Check,
            StudioShortcut.Build => StudioCommandKind.Build,
            StudioShortcut.Run => StudioCommandKind.Run,
            StudioShortcut.Clear => StudioCommandKind.Clear,
            StudioShortcut.Quit => StudioCommandKind.Quit,
            _ => StudioCommandKind.Empty,
        };
}
