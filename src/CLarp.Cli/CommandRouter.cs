using System.Text;
using CLarp.Compiler;
using CLarp.Compiler.Backend;
using CLarp.Compiler.Corpus;
using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Execution;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Parsing;
using CLarp.Compiler.Semantics;
using CLarp.Compiler.Text;

namespace CLarp.Cli;

public static class CommandRouter
{
    public static CommandResult Execute(
        IReadOnlyList<string> arguments,
        bool inheritProgramConsole = false)
    {
        if (arguments.Count == 0)
        {
            return new CommandResult(0);
        }

        string command = arguments[0];
        return command switch
        {
            "--version" or "-V" or "version" =>
                new CommandResult(0, ProductInfo.VersionLine),

            "--help" or "-h" or "help" =>
                new CommandResult(0, HelpText()),

            "doctor" =>
                new CommandResult(0, EnvironmentDoctor.CreateReport()),

            "corpus" =>
                ExecuteCorpus(arguments),

            "emit" =>
                ExecuteEmit(arguments),

            "check" =>
                ExecuteCheck(arguments),

            "build" =>
                ExecuteBuild(arguments),

            "run" =>
                ExecuteRun(arguments, inheritProgramConsole),

            _ => new CommandResult(
                2,
                StandardError:
                    $"erro[CLI001]: comando desconhecido `{command}`."
                    + Environment.NewLine
                    + "Use `clarp --help` para listar os comandos."),
        };
    }

    public static string HelpText() =>
        $$"""
        C Larp Compiler

        Uso:
          clarp                    Abre o terminal interativo
          clarp --version          Mostra a versão
          clarp --help             Mostra esta ajuda
          clarp doctor             Verifica o ambiente
          clarp corpus validate    Valida o corpus oficial
          clarp corpus lex         Testa o lexer contra o corpus
          clarp corpus parse       Testa o parser contra o corpus
          clarp corpus semantic    Testa a semântica contra o corpus
          clarp corpus ir          Testa a IR tipada contra o corpus
          clarp corpus backend     Testa o PE32+ Windows contra o corpus
          clarp check <arquivo>    Verifica o programa completo
          clarp emit tokens <arq>  Executa o lexer e exibe os tokens
          clarp emit ast <arquivo> Executa o parser e exibe a AST
          clarp emit typed-ir <arq> Exibe a IR tipada
          clarp build <arq> [-o {{NativeHostSupport.OutputPathExample}}] Gera {{NativeHostSupport.ArtifactDescription}}
          clarp run <arquivo>      Compila e executa

        Estado:
          Compilador {{ProductInfo.Version}} • Linguagem {{ProductInfo.LanguageVersion}} • {{NativeHostSupport.TargetMoniker}}

        {{HostInvocationHint()}}
        """;

    private static CommandResult ExecuteCorpus(
        IReadOnlyList<string> arguments)
    {
        try
        {
            return ExecuteCorpusCore(arguments);
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or System.Text.Json.JsonException
            or DecoderFallbackException)
        {
            return new CommandResult(
                4,
                StandardError:
                    "erro[CLI020]: não foi possível acessar o corpus: "
                    + exception.Message);
        }
    }

