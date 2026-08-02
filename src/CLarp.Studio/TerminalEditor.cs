using System.Text;
using CLarp.Compiler;

namespace CLarp.Studio;

public sealed class TerminalEditor
{
    private const int HeaderRows = 3;
    private const int FooterRows = 2;
    private readonly StudioWorkspace _workspace;

    public TerminalEditor(StudioWorkspace workspace)
    {
        _workspace = workspace
            ?? throw new ArgumentNullException(nameof(workspace));
    }

    public StudioEditorExit Run(StudioEditorBuffer buffer)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        try
        {
            while (true)
            {
                EditorGeometry geometry = Render(buffer);
                ConsoleKeyInfo key;
                try
                {
                    key = Console.ReadKey(intercept: true);
                }
                catch (Exception exception) when (
                    exception is IOException
                    or InvalidOperationException)
                {
                    return StudioEditorExit.BackToCommands;
                }
                StudioEditorAction action =
                    StudioEditorKeyHandler.Apply(
                        buffer,
                        key,
                        geometry.VisibleLineCount);

                switch (action)
                {
                    case StudioEditorAction.BackToCommands:
                        return StudioEditorExit.BackToCommands;

                    case StudioEditorAction.Quit:
                        if (StudioDocumentPrompt.ResolveUnsavedChanges(
                                buffer,
                                _workspace,
                                ShowOperation))
                        {
                            return StudioEditorExit.QuitApplication;
                        }

                        break;

                    case StudioEditorAction.Save:
                        ShowOperation(
                            _workspace.SaveDocument(buffer));
                        break;

                    case StudioEditorAction.Check:
                        ShowOperation(
                            _workspace.CheckDocument(buffer));
                        break;

                    case StudioEditorAction.Build:
                        ShowOperation(
                            _workspace.BuildDocument(buffer));
                        break;

                    case StudioEditorAction.Run:
                        StudioTerminal.PrepareInteractiveExecutionScreen();
                        StudioOperationResult runResult =
                            _workspace.RunDocument(
                                buffer,
                                inheritConsole: true);
                        StudioTerminal.ShowResult(
                            runResult,
                            streamsAlreadyWritten: true);
                        WaitForReturnToEditor();
                        break;

                    case StudioEditorAction.Help:
                        ShowHelp();
                        break;
                }
            }
        }
        finally
        {
            TrySetCursorVisible(true);
            Console.ResetColor();
        }
    }

    private static EditorGeometry Render(
        StudioEditorBuffer buffer)
    {
        EditorGeometry geometry = EditorGeometry.Read(buffer.LineCount);
        buffer.EnsureCursorVisible(
            geometry.VisibleLineCount,
            geometry.VisibleColumnCount);

        TrySetCursorVisible(false);
        Console.Clear();

        string dirty = buffer.IsDirty ? " * NÃO SALVO" : " • salvo";
        WriteRow(
            0,
            geometry,
            $" C LARP EDITOR • {ProductInfo.Version} ",
            TerminalTheme.Primary);
        WriteRow(
            1,
            geometry,
            " " + buffer.FilePath
                + dirty
                + $" | Ln {buffer.CursorLine + 1}, "
                + $"Col {buffer.CursorColumn + 1}",
            buffer.IsDirty
                ? TerminalTheme.Warning
                : TerminalTheme.Accent);
        WriteRow(
            2,
            geometry,
            new string('─', geometry.Width),
            TerminalTheme.Secondary);

        for (int row = 0; row < geometry.VisibleLineCount; row++)
        {
            int lineIndex = buffer.TopLine + row;
            string text;
            if (lineIndex < buffer.LineCount)
            {
                string prefix =
                    (lineIndex + 1).ToString()
                        .PadLeft(geometry.LineNumberWidth)
                    + " │ ";
                string content = ClipForDisplay(
                    buffer.Lines[lineIndex],
                    buffer.LeftColumn,
                    geometry.VisibleColumnCount);
                text = prefix + content;
            }
            else
            {
                text = "~".PadLeft(
                    geometry.LineNumberWidth + 2);
            }

            WriteRow(
                HeaderRows + row,
                geometry,
                text,
                lineIndex == buffer.CursorLine
                    ? TerminalTheme.Accent
                    : TerminalTheme.Muted);
        }

        int separatorRow =
            HeaderRows + geometry.VisibleLineCount;
        WriteRow(
            separatorRow,
            geometry,
            new string('─', geometry.Width),
            TerminalTheme.Secondary);
        WriteRow(
            separatorRow + 1,
            geometry,
            " Ctrl+S Salvar  F6 Verificar  F7 Compilar  "
                + "F5 Executar  F8/Esc Comandos  Ctrl+Q Sair ",
            TerminalTheme.Primary);

        int cursorRow =
            HeaderRows + buffer.CursorLine - buffer.TopLine;
        int cursorColumn =
            geometry.PrefixWidth
            + DisplayWidth(
                buffer.Lines[buffer.CursorLine],
                buffer.LeftColumn,
                buffer.CursorColumn);
        cursorRow = Math.Clamp(
            cursorRow,
            0,
            geometry.Height - 1);
        cursorColumn = Math.Clamp(
            cursorColumn,
            0,
            geometry.Width - 1);
        try
        {
            Console.SetCursorPosition(cursorColumn, cursorRow);
            TrySetCursorVisible(true);
        }
        catch (Exception exception) when (
            exception is IOException
            or ArgumentOutOfRangeException)
        {
            TrySetCursorVisible(true);
        }

        return geometry;
    }

    private static void ShowOperation(
        StudioOperationResult result)
    {
        Console.Clear();
        TrySetCursorVisible(true);
        StudioTerminal.ShowResult(result);
        WaitForReturnToEditor();
    }

    private static void WaitForReturnToEditor()
    {
        Console.WriteLine();
        Console.ForegroundColor = TerminalTheme.Muted;
        Console.Write(
            "Pressione qualquer tecla para voltar ao editor...");
        Console.ResetColor();
        Console.ReadKey(intercept: true);
    }

    private static void ShowHelp()
    {
        Console.Clear();
        TrySetCursorVisible(true);
        Console.ForegroundColor = TerminalTheme.Primary;
        Console.WriteLine("EDITOR C LARP — AJUDA");
        Console.ResetColor();
        Console.WriteLine();
        Console.WriteLine("Digite normalmente para escrever código.");
        Console.WriteLine("Enter cria uma linha; Backspace/Delete apagam.");
        Console.WriteLine(
            "Setas, Home, End, PageUp e PageDown movem o cursor.");
        Console.WriteLine("Tab insere espaços até a próxima coluna de 4.");
        Console.WriteLine();
        Console.WriteLine("Ctrl+S  salva em UTF-8");
        Console.WriteLine("F6      verifica o buffer sem salvar");
        Console.WriteLine("F7      salva e gera o executável");
        Console.WriteLine("F5      salva, compila e executa");
        Console.WriteLine(
            "F8/Esc  volta aos comandos sem perder o documento");
        Console.WriteLine("Ctrl+Q  encerra com proteção contra perda");
        Console.WriteLine();
        Console.ForegroundColor = TerminalTheme.Muted;
        Console.Write(
            "Pressione qualquer tecla para voltar ao editor...");
        Console.ResetColor();
        Console.ReadKey(intercept: true);
    }

    private static void WriteRow(
        int row,
        EditorGeometry geometry,
        string text,
        ConsoleColor color)
    {
        if (row < 0 || row >= geometry.Height)
        {
            return;
        }

        string fitted = FitForDisplay(text, geometry.Width);
        try
        {
            Console.SetCursorPosition(0, row);
            Console.ForegroundColor = color;
            Console.Write(fitted);
            Console.ResetColor();
        }
        catch (Exception exception) when (
            exception is IOException
            or ArgumentOutOfRangeException)
        {
            // A próxima renderização consulta novamente o tamanho.
        }
    }

    private static string ClipForDisplay(
        string text,
        int start,
        int maximumWidth)
    {
        start = ClampToRuneBoundary(
            text,
            Math.Clamp(start, 0, text.Length));
        string tail = text[start..];
        var expanded = new StringBuilder(tail.Length);
        int displayColumn = 0;
        foreach (Rune rune in tail.EnumerateRunes())
        {
            if (rune.Value == '\t')
            {
                int spaces = 4 - displayColumn % 4;
                expanded.Append(' ', spaces);
                displayColumn += spaces;
            }
            else if (IsTerminalControl(rune))
            {
                expanded.Append('·');
                displayColumn++;
            }
            else
            {
                expanded.Append(rune.ToString());
                displayColumn++;
            }

            if (displayColumn >= maximumWidth)
            {
                break;
            }
        }

        return FitForDisplay(
            expanded.ToString(),
            maximumWidth,
            pad: false);
    }

    private static int DisplayWidth(
        string text,
        int start,
        int end)
    {
        start = Math.Clamp(start, 0, text.Length);
        end = Math.Clamp(end, start, text.Length);
        int width = 0;
        foreach (Rune rune in text[start..end].EnumerateRunes())
        {
            width += rune.Value == '\t'
                ? 4 - width % 4
                : 1;
        }

        return width;
    }

    private static bool IsTerminalControl(Rune rune) =>
        rune.Value is >= 0 and < 0x20
            or >= 0x7F and <= 0x9F;

    private static string FitForDisplay(
        string text,
        int width,
        bool pad = true)
    {
        if (width <= 0)
        {
            return "";
        }

        var builder = new StringBuilder(width);
        int count = 0;
        foreach (Rune rune in text.EnumerateRunes())
        {
            if (count >= width)
            {
                break;
            }

            builder.Append(rune.ToString());
            count++;
        }

        if (pad && count < width)
        {
            builder.Append(' ', width - count);
        }

        return builder.ToString();
    }

    private static int ClampToRuneBoundary(string text, int index)
    {
        if (index > 0
            && index < text.Length
            && char.IsLowSurrogate(text[index])
            && char.IsHighSurrogate(text[index - 1]))
        {
            return index - 1;
        }

        return index;
    }

    private static void TrySetCursorVisible(bool value)
    {
        try
        {
            Console.CursorVisible = value;
        }
        catch (IOException)
        {
        }
    }

    private sealed record EditorGeometry(
        int Width,
        int Height,
        int LineNumberWidth,
        int PrefixWidth,
        int VisibleLineCount,
        int VisibleColumnCount)
    {
        public static EditorGeometry Read(int lineCount)
        {
            int windowWidth;
            int windowHeight;
            try
            {
                windowWidth = Console.WindowWidth;
                windowHeight = Console.WindowHeight;
            }
            catch (IOException)
            {
                windowWidth = 80;
                windowHeight = 25;
            }

            int width = Math.Max(1, windowWidth - 1);
            int height = Math.Max(1, windowHeight);
            int lineNumberWidth = Math.Max(
                3,
                lineCount.ToString().Length);
            int prefixWidth = lineNumberWidth + 3;
            int visibleLines = Math.Max(
                1,
                height - HeaderRows - FooterRows);
            int visibleColumns = Math.Max(
                1,
                width - prefixWidth);
            return new EditorGeometry(
                width,
                height,
                lineNumberWidth,
                prefixWidth,
                visibleLines,
                visibleColumns);
        }
    }
}
