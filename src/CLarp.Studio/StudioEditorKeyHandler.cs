namespace CLarp.Studio;

public static class StudioEditorKeyHandler
{
    private const int TabWidth = 4;

    public static StudioEditorAction Apply(
        StudioEditorBuffer buffer,
        ConsoleKeyInfo key,
        int pageLineCount)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        StudioEditorAction controlCharacterAction =
            key.KeyChar switch
            {
                '\x13' => StudioEditorAction.Save,
                '\x11' => StudioEditorAction.Quit,
                _ => StudioEditorAction.None,
            };
        if (controlCharacterAction != StudioEditorAction.None)
        {
            return controlCharacterAction;
        }

        if (key.Modifiers == 0)
        {
            StudioEditorAction action = key.Key switch
            {
                ConsoleKey.F1 => StudioEditorAction.Help,
                ConsoleKey.F8 => StudioEditorAction.BackToCommands,
                ConsoleKey.F5 => StudioEditorAction.Run,
                ConsoleKey.F6 => StudioEditorAction.Check,
                ConsoleKey.F7 => StudioEditorAction.Build,
                ConsoleKey.Escape => StudioEditorAction.BackToCommands,
                _ => StudioEditorAction.None,
            };
            if (action != StudioEditorAction.None)
            {
                return action;
            }
        }

        if (key.Modifiers == ConsoleModifiers.Control)
        {
            return key.Key switch
            {
                ConsoleKey.S => StudioEditorAction.Save,
                ConsoleKey.Q => StudioEditorAction.Quit,
                _ => StudioEditorAction.None,
            };
        }

        if (key.Modifiers
            == (ConsoleModifiers.Control | ConsoleModifiers.Alt))
        {
            if (!char.IsControl(key.KeyChar))
            {
                buffer.Insert(key.KeyChar);
            }

            return StudioEditorAction.None;
        }

        if (key.Modifiers is not (0 or ConsoleModifiers.Shift))
        {
            return StudioEditorAction.None;
        }

        switch (key.Key)
        {
            case ConsoleKey.LeftArrow:
                buffer.MoveLeft();
                return StudioEditorAction.None;
            case ConsoleKey.RightArrow:
                buffer.MoveRight();
                return StudioEditorAction.None;
            case ConsoleKey.UpArrow:
                buffer.MoveUp();
                return StudioEditorAction.None;
            case ConsoleKey.DownArrow:
                buffer.MoveDown();
                return StudioEditorAction.None;
            case ConsoleKey.Home:
                buffer.MoveHome();
                return StudioEditorAction.None;
            case ConsoleKey.End:
                buffer.MoveEnd();
                return StudioEditorAction.None;
            case ConsoleKey.PageUp:
                buffer.MovePageUp(pageLineCount);
                return StudioEditorAction.None;
            case ConsoleKey.PageDown:
                buffer.MovePageDown(pageLineCount);
                return StudioEditorAction.None;
            case ConsoleKey.Backspace:
                buffer.Backspace();
                return StudioEditorAction.None;
            case ConsoleKey.Delete:
                buffer.Delete();
                return StudioEditorAction.None;
            case ConsoleKey.Enter:
                buffer.NewLine();
                return StudioEditorAction.None;
            case ConsoleKey.Tab:
                int spaces =
                    TabWidth - buffer.CursorColumn % TabWidth;
                buffer.Insert(new string(' ', spaces));
                return StudioEditorAction.None;
        }

        if (!char.IsControl(key.KeyChar))
        {
            buffer.Insert(key.KeyChar);
        }

        return StudioEditorAction.None;
    }
}
