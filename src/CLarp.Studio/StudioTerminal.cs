using System.Text;
using CLarp.Compiler.Execution;

namespace CLarp.Studio;

public sealed class StudioTerminal
{
    private readonly StudioWorkspace _workspace;
    private StudioEditorBuffer? _document;
    private bool _enterEditor;

    public StudioTerminal(StudioWorkspace? workspace = null)
    {
        _workspace = workspace ?? new StudioWorkspace();
    }

    internal StudioEditorBuffer? CurrentDocument => _document;

    public int Run()
    {
        using WindowsConsoleInputMode inputMode =
            WindowsConsoleInputMode.Enter();
        using UnixConsoleInputMode unixInputMode =
            UnixConsoleInputMode.Enter();
        return RunCore();
    }

    private int RunCore()
    {
        TrySetConsoleTitle();
        Render();

        while (true)
        {
            if (_enterEditor && _document is not null)
            {
                _enterEditor = false;
                StudioEditorExit editorExit =
                    new TerminalEditor(_workspace).Run(_document);
                if (editorExit == StudioEditorExit.QuitApplication)
                {
                    return 0;
                }

                Console.Clear();
                Render();
                continue;
            }

            Console.ForegroundColor = TerminalTheme.Primary;
            Console.Write("clarp> ");
            Console.ResetColor();

            InputResult input;
            try
            {
                input = ReadInput();
            }
            catch (Exception exception) when (
                exception is IOException
                or InvalidOperationException)
            {
                return 0;
            }
            Console.WriteLine();
            if (input.Shortcut != StudioShortcut.None)
            {
                if (!ExecuteShortcut(input.Shortcut))
                {
                    return 0;
                }

                continue;
            }

            string command = input.Command.Trim();
            if (command.Length == 0)
            {
                continue;
            }

            if (!ExecuteCommand(command))
            {
                return 0;
            }
        }
    }

    private void Render()
    {
        Console.ForegroundColor = TerminalTheme.Primary;
        Console.WriteLine(StudioBanner.Render());
        Console.ResetColor();
        Console.WriteLine();
        ShowStatus();
        Console.WriteLine();
        Console.ForegroundColor = TerminalTheme.Muted;
        Console.WriteLine(
            "Ctrl+N cria um código; Ctrl+O abre e entra no editor.");
        Console.WriteLine(
            "Dentro do editor: Ctrl+S salva, F6 verifica, "
            + "F7 compila e F5 executa.");
        Console.WriteLine(
            "Digite `larpfetch` para ver a logo, especificações e temas.");
        Console.ResetColor();
        Console.WriteLine();
    }

    private InputResult ReadInput()
    {
        var text = new StringBuilder();
        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);
            StudioShortcut shortcut = StudioKeyBindings.Map(key);
            if (StudioKeyBindings.ShouldActivate(
                    shortcut,
                    text.Length))
            {
                return new InputResult(text.ToString(), shortcut);
            }

            if (key.Key == ConsoleKey.Enter)
            {
                return new InputResult(text.ToString());
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (text.Length > 0)
                {
                    text.Length--;
                    Console.Write("\b \b");
                }

                continue;
            }

