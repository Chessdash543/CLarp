using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;

namespace CLarp.TerminalHarness;

internal static partial class Program
{
    private const string OperationPrompt =
        "Pressione qualquer tecla para voltar ao editor";
    private const string EditorFooter =
        "Ctrl+S Salvar  F6 Verificar  F7 Compilar  F5 Executar";
    private const string CommandPrompt = "clarp> ";
    private const string BackToCommandsSequence = "\u001b[19~";
    private const string LarpFetchLogo = "#####   C LARP   ######";
    private const string PurpleThemeStatus = "Tema:        roxo";
    private const string CurrentPurpleTheme = "* roxo (atual)";
    private const string Comment = "// validado pelo Windows ConPTY";
    private const string UnsavedEdit =
        "// alteracao descartada pelo harness";

    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        HarnessOptions? options;
        try
        {
            options = HarnessOptions.Parse(args);
        }
        catch (ArgumentException exception)
        {
            Console.Error.WriteLine($"erro de uso: {exception.Message}");
            ShowUsage();
            return 2;
        }

        if (options is null)
        {
            ShowUsage();
            return 2;
        }

        if (!OperatingSystem.IsWindows())
        {
            Console.Error.WriteLine(
                "erro: o teste requer Windows 10 1809 ou posterior "
                + "com suporte a ConPTY.");
            return 2;
        }

        string executablePath;
        try
        {
            executablePath = Path.GetFullPath(options.ExecutablePath);
        }
        catch (Exception exception) when (
            exception is ArgumentException
            or NotSupportedException
            or PathTooLongException)
        {
            Console.Error.WriteLine(
                $"erro: caminho do clarp.exe inválido: {exception.Message}");
            return 2;
        }

        if (!File.Exists(executablePath))
        {
            Console.Error.WriteLine(
                $"erro: clarp.exe não encontrado: {executablePath}");
            return 2;
        }

        string testDirectory = Path.Combine(
            Path.GetTempPath(),
            "clarp-terminal-harness-"
                + Guid.NewGuid().ToString("N"));
        string sourcePath = Path.Combine(
            testDirectory,
            "programa_conpty.clarp");
        string nativePath = Path.ChangeExtension(sourcePath, ".exe");
        string interactiveSourcePath = Path.Combine(
            testDirectory,
            "entrada_conpty.clarp");

        Directory.CreateDirectory(testDirectory);
        File.WriteAllText(
            interactiveSourcePath,
            """
            namespace teste.entrada_conpty;
            use<std.io> as io;

            bi0 main() {
                io::write_line("Digite seu nome:");
                get str as nome = io::read_line();
                io::write_line("Digite sua idade:");
                get i32 as idade = io::read_i32();
                io::write_line("Nome recebido:");
                io::write_line(nome);
                io::write_line("Idade recebida:");
                io::write_i32(idade);
                io::write_line("");
                finish to 0;
            }
            """,
            new UTF8Encoding(false));
        Console.WriteLine("C Larp Terminal Harness (Windows ConPTY)");
        Console.WriteLine($"Executável: {executablePath}");
        Console.WriteLine($"Área temporária: {testDirectory}");
        Console.WriteLine();