    private static CommandResult ExecuteCorpusCore(
        IReadOnlyList<string> arguments)
    {
        if (arguments.Count < 2
            || arguments[1]
                is not ("validate" or "lex" or "parse" or "semantic" or "ir"
                    or "backend"))
        {
            return new CommandResult(
                2,
                StandardError:
                    "erro[CLI002]: uso esperado: "
                    + "`clarp corpus "
                    + "<validate|lex|parse|semantic|ir|backend> "
                    + "[diretório]`.");
        }

        if (arguments.Count > 3)
        {
            return new CommandResult(
                2,
                StandardError:
                    "erro[CLI002]: argumentos excedentes para "
                    + "`corpus`.");
        }

        string corpusRoot = arguments.Count == 3
            ? arguments[2]
            : ResolveDefaultCorpusRoot();
        CorpusValidationReport report = CorpusValidator.Validate(corpusRoot);
        if (!report.Success)
        {
            return new CommandResult(
                3,
                StandardError: report.ToDisplayString());
        }

        if (arguments[1] == "validate")
        {
            return new CommandResult(0, report.ToDisplayString());
        }

        if (arguments[1] == "lex")
        {
            LexicalCorpusReport lexicalReport =
                LexicalCorpusVerifier.Verify(corpusRoot);
            return lexicalReport.Success
                ? new CommandResult(0, lexicalReport.ToDisplayString())
                : new CommandResult(
                    3,
                    StandardError: lexicalReport.ToDisplayString());
        }

        if (arguments[1] == "parse")
        {
            ParserCorpusReport parserReport =
                ParserCorpusVerifier.Verify(corpusRoot);
            return parserReport.Success
                ? new CommandResult(0, parserReport.ToDisplayString())
                : new CommandResult(
                    3,
                    StandardError: parserReport.ToDisplayString());
        }

        if (arguments[1] == "semantic")
        {
            SemanticCorpusReport semanticReport =
                SemanticCorpusVerifier.Verify(corpusRoot);
            return semanticReport.Success
                ? new CommandResult(0, semanticReport.ToDisplayString())
                : new CommandResult(
                    3,
                    StandardError: semanticReport.ToDisplayString());
        }

        if (arguments[1] == "ir")
        {
            IrCorpusReport irReport =
                IrCorpusVerifier.Verify(corpusRoot);
            return irReport.Success
                ? new CommandResult(0, irReport.ToDisplayString())
                : new CommandResult(
                    3,
                    StandardError: irReport.ToDisplayString());
        }

        BackendCorpusReport backendReport =
            BackendCorpusVerifier.Verify(corpusRoot);
        return backendReport.Success
            ? new CommandResult(0, backendReport.ToDisplayString())
            : new CommandResult(
                3,
                StandardError: backendReport.ToDisplayString());
    }

    internal static string ResolveDefaultCorpusRoot()
    {
        string packagedCorpus =
            Path.Combine(AppContext.BaseDirectory, "corpus");
        return Directory.Exists(packagedCorpus)
            ? packagedCorpus
            : Path.Combine(Environment.CurrentDirectory, "corpus");
    }

    private static CommandResult ExecuteEmit(
        IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 3
            || arguments[1] is not ("tokens" or "ast" or "typed-ir"))
        {
            return new CommandResult(
                2,
                StandardError:
                    "erro[CLI003]: uso esperado: "
                    + "`clarp emit <tokens|ast|typed-ir> "
                    + "<arquivo.clarp>`.");
        }

        SourceText source;
        try
        {
            source = SourceText.Load(arguments[2]);
        }
        catch (DecoderFallbackException)
        {
            return new CommandResult(
                4,
                StandardError:
                    $"erro[CLI005]: o arquivo `{arguments[2]}` "
                    + "não contém UTF-8 válido.");
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return new CommandResult(
                4,
                StandardError:
                    $"erro[CLI004]: não foi possível ler "
                    + $"`{arguments[2]}`: {exception.Message}");
        }

        if (arguments[1] == "tokens")
        {
            LexResult lexResult = Lexer.Lex(source);
            return new CommandResult(
                lexResult.Success ? 0 : 1,
                TokenFormatter.Format(lexResult),
                lexResult.Success
                    ? ""
                    : DiagnosticFormatter.FormatAll(
                        lexResult.Diagnostics));
        }

        if (arguments[1] == "ast")
        {
            ParseResult parseResult = Parser.Parse(source);
            return new CommandResult(
                parseResult.Success ? 0 : 1,
                AstFormatter.Format(parseResult),
                parseResult.Success
                    ? ""
                    : DiagnosticFormatter.FormatAll(
                        parseResult.Diagnostics));
        }

        TypedIrResult irResult = TypedIrLowerer.Lower(source);
        if (!irResult.SemanticResult.Success)
        {
            return new CommandResult(
                1,
                "IR tipada não gerada.",
                DiagnosticFormatter.FormatAll(
                    irResult.SemanticResult.Diagnostics));
        }

        if (!irResult.Success || irResult.Program is null)
        {
            return new CommandResult(
                3,
                StandardError:
                    "erro[CLI007]: a IR gerada falhou na verificação."
                    + Environment.NewLine
                    + string.Join(
                        Environment.NewLine,
                        irResult.VerificationErrors));
        }

