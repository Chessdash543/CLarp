namespace CLarp.Studio;

public static class StudioKeyBindings
{
    public static bool ShouldActivate(
        StudioShortcut shortcut,
        int commandLength) =>
        shortcut != StudioShortcut.None
        && commandLength == 0;

    public static StudioShortcut Map(ConsoleKeyInfo key)
    {
        StudioShortcut controlCharacterShortcut =
            key.KeyChar switch
            {
                '\x0E' => StudioShortcut.New,
                '\x0F' => StudioShortcut.Open,
                '\x05' => StudioShortcut.Edit,
                '\x13' => StudioShortcut.Save,
                '\x0C' => StudioShortcut.Clear,
                '\x11' => StudioShortcut.Quit,
                _ => StudioShortcut.None,
            };
        if (controlCharacterShortcut != StudioShortcut.None)
        {
            return controlCharacterShortcut;
        }

        if (key.Modifiers == 0
            && key.Key == ConsoleKey.F1)
        {
            return StudioShortcut.Help;
        }

        if (key.Modifiers == 0
            && key.Key == ConsoleKey.F5)
        {
            return StudioShortcut.Run;
        }

        if (key.Modifiers == 0
            && key.Key == ConsoleKey.F6)
        {
            return StudioShortcut.Check;
        }

        if (key.Modifiers == 0
            && key.Key == ConsoleKey.F7)
        {
            return StudioShortcut.Build;
        }

        if (key.Modifiers != ConsoleModifiers.Control)
        {
            return StudioShortcut.None;
        }

        return key.Key switch
        {
            ConsoleKey.N => StudioShortcut.New,
            ConsoleKey.O => StudioShortcut.Open,
            ConsoleKey.E => StudioShortcut.Edit,
            ConsoleKey.S => StudioShortcut.Save,
            ConsoleKey.L => StudioShortcut.Clear,
            ConsoleKey.Q => StudioShortcut.Quit,
            _ => StudioShortcut.None,
        };
    }
}