        bool passed = false;
        bool cleanupCompleted = false;
        try
        {
            using var session = ConPtySession.Start(
                executablePath,
                Path.GetDirectoryName(executablePath)!,
                columns: 120,
                rows: 40);
            TimeSpan timeout = options.Timeout;

            await ExpectAsync(
                session,
                "C LARP COMPILER",
                0,
                timeout,
                "banner inicial");
            await ExpectAsync(
                session,
                CommandPrompt,
                0,
                timeout,
                "prompt inicial após o banner");
            Pass("banner e prompt interativo detectados");

            int fetchMark = session.OutputLength;
            await session.SendAsync("larpfetch roxo\r");
            await ExpectAsync(
                session,
                LarpFetchLogo,
                fetchMark,
                timeout,
                "logo do `larpfetch roxo`");
            await ExpectAfterAsync(
                session,
                CommandPrompt,
                PurpleThemeStatus,
                fetchMark,
                timeout,
                "tema roxo e retorno ao prompt após `larpfetch roxo`");
            string fetchOutput = CleanTranscript(
                session.GetOutputFrom(fetchMark));
            RequireContains(
                fetchOutput,
                LarpFetchLogo,
                "`larpfetch roxo` não exibiu a logo C Larp");
            RequireContains(
                fetchOutput,
                PurpleThemeStatus,
                "`larpfetch roxo` não confirmou `Tema: roxo`");
            Pass("`larpfetch roxo` exibiu a logo e aplicou o tema");

            int themesMark = session.OutputLength;
            await session.SendAsync("larpfetch temas\r");
            await ExpectAsync(
                session,
                CurrentPurpleTheme,
                themesMark,
                timeout,
                "tema roxo atual após `larpfetch temas`");
            await session.SendAsync("status\r");
            await ExpectAfterAsync(
                session,
                "Modo: comandos",
                CurrentPurpleTheme,
                themesMark,
                timeout,
                "probe no modo de comandos após `larpfetch temas`");
            string themesOutput = CleanTranscript(
                session.GetOutputFrom(themesMark));
            RequireContains(
                themesOutput,
                CurrentPurpleTheme,
                "`larpfetch temas` não marcou roxo como tema atual");
            RequireContains(
                themesOutput,
                CommandPrompt.TrimEnd(),
                "`larpfetch temas` não retornou ao prompt");
            Pass(
                "`larpfetch temas` marcou `roxo` como atual e retornou "
                    + "ao prompt");

            int newMark = session.OutputLength;
            await session.SendAsync(
                $"new \"{sourcePath}\"\r");
            await ExpectAsync(
                session,
                EditorFooter,
                newMark,
                timeout,
                "rodapé completo do editor após `new`");
            Pass("`new` abriu o editor real");

            int editMark = session.OutputLength;
            await session.SendAsync(Comment + "\r");
            await ExpectAsync(
                session,
                "  2 │ namespace",
                editMark,
                timeout,
                "nova linha após o comentário");
            await ExpectAfterAsync(
                session,
                EditorFooter,
                "  2 │ namespace",
                editMark,
                timeout,
                "rodapé completo após a digitação");
            Pass("texto digitado pelo pseudoterminal apareceu no editor");

            await ExerciseControlSAsync(
                session,
                timeout,
                "arquivo salvo em UTF-8");
            AssertFile(
                sourcePath,
                (string text) => text.StartsWith(
                    Comment + "\n",
                    StringComparison.Ordinal),
                "o fonte salvo não começa com o comentário digitado");
            Pass("salvamento E2E gravou o buffer em UTF-8");

            await ExerciseOperationAsync(
                session,
                "F6",
                "\u001b[17~",
                timeout,
                "Arquivo semanticamente");
            Pass("F6 verificou o buffer pela sequência VT ESC[17~");

            await ExerciseOperationAsync(
                session,
                "F7",
                "\u001b[18~",
                timeout,
                "C Larp Build");
            AssertFile(
                nativePath,
                (byte[] bytes) => bytes.Length >= 2
                    && bytes[0] == (byte)'M'
                    && bytes[1] == (byte)'Z',
                "o F7 não gerou um executável PE válido");
            Pass("F7 gerou o executável Windows pelo VT ESC[18~");

            await ExerciseOperationAsync(
                session,
                "F5",
                "\u001b[15~",
                timeout,
                "programa C Larp: entrada e saída",
                "Olá, C Larp!",
                "processo encerrado com código 0");
            Pass(
                "F5 compilou e executou no console herdado; texto `Olá` "
                + "e código 0 foram capturados");

            int dirtyMark = session.OutputLength;
            await session.SendAsync(UnsavedEdit);
            await ExpectAfterAsync(
                session,
                EditorFooter,
                UnsavedEdit,
                dirtyMark,
                timeout,
                "rodapé após criar alteração não salva");

            int dirtyWorkflowMark = session.OutputLength;
            await session.SendAsync(
                BackToCommandsSequence
                    + "close\r"
                    + "c"
                    + "close\r"
                    + "d"
                    + "status\r"
                    + $"open \"{interactiveSourcePath}\"\r");
            await ExpectAsync(
                session,
                EditorFooter,
                dirtyWorkflowMark,
                timeout,
                "editor do programa com entrada após descartar");
            string dirtyWorkflowOutput =
                CleanTranscript(
                    session.GetOutputFrom(dirtyWorkflowMark));
            RequireContains(
                dirtyWorkflowOutput,
                "Escolha: ",
                "o fluxo de fechamento não exibiu o prompt de "
                    + "alterações não salvas");
            RequireContains(
                dirtyWorkflowOutput,
                sourcePath,
                "o segundo prompt dirty não exibiu o arquivo de teste");
            Pass(
                "dirty prompt: Cancelar preservou o documento até o "
                    + "segundo fechamento");

            RequireContains(
                dirtyWorkflowOutput,
                "documento fechado",
                "Descartar não fechou o documento");
            RequireContains(
                dirtyWorkflowOutput,
                "Documento atual: nenhum",
                "status ainda aponta um documento após Descartar");
            string savedText = File.ReadAllText(
                sourcePath,
                new UTF8Encoding(false, true));
            if (savedText.Contains(
                    UnsavedEdit,
                    StringComparison.Ordinal))
            {
                throw new HarnessFailureException(
                    "Descartar gravou no disco a alteração que deveria "
                        + "ser abandonada.");
            }

            Pass("dirty prompt: Descartar fechou sem alterar o arquivo salvo");
            Pass("`status` confirmou que o documento foi fechado");

            int inputRunMark = session.OutputLength;
            await session.SendAsync("\u001b[15~");
            await ExpectAsync(
                session,
                "Digite seu nome:",
                inputRunMark,
                timeout,
                "primeiro prompt do programa C Larp");
            await session.SendAsync("Ação 🙂\r");
            await ExpectAsync(
                session,
                "Digite sua idade:",
                inputRunMark,
                timeout,
                "segundo prompt do programa C Larp");
            await session.SendAsync("27\r");
            await ExpectAsync(
                session,
                OperationPrompt,
                inputRunMark,
                timeout,
                "conclusão da execução interativa");

            string interactiveOutput =
                CleanTranscript(session.GetOutputFrom(inputRunMark));
            foreach (string expected in new[]
                     {
                         "programa C Larp: entrada e saída",
                         "Nome recebido:",
                         "Ação 🙂",
                         "Idade recebida:",
                         "27",
                         "processo encerrado com código 0",
                     })
            {
                RequireContains(
                    interactiveOutput,
                    expected,
                    "F5 interativo não produziu o texto esperado "
                        + $"`{expected}`");
            }

            Pass(
                "F5 leu texto Unicode e i32 no mesmo pseudoterminal "
                    + "do editor");

            int interactiveReturnMark = session.OutputLength;
            await session.SendAsync("\r");
            await ExpectAsync(
                session,
                EditorFooter,
                interactiveReturnMark,
                timeout,
                "retorno ao editor após a execução interativa");

            await session.SendAsync(
                BackToCommandsSequence
                    + "close\r"
                    + "quit\r");
            int exitCode = await session.WaitForExitAsync(timeout);
            if (exitCode != 0)
            {
                throw new HarnessFailureException(
                    $"clarp.exe encerrou com código {exitCode}.");
            }

            session.Dispose();
            Pass("`quit` encerrou o terminal com código 0");
            if (!options.KeepArtifacts)
            {
                DeleteTestDirectoryRequired(testDirectory);
                cleanupCompleted = true;
            }

            passed = true;
            Console.WriteLine();
            Console.WriteLine(
                "RESULTADO: APROVADO — fluxo real de edição, salvamento, "
                + "verificação, compilação, entrada e execução passou "
                + "no ConPTY.");
            return 0;
        }
        catch (EntryPointNotFoundException exception)
        {
            Console.Error.WriteLine(
                "RESULTADO: NÃO EXECUTADO — a API ConPTY não está "
                + $"disponível neste Windows: {exception.Message}");
            return 2;
        }
        catch (HarnessFailureException exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine($"RESULTADO: REPROVADO — {exception.Message}");
            if (exception.Transcript is { Length: > 0 })
            {
                Console.Error.WriteLine();
                Console.Error.WriteLine("Trecho final do terminal:");
                Console.Error.WriteLine(exception.Transcript);
            }

            return 1;
        }
        catch (Win32Exception exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine(
                "RESULTADO: REPROVADO — falha de infraestrutura ConPTY: "
                + $"{exception.Message} (Win32 {exception.NativeErrorCode}).");
            return 3;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine();
            Console.Error.WriteLine(
                $"RESULTADO: REPROVADO — falha inesperada: {exception}");
            return 3;
        }
        finally
        {
            if (options.KeepArtifacts)
            {
                Console.WriteLine(
                    $"Artefatos temporários preservados em: {testDirectory}");
            }
            else if (!cleanupCompleted)
            {
                bool removed = TryDeleteTestDirectory(testDirectory);
                Console.WriteLine(
                    passed && removed
                        ? "Artefatos temporários removidos; nada foi "
                            + "incluído na distribuição."
                        : removed
                            ? "Limpeza da área temporária concluída."
                            : "A limpeza da área temporária falhou; "
                                + "o resultado não pode ser aprovado.");
            }
            else
            {
                Console.WriteLine(
                    "Artefatos temporários removidos; nada foi "
                    + "incluído na distribuição.");
            }
        }
    }

    private static async Task ExerciseOperationAsync(
        ConPtySession session,
        string keyName,
        string vtSequence,
        TimeSpan timeout,
        params string[] expectedTexts)
    {
        int operationMark = session.OutputLength;
        await session.SendAsync(vtSequence);
        await ExpectAsync(
            session,
            OperationPrompt,
            operationMark,
            timeout,
            $"resultado de {keyName}");

        string operationOutput = session.GetOutputFrom(operationMark);
        foreach (string expectedText in expectedTexts)
        {
            RequireContains(
                operationOutput,
                expectedText,
                $"{keyName} abriu a tela de resultado, mas não produziu "
                    + $"o texto esperado `{expectedText}`");
        }

        int returnMark = session.OutputLength;
        await session.SendAsync("\r");
        await ExpectAsync(
            session,
            EditorFooter,
            returnMark,
            timeout,
            $"rodapé completo no retorno ao editor após {keyName}");
    }

    private static async Task ExerciseControlSAsync(
        ConPtySession session,
        TimeSpan timeout,
        string expectedText)
    {
        int operationMark = session.OutputLength;

        // DC3 é a codificação VT tradicional de Ctrl+S. Algumas versões
        // do ConPTY a consomem como XOFF antes de formar KEY_EVENT_RECORD.
        await session.SendAsync("\u0013");
        bool dc3Worked = await session.WaitForOutputAsync(
            OperationPrompt,
            operationMark,
            TimeSpan.FromMilliseconds(
                Math.Min(1_000, timeout.TotalMilliseconds)));
        if (!dc3Worked)
        {
            // DC1 desfaz XOFF caso o host tenha pausado a apresentação.
            await session.SendAsync("\u0011");

            int saveMark = session.OutputLength;
            await session.SendAsync(
                BackToCommandsSequence + "save\r");
            await ExpectAsync(
                session,
                expectedText,
                saveMark,
                timeout,
                "confirmação do comando `save`");
            RequireContains(
                session.GetOutputFrom(saveMark),
                expectedText,
                "o comando `save` não confirmou o salvamento");

            Console.WriteLine(
                "[INFO] Este ConPTY descartou o byte DC3 de Ctrl+S. "
                + "O salvamento E2E foi validado pelo comando `save`; "
                + "o roteamento Ctrl+S é validado pelos smoke tests.");

            int editMark = session.OutputLength;
            await session.SendAsync("edit\r");
            await ExpectAsync(
                session,
                EditorFooter,
                editMark,
                timeout,
                "retorno ao editor pelo comando `edit`");
            return;
        }

        string operationOutput = session.GetOutputFrom(operationMark);
        RequireContains(
            operationOutput,
            expectedText,
            "Ctrl+S abriu a tela de resultado, mas não confirmou "
                + $"`{expectedText}`");

        int returnMark = session.OutputLength;
        await session.SendAsync("\r");
        await ExpectAsync(
            session,
            EditorFooter,
            returnMark,
            timeout,
            "rodapé completo no retorno ao editor após Ctrl+S");
    }

    private static async Task ExpectAfterAsync(
        ConPtySession session,
        string expected,
        string anchor,
        int start,
        TimeSpan timeout,
        string description)
    {
        bool found = await session.WaitForOutputAfterAsync(
            expected,
            anchor,
            start,
            timeout);
        if (found)
        {
            return;
        }

        throw new HarnessFailureException(
            $"tempo esgotado aguardando {description}. O terminal não "
                + $"emitiu `{expected}` depois de `{anchor}`.",
            CleanTranscript(session.GetOutputTail(8_000)));
    }

    private static async Task ExpectAsync(
        ConPtySession session,
        string text,
        int start,
        TimeSpan timeout,
        string description)
    {
        bool found = await session.WaitForOutputAsync(
            text,
            start,
            timeout);
        if (found)
        {
            return;
        }

        throw new HarnessFailureException(
            $"tempo esgotado aguardando {description}. "
                + $"O terminal não emitiu `{text}`. Isso normalmente "
                + "indica que a sequência VT não foi convertida na tecla "
                + "esperada pelo ConPTY.",
            CleanTranscript(session.GetOutputTail(8_000)));
    }

    private static void AssertFile(
        string path,
        Func<string, bool> predicate,
        string failure)
    {
        if (!File.Exists(path))
        {
            throw new HarnessFailureException(
                $"{failure}. Arquivo ausente: {path}");
        }

        string text;
        try
        {
            text = new UTF8Encoding(
                encoderShouldEmitUTF8Identifier: false,
                throwOnInvalidBytes: true)
                .GetString(File.ReadAllBytes(path));
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or DecoderFallbackException)
        {
            throw new HarnessFailureException(
                $"{failure}. Não foi possível validar `{path}`: "
                    + exception.Message);
        }

        if (!predicate(text))
        {
            throw new HarnessFailureException(failure);
        }
    }

    private static void AssertFile(
        string path,
        Func<byte[], bool> predicate,
        string failure)
    {
        if (!File.Exists(path))
        {
            throw new HarnessFailureException(
                $"{failure}. Arquivo ausente: {path}");
        }

        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException)
        {
            throw new HarnessFailureException(
                $"{failure}. Não foi possível validar `{path}`: "
                    + exception.Message);
        }

        if (!predicate(bytes))
        {
            throw new HarnessFailureException(failure);
        }
    }

    private static void RequireContains(
        string text,
        string expected,
        string failure)
    {
        if (!text.Contains(expected, StringComparison.OrdinalIgnoreCase))
        {
            throw new HarnessFailureException(
                failure,
                CleanTranscript(text));
        }
    }

    internal static string CleanTranscript(string text)
    {
        string withoutOsc = OscRegex().Replace(text, "");
        string withoutCsi = CsiRegex().Replace(withoutOsc, "");
        var builder = new StringBuilder(withoutCsi.Length);
        foreach (char character in withoutCsi)
        {
            if (character is '\r' or '\n' or '\t'
                || !char.IsControl(character))
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Replace("\r", "", StringComparison.Ordinal);
    }

    private static void Pass(string message) =>
        Console.WriteLine($"[OK] {message}");

    private static void ShowUsage()
    {
        Console.WriteLine(
            "Uso: dotnet run --project tools/CLarp.TerminalHarness -- "
            + "<caminho-clarp.exe> [--timeout <segundos>] [--keep]");
        Console.WriteLine();
        Console.WriteLine(
            "O harness cria fonte e executável somente em uma pasta "
            + "temporária. Use --keep apenas para diagnóstico.");
    }

    private static void DeleteTestDirectoryRequired(string path)
    {
        if (!TryDeleteTestDirectory(path))
        {
            throw new HarnessFailureException(
                "a validação funcional passou, mas a pasta temporária "
                    + $"não pôde ser removida: {path}");
        }
    }

    private static bool TryDeleteTestDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }

            return !Directory.Exists(path);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException)
        {
            Console.Error.WriteLine(
                $"aviso: não foi possível remover `{path}`: "
                    + exception.Message);
            return false;
        }
    }

    [GeneratedRegex(@"\x1B\[[0-?]*[ -/]*[@-~]")]
    private static partial Regex CsiRegex();

    [GeneratedRegex(@"\x1B\][^\x07]*(?:\x07|\x1B\\)")]
    private static partial Regex OscRegex();
}