        return new CommandResult(
            0,
            TypedIrFormatter.Format(irResult.Program));
    }

    private static CommandResult ExecuteCheck(
        IReadOnlyList<string> arguments)
    {
        if (arguments.Count != 2)
        {
            return new CommandResult(
                2,
                StandardError:
                    "erro[CLI006]: uso esperado: "
                    + "`clarp check <arquivo.clarp>`.");
        }

        SourceText source;
        try
        {
            source = SourceText.Load(arguments[1]);
        }
        catch (DecoderFallbackException)
        {
            return new CommandResult(
                4,
                StandardError:
                    $"erro[CLI005]: o arquivo `{arguments[1]}` "
                    + "não contém UTF-8 válido.");
        }
        catch (Exception exception) when (
            exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException)
        {
            return new CommandResult(
                4,
                StandardError:
                    $"erro[CLI004]: não foi possível ler "
                    + $"`{arguments[1]}`: {exception.Message}");
        }

        SemanticAnalysisResult result =
            SemanticAnalyzer.Analyze(source);
        return new CommandResult(
            result.Success ? 0 : 1,
            SemanticFormatter.Format(result),
            result.Success
                ? ""
                : DiagnosticFormatter.FormatAll(result.Diagnostics));
    }

    private static CommandResult ExecuteBuild(
        IReadOnlyList<string> arguments)
    {
        if (arguments.Count is not (2 or 4)
            || arguments.Count == 4
            && arguments[2] != "-o")
        {
            return new CommandResult(
                2,
                StandardError:
                    "erro[CLI008]: uso esperado: "
                    + "`clarp build <arquivo.clarp> "
                    + $"[-o {NativeHostSupport.OutputPathExample}]`.");
        }

        NativeBuildResult result = NativeBuildService.BuildFile(
            arguments[1],
            arguments.Count == 4 ? arguments[3] : null);
        if (!result.Success)
        {
            return FormatBuildFailure(
                result,
                "Executável não gerado.");
        }

        return new CommandResult(
            0,
            "C Larp Build"
            + Environment.NewLine
            + "============"
            + Environment.NewLine
            + $"Entrada: {result.Source!.Path}"
            + Environment.NewLine
            + $"Saída:   {result.OutputPath}"
            + Environment.NewLine
            + $"Alvo:    {NativeHostSupport.ArtifactDescription}"
            + Environment.NewLine
            + $"Bytes:   {result.ImageSize}");
    }

    private static CommandResult ExecuteRun(
        IReadOnlyList<string> arguments,
        bool inheritProgramConsole)
    {
        if (arguments.Count != 2)
        {
            return new CommandResult(
                2,
                StandardError:
                    "erro[CLI010]: uso esperado: "
                    + "`clarp run <arquivo.clarp>`.");
        }

        NativeExecutionResult result =
            NativeExecutionService.RunFile(
                arguments[1],
                inheritConsole: inheritProgramConsole);
        CommandResult commandResult;
        if (result.Failure
            == NativeExecutionFailure.UnsupportedHost)
        {
            commandResult = new CommandResult(
                5,
                StandardError:
                    "erro[CLI011]: `run` requer Windows x64 "
                    + "ou Linux x64.");
        }
        else if (result.Failure
                 == NativeExecutionFailure.BuildRejected)
        {
            commandResult = FormatBuildFailure(
                result.Build!,
                "Programa não executado.");
        }
        else if (result.Failure
                 == NativeExecutionFailure.TemporaryStorage)
        {
            commandResult = new CommandResult(
                4,
                StandardError:
                    "erro[CLI012]: não foi possível preparar "
                    + "a execução temporária: "
                    + result.ErrorMessage);
        }
        else if (result.PolicyBlocked)
        {
            commandResult = new CommandResult(
                5,
                StandardError:
                    "erro[CLI013]: a compilação terminou, mas "
                    + "a política de Integridade de Código do Windows "
                    + "bloqueou o executável sem assinatura. "
                    + "A proteção não foi desativada.");
        }
        else if (result.Failure
                 == NativeExecutionFailure.ProcessStart)
        {
            string nativeCode = result.NativeErrorCode is null
                ? ""
                : $" Código nativo: {result.NativeErrorCode}.";
            commandResult = new CommandResult(
                5,
                StandardError:
                    "erro[CLI018]: o sistema operacional não iniciou "
                    + $"o programa: {result.ErrorMessage}"
                    + nativeCode);
        }
        else if (result.Failure == NativeExecutionFailure.Timeout)
        {
            commandResult = new CommandResult(
                124,
                result.StandardOutput,
                AppendRunDiagnostic(
                    result.StandardError,
                    "erro[CLI014]: " + result.ErrorMessage),
                WriteStreamsVerbatim: true);
        }
        else if (result.Failure
                 == NativeExecutionFailure.OutputLimit)
        {
            commandResult = new CommandResult(
                125,
                result.StandardOutput,
                AppendRunDiagnostic(
                    result.StandardError,
                    "erro[CLI015]: " + result.ErrorMessage),
                WriteStreamsVerbatim: true);
        }
        else if (result.Failure
                 == NativeExecutionFailure.StreamCapture)
        {
            commandResult = new CommandResult(
                5,
                result.StandardOutput,
                AppendRunDiagnostic(
                    result.StandardError,
                    "erro[CLI019]: " + result.ErrorMessage),
                WriteStreamsVerbatim: true);
        }
        else
        {
            commandResult = new CommandResult(
                result.ExitCode!.Value,
                result.StandardOutput,
                result.StandardError,
                WriteStreamsVerbatim: true);
        }

        return AddCleanupWarning(
            commandResult,
            result.CleanupWarning);
    }

    private static CommandResult FormatBuildFailure(
        NativeBuildResult result,
        string summary)
    {
        switch (result.Failure)
        {
            case NativeBuildFailure.InvalidInputExtension:
            case NativeBuildFailure.InputSymbolicLink:
                return new CommandResult(
                    4,
                    StandardError:
                        "erro[CLI004]: " + result.ErrorMessage);

            case NativeBuildFailure.InvalidOutputExtension:
                return new CommandResult(
                    2,
                    StandardError:
                        "erro[CLI009]: " + result.ErrorMessage);

            case NativeBuildFailure.InvalidOutputPath:
                return new CommandResult(
                    4,
                    StandardError:
                        "erro[CLI009]: caminho de saída inválido: "
                        + result.ErrorMessage);

            case NativeBuildFailure.OutputDirectoryMissing:
                return new CommandResult(
                    4,
                    StandardError:
                        "erro[CLI009]: " + result.ErrorMessage);

            case NativeBuildFailure.InputOutputCollision:
                return new CommandResult(
                    2,
                    StandardError:
                        "erro[CLI009]: " + result.ErrorMessage);

            case NativeBuildFailure.InvalidInputPath:
            case NativeBuildFailure.SourceRead:
                return new CommandResult(
                    4,
                    StandardError:
                        $"erro[CLI004]: não foi possível ler "
                        + $"`{result.InputPath}`: {result.ErrorMessage}");

            case NativeBuildFailure.SourceEncoding:
                return new CommandResult(
                    4,
                    StandardError:
                        $"erro[CLI005]: o arquivo `{result.InputPath}` "
                        + "não contém UTF-8 válido.");

            case NativeBuildFailure.FrontendRejected:
                return new CommandResult(
                    1,
                    summary,
                    DiagnosticFormatter.FormatAll(
                        result.Compilation!.IrResult.SemanticResult
                            .Diagnostics));

            case NativeBuildFailure.BackendRejected:
                return new CommandResult(
                    3,
                    summary,
                    string.Join(
                        Environment.NewLine,
                        result.Compilation!.Diagnostics));

            case NativeBuildFailure.OutputWrite:
                return new CommandResult(
                    4,
                    StandardError:
                        $"erro[CLI009]: não foi possível escrever "
                        + $"`{result.OutputPath}`: {result.ErrorMessage}");

            default:
                return new CommandResult(
                    3,
                    summary,
                    "erro[CLI017]: falha de build não classificada.");
        }
    }

    private static string HostInvocationHint() =>
        NativeHostSupport.IsWindowsX64
            ? "No PowerShell da pasta extraída, use .\\clarp.exe "
                + "no lugar de clarp."
            : NativeHostSupport.IsLinuxX64
                ? "No terminal da pasta extraída, use ./clarp "
                    + "no lugar de clarp."
                : "Este host pode analisar C Larp, mas não possui "
                    + "execução nativa compatível.";

    private static string AppendRunDiagnostic(
        string programError,
        string diagnostic)
    {
        if (programError.Length == 0)
        {
            return diagnostic + Environment.NewLine;
        }

        string separator =
            programError.EndsWith('\n') ? "" : Environment.NewLine;
        return programError
            + separator
            + diagnostic
            + Environment.NewLine;
    }

    private static CommandResult AddCleanupWarning(
        CommandResult result,
        string warning)
    {
        if (warning.Length == 0)
        {
            return result;
        }

        string diagnostic = "aviso[CLI016]: " + warning;
        string standardError = result.WriteStreamsVerbatim
            ? AppendRunDiagnostic(
                result.StandardError,
                diagnostic)
            : result.StandardError.Length == 0
                ? diagnostic
                : result.StandardError
                    + Environment.NewLine
                    + Environment.NewLine
                    + diagnostic;
        return result with { StandardError = standardError };
    }
}