            if (key.Key == ConsoleKey.Escape)
            {
                while (text.Length > 0)
                {
                    text.Length--;
                    Console.Write("\b \b");
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                text.Append(key.KeyChar);
                Console.Write(key.KeyChar);
            }
        }
    }

    internal bool ExecuteShortcut(StudioShortcut shortcut)
    {
        StudioCommandKind kind =
            StudioActionRouter.FromShortcut(shortcut);
        return ExecuteRequest(
            new StudioCommandRequest(kind),
            promptForPath:
                kind is StudioCommandKind.New
                    or StudioCommandKind.Open);
    }

    internal bool ExecuteCommand(string command)
    {
        StudioCommandRequest request =
            StudioCommandParser.Parse(command);
        return ExecuteRequest(request, promptForPath: false);
    }

    private bool ExecuteRequest(
        StudioCommandRequest request,
        bool promptForPath)
    {
        switch (request.Kind)
        {
            case StudioCommandKind.Empty:
                return true;

            case StudioCommandKind.Quit:
                if (!RejectArgument(request))
                {
                    return true;
                }

                return !ResolveUnsavedChanges();

            case StudioCommandKind.Help:
                if (RejectArgument(request))
                {
                    ShowInteractiveHelp();
                }

                return true;

            case StudioCommandKind.Clear:
                if (RejectArgument(request))
                {
                    Console.Clear();
                    Render();
                }

                return true;

            case StudioCommandKind.Status:
                if (RejectArgument(request))
                {
                    ShowStatus();
                }

                return true;

            case StudioCommandKind.LarpFetch:
                if (request.Argument.Equals(
                        "temas",
                        StringComparison.OrdinalIgnoreCase)
                    || request.Argument.Equals(
                        "themes",
                        StringComparison.OrdinalIgnoreCase))
                {
                    StudioLarpFetch.ShowThemes();
                    return true;
                }

                if (request.Argument.Length > 0
                    && !TerminalTheme.TryApply(
                        request.Argument,
                        out _))
                {
                    ShowError(
                        $"tema desconhecido: `{request.Argument}`. "
                        + "Use `larpfetch temas`.");
                    return true;
                }

                StudioLarpFetch.Render(_document);
                return true;

            case StudioCommandKind.New:
                string? newPath = ReadPath(
                    request.Argument,
                    "Novo arquivo .clarp: ",
                    promptForPath);
                if (newPath is null
                    || !ResolveUnsavedChanges())
                {
                    return true;
                }

                StudioOperationResult created =
                    _workspace.CreateDocument(
                        newPath,
                        out StudioEditorBuffer? newDocument);
                ShowResult(created);
                if (created.Completed)
                {
                    _document = newDocument;
                    _enterEditor = true;
                }

                return true;

            case StudioCommandKind.Open:
                string? openPath = ReadPath(
                    request.Argument,
                    "Abrir arquivo .clarp: ",
                    promptForPath);
                if (openPath is null
                    || !ResolveUnsavedChanges())
                {
                    return true;
                }

                StudioOperationResult opened =
                    _workspace.OpenDocument(
                        openPath,
                        out StudioEditorBuffer? openedDocument);
                ShowResult(opened);
                if (opened.Completed)
                {
                    _document = openedDocument;
                    _enterEditor = true;
                }

                return true;

            case StudioCommandKind.Edit:
                if (!RejectArgument(request))
                {
                    return true;
                }

                if (_document is null)
                {
                    ShowError(
                        "nenhum documento carregado. "
                        + "Use `new` ou `open`.");
                }
                else
                {
                    _enterEditor = true;
                }

                return true;

            case StudioCommandKind.Save:
                if (_document is null)
                {
                    ShowError(
                        "nenhum documento carregado para salvar.");
                }
                else
                {
                    ShowResult(
                        request.Argument.Length == 0
                            ? _workspace.SaveDocument(_document)
                            : _workspace.SaveDocumentAs(
                                _document,
                                request.Argument));
                }

                return true;

            case StudioCommandKind.Close:
                if (!RejectArgument(request))
                {
                    return true;
                }

                if (_document is null)
                {
                    ShowError("nenhum documento carregado.");
                    return true;
                }

                if (ResolveUnsavedChanges())
                {
                    _document = null;
                    _workspace.CloseDocument();
                    Console.WriteLine("documento fechado.");
                }

                return true;

            case StudioCommandKind.Check:
                if (!RejectArgument(request))
                {
                    return true;
                }

                ShowResult(
                    _document is null
                        ? _workspace.Check()
                        : _workspace.CheckDocument(_document));
                return true;

            case StudioCommandKind.Build:
                ShowResult(
                    _document is null
                        ? _workspace.Build(
                            request.Argument.Length == 0
                                ? null
                                : request.Argument)
                        : _workspace.BuildDocument(
                            _document,
                            request.Argument.Length == 0
                                ? null
                                : request.Argument));
                return true;

            case StudioCommandKind.Run:
                if (!RejectArgument(request))
                {
                    return true;
                }

                PrepareInteractiveExecutionScreen();
                ShowResult(
                    _document is null
                        ? _workspace.Run(inheritConsole: true)
                        : _workspace.RunDocument(
                            _document,
                            inheritConsole: true),
                    streamsAlreadyWritten: true);
                return true;

            default:
                ShowError(
                    $"comando desconhecido: `{request.OriginalText}`. "
                    + "Digite `help`.");
                return true;
        }
    }

    private string? ReadPath(
        string argument,
        string prompt,
        bool promptForPath)
    {
        if (!string.IsNullOrWhiteSpace(argument))
        {
            return argument;
        }

        if (Console.IsInputRedirected && !promptForPath)
        {
            ShowError("informe o caminho do arquivo depois do comando.");
            return null;
        }

        Console.Write(prompt);
        string value = Console.ReadLine() ?? "";
        if (string.IsNullOrWhiteSpace(value))
        {
            ShowError("operação cancelada: nenhum caminho informado.");
            return null;
        }

        return value;
    }

    private bool ResolveUnsavedChanges() =>
        StudioDocumentPrompt.ResolveUnsavedChanges(
            _document,
            _workspace,
            ShowResult);

    private bool RejectArgument(StudioCommandRequest request)
    {
        if (request.Argument.Length == 0)
        {
            return true;
        }

        ShowError(
            $"`{request.OriginalText}` possui argumentos excedentes.");
        return false;
    }

    private void ShowStatus()
    {
        Console.WriteLine("Modo: comandos");
        Console.Write("Documento atual: ");
        Console.ForegroundColor = TerminalTheme.Accent;
        Console.WriteLine(
            _document?.FilePath
            ?? _workspace.CurrentFile
            ?? "nenhum");
        Console.ResetColor();

        if (_document is not null)
        {
            Console.Write("Estado: ");
            Console.ForegroundColor = _document.IsDirty
                ? TerminalTheme.Warning
                : TerminalTheme.Success;
            Console.WriteLine(
                _document.IsDirty
                    ? "alterações não salvas"
                    : "salvo");
            Console.ResetColor();
        }
    }

    private static void ShowInteractiveHelp()
    {
        Console.WriteLine("Comandos do terminal C Larp:");
        Console.WriteLine(
            "  new [arquivo.clarp]   Cria um código com modelo inicial");
        Console.WriteLine(
            "  open [arquivo.clarp]  Abre o arquivo diretamente no editor");
        Console.WriteLine(
            "  edit                  Volta ao documento carregado");
        Console.WriteLine(
            "  save [novo.clarp]     Salva ou escolhe um novo caminho");
        Console.WriteLine(
            "  close                 Fecha com proteção contra perda");
        Console.WriteLine(
            "  check                 Verifica o buffer atual");
        Console.WriteLine(
            $"  build [{NativeHostSupport.OutputPathExample}]"
            + $"     Salva e gera {NativeHostSupport.ArtifactDescription}");
        Console.WriteLine(
            "  run                   Salva, compila e executa");
        Console.WriteLine(
            "  status                Mostra documento e estado");
        Console.WriteLine(
            "  larpfetch [tema]      Mostra logo/especificações e muda cores");
        Console.WriteLine(
            "  larpfetch temas       Lista os temas disponíveis");
        Console.WriteLine("  clear                 Limpa a tela");
        Console.WriteLine("  help                  Mostra esta ajuda");
        Console.WriteLine("  quit                  Encerra com proteção contra perda");
        Console.WriteLine();
        Console.WriteLine(
            "Atalhos: Ctrl+N novo, Ctrl+O abrir, Ctrl+E editar, "
            + "Ctrl+S salvar, F6 verificar, F7 compilar, "
            + "F5 executar, F1 ajuda, Ctrl+L limpar e Ctrl+Q sair.");
        Console.WriteLine(
            "O editor integrado escreve código no próprio terminal. "
            + "Esta versão ainda não possui depurador.");
    }

    private static void TrySetConsoleTitle()
    {
        try
        {
            Console.Title = "C Larp Compiler";
        }
        catch (Exception exception) when (
            exception is IOException
            or InvalidOperationException
            or PlatformNotSupportedException)
        {
            // Alguns terminais Unix não expõem um título alterável.
        }
    }

    internal static void ShowResult(StudioOperationResult result) =>
        ShowResult(result, streamsAlreadyWritten: false);

    internal static void ShowResult(
        StudioOperationResult result,
        bool streamsAlreadyWritten)
    {
        if (result.IsProgramExecution)
        {
            if (!streamsAlreadyWritten)
            {
                Console.ForegroundColor = TerminalTheme.Secondary;
                Console.WriteLine("── saída do programa ──");
                Console.ResetColor();
            }

            if (!streamsAlreadyWritten
                && result.StandardOutput.Length > 0)
            {
                Console.Out.Write(result.StandardOutput);
                EnsureLineBoundary(result.StandardOutput);
            }

            if (result.StandardError.Length > 0)
            {
                Console.ForegroundColor = TerminalTheme.Error;
                Console.Error.Write(result.StandardError);
                EnsureErrorLineBoundary(result.StandardError);
                Console.ResetColor();
            }

            if (streamsAlreadyWritten)
            {
                Console.WriteLine();
            }

            Console.ForegroundColor = result.Succeeded
                ? TerminalTheme.Success
                : result.Completed
                    ? TerminalTheme.Warning
                    : TerminalTheme.Error;
            Console.WriteLine(
                result.ProgramExitCode is null
                    ? "execução não concluída"
                    : $"processo encerrado com código "
                        + result.ProgramExitCode.Value);
            Console.ResetColor();
            return;
        }

        if (result.StandardOutput.Length > 0)
        {
            Console.ForegroundColor = result.Completed
                ? TerminalTheme.Success
                : TerminalTheme.Accent;
            Console.WriteLine(result.StandardOutput);
            Console.ResetColor();
        }

        if (result.StandardError.Length > 0)
        {
            ShowError(result.StandardError);
        }
    }

    internal static void PrepareInteractiveExecutionScreen()
    {
        Console.Clear();
        Console.ForegroundColor = TerminalTheme.Secondary;
        Console.WriteLine("── programa C Larp: entrada e saída ──");
        Console.ResetColor();
        Console.WriteLine();
    }

    private static void ShowError(string message)
    {
        Console.ForegroundColor = TerminalTheme.Error;
        Console.Error.WriteLine(
            $"erro: {SanitizeDiagnosticText(message)}");
        Console.ResetColor();
    }

    private static string SanitizeDiagnosticText(string text)
    {
        var sanitized = new StringBuilder(text.Length);
        foreach (Rune rune in text.EnumerateRunes())
        {
            bool preservedWhitespace =
                rune.Value is '\r' or '\n' or '\t';
            bool terminalControl =
                rune.Value is >= 0 and < 0x20
                    or >= 0x7F and <= 0x9F;
            sanitized.Append(
                terminalControl && !preservedWhitespace
                    ? "·"
                    : rune.ToString());
        }

        return sanitized.ToString();
    }

    private static void EnsureLineBoundary(string text)
    {
        if (!text.EndsWith('\n'))
        {
            Console.Out.WriteLine();
        }
    }

    private static void EnsureErrorLineBoundary(string text)
    {
        if (!text.EndsWith('\n'))
        {
            Console.Error.WriteLine();
        }
    }

    private sealed record InputResult(
        string Command,
        StudioShortcut Shortcut = StudioShortcut.None);
}