internal sealed class ConPtySession : IDisposable
{
    private const uint ExtendedStartupInfoPresent = 0x00080000;
    private const int StartUseStandardHandles = 0x00000100;
    private const uint StillActive = 259;
    private const uint WaitObject0 = 0;
    private const uint WaitTimeout = 258;
    private static readonly UIntPtr PseudoConsoleAttribute =
        new(0x00020016);

    private readonly FileStream _input;
    private readonly FileStream _output;
    private readonly IntPtr _pseudoConsole;
    private readonly IntPtr _process;
    private readonly Task _reader;
    private readonly StringBuilder _captured = new();
    private readonly object _captureLock = new();
    private bool _disposed;

    private ConPtySession(
        FileStream input,
        FileStream output,
        IntPtr pseudoConsole,
        IntPtr process)
    {
        _input = input;
        _output = output;
        _pseudoConsole = pseudoConsole;
        _process = process;
        _reader = Task.Run(ReadOutput);
    }

    public int OutputLength
    {
        get
        {
            lock (_captureLock)
            {
                return _captured.Length;
            }
        }
    }

    public static ConPtySession Start(
        string executablePath,
        string workingDirectory,
        short columns,
        short rows)
    {
        NativeMethods.ThrowIfFalse(
            NativeMethods.CreatePipe(
                out SafeFileHandle inputRead,
                out SafeFileHandle inputWrite,
                IntPtr.Zero,
                0),
            "CreatePipe (entrada)");
        try
        {
            NativeMethods.ThrowIfFalse(
                NativeMethods.CreatePipe(
                    out SafeFileHandle outputRead,
                    out SafeFileHandle outputWrite,
                    IntPtr.Zero,
                    0),
                "CreatePipe (saída)");
            try
            {
                int createResult = NativeMethods.CreatePseudoConsole(
                    new Coord(columns, rows),
                    inputRead,
                    outputWrite,
                    0,
                    out IntPtr pseudoConsole);
                if (createResult != 0)
                {
                    inputWrite.Dispose();
                    outputRead.Dispose();
                    Marshal.ThrowExceptionForHR(createResult);
                }

                try
                {
                    IntPtr process = StartAttachedProcess(
                        executablePath,
                        workingDirectory,
                        pseudoConsole);
                    inputRead.Dispose();
                    outputWrite.Dispose();
                    var input = new FileStream(
                        inputWrite,
                        FileAccess.Write,
                        bufferSize: 4096,
                        isAsync: false);
                    var output = new FileStream(
                        outputRead,
                        FileAccess.Read,
                        bufferSize: 4096,
                        isAsync: false);
                    return new ConPtySession(
                        input,
                        output,
                        pseudoConsole,
                        process);
                }
                catch
                {
                    NativeMethods.ClosePseudoConsole(pseudoConsole);
                    inputWrite.Dispose();
                    outputRead.Dispose();
                    throw;
                }
            }
            catch
            {
                outputWrite.Dispose();
                throw;
            }
        }
        catch
        {
            inputRead.Dispose();
            inputWrite.Dispose();
            throw;
        }
    }

    public async Task SendAsync(string input)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        byte[] bytes = Encoding.UTF8.GetBytes(input);
        await _input.WriteAsync(bytes);
        await _input.FlushAsync();
    }

    public async Task<bool> WaitForOutputAsync(
        string expected,
        int start,
        TimeSpan timeout)
    {
        int minimumStart = Math.Max(0, start);
        int searchStart = minimumStart;
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            lock (_captureLock)
            {
                if (ScanLatestCaptured(
                        expected,
                        minimumStart,
                        ref searchStart) >= 0)
                {
                    return true;
                }
            }

            if (!IsRunning())
            {
                await Task.Delay(100);
                lock (_captureLock)
                {
                    return ScanLatestCaptured(
                            expected,
                            minimumStart,
                            ref searchStart)
                        >= 0;
                }
            }

            await Task.Delay(20);
        }

        await Task.Delay(50);
        lock (_captureLock)
        {
            return ScanLatestCaptured(
                    expected,
                    minimumStart,
                    ref searchStart)
                >= 0;
        }
    }

    public async Task<bool> WaitForOutputAfterAsync(
        string expected,
        string anchor,
        int start,
        TimeSpan timeout)
    {
        int minimumStart = Math.Max(0, start);
        int anchorSearchStart = minimumStart;
        int expectedSearchStart = minimumStart;
        int lastAnchorIndex = -1;
        int lastExpectedIndex = -1;
        var watch = Stopwatch.StartNew();
        while (watch.Elapsed < timeout)
        {
            lock (_captureLock)
            {
                int anchorIndex = ScanLatestCaptured(
                    anchor,
                    minimumStart,
                    ref anchorSearchStart);
                if (anchorIndex >= 0)
                {
                    lastAnchorIndex = anchorIndex;
                }

                int expectedIndex = ScanLatestCaptured(
                    expected,
                    minimumStart,
                    ref expectedSearchStart);
                if (expectedIndex >= 0)
                {
                    lastExpectedIndex = expectedIndex;
                }

                if (lastAnchorIndex >= 0
                    && lastExpectedIndex > lastAnchorIndex)
                {
                    return true;
                }
            }

            if (!IsRunning())
            {
                await Task.Delay(100);
                break;
            }

            await Task.Delay(20);
        }

        lock (_captureLock)
        {
            int anchorIndex = ScanLatestCaptured(
                anchor,
                minimumStart,
                ref anchorSearchStart);
            if (anchorIndex >= 0)
            {
                lastAnchorIndex = anchorIndex;
            }

            int expectedIndex = ScanLatestCaptured(
                expected,
                minimumStart,
                ref expectedSearchStart);
            if (expectedIndex >= 0)
            {
                lastExpectedIndex = expectedIndex;
            }

            return lastAnchorIndex >= 0
                && lastExpectedIndex > lastAnchorIndex;
        }
    }

    private int ScanLatestCaptured(
        string expected,
        int minimumStart,
        ref int searchStart)
    {
        int capturedLength = _captured.Length;
        int latestIndex = FindLastIndex(
            _captured,
            expected,
            searchStart,
            capturedLength);
        int overlap = Math.Max(0, expected.Length - 1);
        searchStart = Math.Max(
            Math.Clamp(minimumStart, 0, capturedLength),
            capturedLength - overlap);
        return latestIndex;
    }

    private static int FindLastIndex(
        StringBuilder text,
        string expected,
        int start,
        int length)
    {
        int safeStart = Math.Clamp(start, 0, length);
        if (expected.Length == 0)
        {
            return safeStart;
        }

        int lastPossibleStart = length - expected.Length;
        int latestIndex = -1;
        for (int index = safeStart;
             index <= lastPossibleStart;
             index++)
        {
            bool matches = true;
            for (int offset = 0;
                 offset < expected.Length;
                 offset++)
            {
                char actual = text[index + offset];
                char wanted = expected[offset];
                if (actual != wanted
                    && char.ToUpperInvariant(actual)
                        != char.ToUpperInvariant(wanted))
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                latestIndex = index;
            }
        }

        return latestIndex;
    }

    public string GetOutputFrom(int start)
    {
        lock (_captureLock)
        {
            int safeStart = Math.Clamp(start, 0, _captured.Length);
            return _captured.ToString(
                safeStart,
                _captured.Length - safeStart);
        }
    }

    public string GetOutputTail(int maximumCharacters)
    {
        lock (_captureLock)
        {
            int length = Math.Min(maximumCharacters, _captured.Length);
            return _captured.ToString(
                _captured.Length - length,
                length);
        }
    }

    public async Task<int> WaitForExitAsync(TimeSpan timeout)
    {
        uint milliseconds = checked((uint)Math.Min(
            timeout.TotalMilliseconds,
            uint.MaxValue - 1));
        uint waitResult = await Task.Run(
            () => NativeMethods.WaitForSingleObject(
                _process,
                milliseconds));
        if (waitResult == WaitTimeout)
        {
            throw new HarnessFailureException(
                "clarp.exe não encerrou dentro do tempo limite.",
                Program.CleanTranscript(GetOutputTail(8_000)));
        }

        if (waitResult != WaitObject0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "WaitForSingleObject falhou");
        }

        NativeMethods.ThrowIfFalse(
            NativeMethods.GetExitCodeProcess(
                _process,
                out uint exitCode),
            "GetExitCodeProcess");
        return unchecked((int)exitCode);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            _input.Dispose();
            if (IsRunning())
            {
                NativeMethods.TerminateProcess(_process, 125);
                NativeMethods.WaitForSingleObject(_process, 2_000);
            }
        }
        finally
        {
            Task closePseudoConsole = Task.Run(
                () => NativeMethods.ClosePseudoConsole(
                    _pseudoConsole));
            if (!WaitWithoutThrow(
                    closePseudoConsole,
                    TimeSpan.FromSeconds(2)))
            {
                // Quebrar a leitura libera versões do ConPTY que ficam
                // aguardando a última atualização de quadro.
                _output.Dispose();
                _ = WaitWithoutThrow(
                    closePseudoConsole,
                    TimeSpan.FromSeconds(2));
            }
            else
            {
                _output.Dispose();
            }

            try
            {
                _reader.Wait(TimeSpan.FromSeconds(2));
            }
            catch (AggregateException)
            {
            }

            NativeMethods.CloseHandle(_process);
        }
    }

    private static bool WaitWithoutThrow(
        Task task,
        TimeSpan timeout)
    {
        try
        {
            return task.Wait(timeout);
        }
        catch (AggregateException)
        {
            return true;
        }
    }

    private bool IsRunning()
    {
        if (!NativeMethods.GetExitCodeProcess(_process, out uint exitCode))
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "GetExitCodeProcess falhou durante a sessão");
        }

        return exitCode == StillActive;
    }

    private void ReadOutput()
    {
        var decoder = new UTF8Encoding(
            encoderShouldEmitUTF8Identifier: false,
            throwOnInvalidBytes: false).GetDecoder();
        byte[] bytes = new byte[4096];
        char[] characters = new char[4096];
        try
        {
            while (true)
            {
                int read = _output.Read(bytes, 0, bytes.Length);
                if (read == 0)
                {
                    break;
                }

                decoder.Convert(
                    bytes,
                    0,
                    read,
                    characters,
                    0,
                    characters.Length,
                    flush: false,
                    out _,
                    out int charactersUsed,
                    out _);
                lock (_captureLock)
                {
                    _captured.Append(characters, 0, charactersUsed);
                }
            }
        }
        catch (Exception exception) when (
            _disposed
            && exception is IOException or ObjectDisposedException)
        {
        }
    }

    private static IntPtr StartAttachedProcess(
        string executablePath,
        string workingDirectory,
        IntPtr pseudoConsole)
    {
        nuint attributeListSize = 0;
        NativeMethods.InitializeProcThreadAttributeList(
            IntPtr.Zero,
            1,
            0,
            ref attributeListSize);
        if (attributeListSize == 0)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                "não foi possível calcular o atributo ConPTY");
        }

        IntPtr attributeList = Marshal.AllocHGlobal(
            checked((nint)attributeListSize));
        try
        {
            NativeMethods.ThrowIfFalse(
                NativeMethods.InitializeProcThreadAttributeList(
                    attributeList,
                    1,
                    0,
                    ref attributeListSize),
                "InitializeProcThreadAttributeList");
            NativeMethods.ThrowIfFalse(
                NativeMethods.UpdateProcThreadAttribute(
                    attributeList,
                    0,
                    PseudoConsoleAttribute,
                    pseudoConsole,
                    (nuint)IntPtr.Size,
                    IntPtr.Zero,
                    IntPtr.Zero),
                "UpdateProcThreadAttribute (ConPTY)");

            var startupInfo = new StartupInfoEx
            {
                StartupInfo = new StartupInfo
                {
                    Size = Marshal.SizeOf<StartupInfoEx>(),
                    Flags = StartUseStandardHandles,
                },
                AttributeList = attributeList,
            };
            var commandLine = new StringBuilder(
                $"\"{executablePath}\"");
            NativeMethods.ThrowIfFalse(
                NativeMethods.CreateProcess(
                    null,
                    commandLine,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    inheritHandles: false,
                    ExtendedStartupInfoPresent,
                    IntPtr.Zero,
                    workingDirectory,
                    ref startupInfo,
                    out ProcessInformation processInformation),
                "CreateProcessW (processo anexado ao ConPTY)");
            NativeMethods.CloseHandle(processInformation.Thread);
            return processInformation.Process;
        }
        finally
        {
            if (attributeList != IntPtr.Zero)
            {
                NativeMethods.DeleteProcThreadAttributeList(
                    attributeList);
            }

            Marshal.FreeHGlobal(attributeList);
        }
    }
}

internal sealed record HarnessOptions(
    string ExecutablePath,
    TimeSpan Timeout,
    bool KeepArtifacts)
{
    public static HarnessOptions? Parse(string[] args)
    {
        if (args.Length == 0
            || args.Any(
                argument => argument is "-h" or "--help" or "/?"))
        {
            return null;
        }

        string executablePath = args[0];
        TimeSpan timeout = TimeSpan.FromSeconds(20);
        bool keepArtifacts = false;
        for (int index = 1; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--keep":
                    keepArtifacts = true;
                    break;
                case "--timeout":
                    if (index + 1 >= args.Length
                        || !int.TryParse(
                            args[++index],
                            out int seconds)
                        || seconds is < 1 or > 300)
                    {
                        throw new ArgumentException(
                            "--timeout requer um inteiro de 1 a 300.");
                    }

                    timeout = TimeSpan.FromSeconds(seconds);
                    break;
                default:
                    throw new ArgumentException(
                        $"argumento desconhecido: {args[index]}");
            }
        }

        return new HarnessOptions(
            executablePath,
            timeout,
            keepArtifacts);
    }
}

internal sealed class HarnessFailureException : Exception
{
    public HarnessFailureException(
        string message,
        string? transcript = null)
        : base(message)
    {
        Transcript = transcript;
    }

    public string? Transcript { get; }
}

[StructLayout(LayoutKind.Sequential)]
internal readonly struct Coord(short x, short y)
{
    public readonly short X = x;
    public readonly short Y = y;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
internal struct StartupInfo
{
    public int Size;
    public string? Reserved;
    public string? Desktop;
    public string? Title;
    public int X;
    public int Y;
    public int XSize;
    public int YSize;
    public int XCountChars;
    public int YCountChars;
    public int FillAttribute;
    public int Flags;
    public short ShowWindow;
    public short Reserved2Size;
    public IntPtr Reserved2;
    public IntPtr StandardInput;
    public IntPtr StandardOutput;
    public IntPtr StandardError;
}

[StructLayout(LayoutKind.Sequential)]
internal struct StartupInfoEx
{
    public StartupInfo StartupInfo;
    public IntPtr AttributeList;
}

[StructLayout(LayoutKind.Sequential)]
internal struct ProcessInformation
{
    public IntPtr Process;
    public IntPtr Thread;
    public uint ProcessId;
    public uint ThreadId;
}

internal static class NativeMethods
{
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CreatePipe(
        out SafeFileHandle readPipe,
        out SafeFileHandle writePipe,
        IntPtr pipeAttributes,
        uint size);

    [DllImport("kernel32.dll")]
    internal static extern int CreatePseudoConsole(
        Coord size,
        SafeFileHandle input,
        SafeFileHandle output,
        uint flags,
        out IntPtr pseudoConsole);

    [DllImport("kernel32.dll")]
    internal static extern void ClosePseudoConsole(
        IntPtr pseudoConsole);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool InitializeProcThreadAttributeList(
        IntPtr attributeList,
        int attributeCount,
        int flags,
        ref nuint size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool UpdateProcThreadAttribute(
        IntPtr attributeList,
        uint flags,
        UIntPtr attribute,
        IntPtr value,
        nuint size,
        IntPtr previousValue,
        IntPtr returnSize);

    [DllImport("kernel32.dll")]
    internal static extern void DeleteProcThreadAttributeList(
        IntPtr attributeList);

    [DllImport(
        "kernel32.dll",
        EntryPoint = "CreateProcessW",
        SetLastError = true,
        CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CreateProcess(
        string? applicationName,
        StringBuilder commandLine,
        IntPtr processAttributes,
        IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles,
        uint creationFlags,
        IntPtr environment,
        string? currentDirectory,
        ref StartupInfoEx startupInfo,
        out ProcessInformation processInformation);

    [DllImport("kernel32.dll", SetLastError = true)]
    internal static extern uint WaitForSingleObject(
        IntPtr handle,
        uint milliseconds);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool GetExitCodeProcess(
        IntPtr process,
        out uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool TerminateProcess(
        IntPtr process,
        uint exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool CloseHandle(IntPtr handle);

    internal static void ThrowIfFalse(bool succeeded, string operation)
    {
        if (!succeeded)
        {
            throw new Win32Exception(
                Marshal.GetLastWin32Error(),
                operation);
        }
    }
}
