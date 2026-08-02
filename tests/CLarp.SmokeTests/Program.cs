using System.Text;
using System.Text.Json;
using System.Runtime.InteropServices;
using CLarp.Cli;
using CLarp.Compiler;
using CLarp.Compiler.Backend;
using CLarp.Compiler.Corpus;
using CLarp.Compiler.Execution;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Parsing;
using CLarp.Compiler.Semantics;
using CLarp.Compiler.Syntax;
using CLarp.Compiler.Text;
using CLarp.Studio;

namespace CLarp.SmokeTests;

public static class Program
{
    private static int _passed;
    private static int _failed;

    public static int Main()
    {
        Run("version_has_product_and_version", VersionHasProductAndVersion);
        Run("help_lists_foundation_commands", HelpListsFoundationCommands);
        Run("doctor_reports_environment", DoctorReportsEnvironment);
        Run("unknown_command_is_error", UnknownCommandIsError);
        Run("banner_contains_title_and_shortcuts", BannerContainsTitleAndShortcuts);
        Run("banner_has_consistent_width", BannerHasConsistentWidth);
        Run("official_corpus_is_structurally_valid", OfficialCorpusIsValid);
        Run("corpus_command_reports_case_counts", CorpusCommandReportsCounts);
        Run("corpus_command_uses_default_directory", CorpusCommandUsesDefaultDirectory);
        Run("corpus_command_handles_invalid_path", CorpusCommandHandlesInvalidPath);
        Run("missing_corpus_is_rejected", MissingCorpusIsRejected);
        Run("invalid_corpus_command_is_rejected", InvalidCorpusCommandIsRejected);
        Run("lexer_recognizes_complete_vocabulary", LexerRecognizesVocabulary);
        Run("lexer_decodes_literal_values", LexerDecodesLiteralValues);
        Run("lexer_handles_arbitrary_precision_integer", LexerHandlesBigInteger);
        Run("lexer_tracks_crlf_line_and_column", LexerTracksCrlfPosition);
        Run("lexer_recovers_after_bad_character", LexerRecoversAfterBadCharacter);
        Run("lexer_reports_surrogate_pair_once", LexerReportsSurrogatePairOnce);
        Run("source_text_accepts_utf8_bom", SourceTextAcceptsUtf8Bom);
        Run("lexer_matches_entire_corpus_contract", LexerMatchesCorpusContract);
        Run("lexical_corpus_report_has_no_divergence", LexicalCorpusHasNoDivergence);
        Run("lexer_is_total_for_deterministic_fuzz", LexerIsTotalForFuzz);
        Run("emit_tokens_reports_valid_source", EmitTokensReportsValidSource);
        Run("emit_tokens_reports_lexical_error", EmitTokensReportsLexicalError);
        Run("emit_tokens_rejects_missing_file", EmitTokensRejectsMissingFile);
        Run("emit_tokens_rejects_invalid_utf8", EmitTokensRejectsInvalidUtf8);
        Run("corpus_lex_command_reports_conformance", CorpusLexReportsConformance);
        Run("parser_corpus_report_has_no_divergence", ParserCorpusHasNoDivergence);
        Run("parser_respects_binary_precedence", ParserRespectsPrecedence);
        Run("parser_uses_left_associativity", ParserUsesLeftAssociativity);
        Run("parser_binds_unary_before_binary", ParserBindsUnaryFirst);
        Run("parser_builds_member_call_expression", ParserBuildsMemberCall);
        Run("parser_builds_function_parameters", ParserBuildsParameters);
        Run("parser_marks_missing_tokens", ParserMarksMissingTokens);
        Run("parser_recovers_after_unexpected_statement", ParserRecoversUnexpected);
        Run("parser_is_total_for_deterministic_fuzz", ParserIsTotalForFuzz);
        Run("ast_formatter_is_deterministic", AstFormatterIsDeterministic);
        Run("emit_ast_reports_valid_source", EmitAstReportsValidSource);
        Run("emit_ast_reports_syntax_error", EmitAstReportsSyntaxError);
        Run("corpus_parse_command_reports_conformance", CorpusParseReportsConformance);
        Run("semantic_corpus_report_has_no_divergence", SemanticCorpusHasNoDivergence);
        Run("semantic_model_records_function_and_types", SemanticModelRecordsTypes);
        Run("semantic_accepts_both_branches_initializing", SemanticAcceptsBranchMerge);
        Run("semantic_rejects_single_branch_initializing", SemanticRejectsPartialInit);
        Run("semantic_rejects_loop_only_initializing", SemanticRejectsLoopInit);
        Run("semantic_accepts_simple_assignment_initializing", SemanticAcceptsAssignmentInit);
        Run("semantic_uses_only_continuing_branch_state", SemanticUsesContinuingBranch);
        Run("semantic_proves_both_branches_return", SemanticProvesBranchReturn);
        Run("semantic_rejects_partial_return", SemanticRejectsPartialReturn);
        Run("semantic_checks_builtin_argument_type", SemanticChecksBuiltinArgument);
        Run("semantic_accepts_input_builtins", SemanticAcceptsInputBuiltins);
        Run("semantic_rejects_input_builtin_arguments", SemanticRejectsInputBuiltinArguments);
        Run("semantic_reports_unknown_function", SemanticReportsUnknownFunction);
        Run("semantic_accepts_i32_minimum", SemanticAcceptsI32Minimum);
        Run("semantic_is_total_for_generated_programs", SemanticIsTotalForGeneratedPrograms);
        Run("check_command_accepts_valid_source", CheckAcceptsValidSource);
        Run("check_command_reports_semantic_error", CheckReportsSemanticError);
        Run("check_command_preserves_frontend_error", CheckPreservesFrontendError);
        Run("corpus_semantic_command_reports_conformance", CorpusSemanticReportsConformance);
        Run("ir_corpus_has_no_divergence", IrCorpusHasNoDivergence);
        Run("typed_ir_formats_minimal_program_exactly", TypedIrFormatsMinimalProgram);
        Run("typed_ir_lowers_arithmetic_precedence", TypedIrLowersArithmetic);
        Run("typed_ir_preserves_short_circuit_logic", TypedIrPreservesShortCircuit);
        Run("typed_ir_lowers_if_else_to_blocks", TypedIrLowersIfElse);
        Run("typed_ir_lowers_while_to_blocks", TypedIrLowersWhile);
        Run("typed_ir_lowers_for_and_continue", TypedIrLowersForContinue);
        Run("typed_ir_lowers_compound_assignment", TypedIrLowersCompoundAssignment);
        Run("typed_ir_records_internal_and_external_calls", TypedIrRecordsCalls);
        Run("typed_ir_records_input_builtin_returns", TypedIrRecordsInputBuiltinReturns);
        Run("typed_ir_adds_implicit_void_return", TypedIrAddsVoidReturn);
        Run("typed_ir_accepts_i32_minimum", TypedIrAcceptsI32Minimum);
        Run("typed_ir_formatter_is_deterministic", TypedIrFormatterIsDeterministic);
        Run("typed_ir_verifier_rejects_missing_label", TypedIrVerifierRejectsMissingLabel);
        Run("typed_ir_source_spans_are_valid", TypedIrSourceSpansAreValid);
        Run("typed_ir_is_total_for_generated_programs", TypedIrIsTotalForGeneratedPrograms);
        Run("emit_typed_ir_reports_valid_source", EmitTypedIrReportsValidSource);
        Run("emit_typed_ir_preserves_semantic_error", EmitTypedIrPreservesSemanticError);
        Run("corpus_ir_command_reports_conformance", CorpusIrReportsConformance);
        Run("backend_corpus_has_no_divergence", BackendCorpusHasNoDivergence);
        Run("backend_emits_valid_pe32_plus", BackendEmitsValidPe32Plus);
        Run("backend_is_byte_deterministic", BackendIsByteDeterministic);
        Run("backend_preserves_semantic_error", BackendPreservesSemanticError);
        Run("backend_pe_verifier_rejects_corruption", BackendPeVerifierRejectsCorruption);
        Run("backend_imports_kernel32_runtime", BackendImportsKernel32Runtime);
        Run("backend_supports_all_ir_types", BackendSupportsAllIrTypes);
        Run("backend_supports_more_than_four_arguments", BackendSupportsMoreThanFourArguments);
        Run("backend_supports_string_equality", BackendSupportsStringEquality);
        Run("backend_supports_i32_minimum_output", BackendSupportsI32MinimumOutput);
        Run("backend_rejects_frame_over_limit", BackendRejectsFrameOverLimit);
        Run("build_command_writes_native_executable", BuildCommandWritesNativeExecutable);
        Run("build_command_rejects_non_exe_output", BuildCommandRejectsNonExeOutput);
        Run("build_service_preserves_invalid_extension_input", BuildServicePreservesInvalidExtensionInput);
        Run("build_service_rejects_input_output_collision", BuildServiceRejectsInputOutputCollision);
        Run("build_service_rejects_symbolic_link_source", BuildServiceRejectsSymbolicLinkSource);
        Run("build_service_resolves_directory_symbolic_link_alias", BuildServiceResolvesDirectorySymbolicLinkAlias);
        Run("all_examples_compile_with_backend", AllExamplesCompileWithBackend);
        Run("build_command_preserves_semantic_error", BuildCommandPreservesSemanticError);
        Run("corpus_backend_command_reports_conformance", CorpusBackendReportsConformance);
        Run("run_command_propagates_exit_code", RunCommandPropagatesExitCode);
        Run("run_command_preserves_utf8_stdout", RunCommandPreservesUtf8Stdout);
        Run("run_command_preserves_stdout_without_newline", RunCommandPreservesStdoutWithoutNewline);
        Run("run_command_preserves_stderr", RunCommandPreservesStderr);
        Run("run_command_rejects_bad_usage", RunCommandRejectsBadUsage);
        Run("run_command_preserves_semantic_error", RunCommandPreservesSemanticError);
        Run("run_command_rejects_missing_file", RunCommandRejectsMissingFile);
        Run("native_execution_cleans_temporary_directory", NativeExecutionCleansTemporaryDirectory);
        Run("native_execution_rejects_invalid_timeout", NativeExecutionRejectsInvalidTimeout);
        Run("native_execution_enforces_timeout", NativeExecutionEnforcesTimeout);
        Run("native_execution_enforces_output_limit", NativeExecutionEnforcesOutputLimit);
        Run("native_execution_enforces_stderr_limit", NativeExecutionEnforcesStderrLimit);
        Run("native_execution_preserves_partial_output_on_timeout", NativeExecutionPreservesPartialOutputOnTimeout);
        Run("native_execution_drains_both_streams", NativeExecutionDrainsBothStreams);
        Run("native_execution_preserves_sibling_executable", NativeExecutionPreservesSiblingExecutable);
        Run("native_execution_preserves_non_bmp_utf8", NativeExecutionPreservesNonBmpUtf8);
        Run("native_execution_classifies_policy_codes", NativeExecutionClassifiesPolicyCodes);
        Run("native_host_support_rejects_arm64", NativeHostSupportRejectsArm64);
        Run("native_execution_handles_source_path_with_spaces", NativeExecutionHandlesSourcePathWithSpaces);
        Run("run_command_maps_output_limit", RunCommandMapsOutputLimit);
        Run("studio_key_bindings_cover_contract", StudioKeyBindingsCoverContract);
        Run("studio_action_router_connects_shortcuts", StudioActionRouterConnectsShortcuts);
        Run("studio_command_parser_covers_contract", StudioCommandParserCoversContract);
        Run("studio_terminal_dispatches_to_workspace", StudioTerminalDispatchesToWorkspace);
        Run("studio_workspace_requires_current_file", StudioWorkspaceRequiresCurrentFile);
        Run("studio_workspace_opens_quoted_path", StudioWorkspaceOpensQuotedPath);
        Run("studio_workspace_rejects_invalid_path", StudioWorkspaceRejectsInvalidPath);
        Run("studio_workspace_checks_current_file", StudioWorkspaceChecksCurrentFile);
        Run("studio_workspace_builds_current_file", StudioWorkspaceBuildsCurrentFile);
        Run("studio_workspace_runs_current_file", StudioWorkspaceRunsCurrentFile);
        Run("studio_workspace_marks_nonzero_exit", StudioWorkspaceMarksNonzeroExit);
        Run("studio_editor_buffer_handles_unicode_text_elements", StudioEditorBufferHandlesUnicodeTextElements);
        Run("studio_editor_key_handler_edits_text", StudioEditorKeyHandlerEditsText);
        Run("studio_editor_buffer_moves_and_scrolls", StudioEditorBufferMovesAndScrolls);
        Run("studio_editor_buffer_preserves_line_endings", StudioEditorBufferPreservesLineEndings);
        Run("studio_editor_key_handler_maps_actions", StudioEditorKeyHandlerMapsActions);
        Run("studio_command_parser_supports_editor_commands", StudioCommandParserSupportsEditorCommands);
        Run("studio_key_bindings_support_editor_shortcuts", StudioKeyBindingsSupportEditorShortcuts);
        Run("studio_command_parser_supports_larpfetch", StudioCommandParserSupportsLarpFetch);
        Run("studio_larpfetch_supports_themes_and_specs", StudioLarpFetchSupportsThemesAndSpecs);
        Run("studio_terminal_dispatches_editor_lifecycle", StudioTerminalDispatchesEditorLifecycle);
        Run("studio_workspace_creates_document_template", StudioWorkspaceCreatesDocumentTemplate);
        Run("studio_workspace_refuses_document_overwrite", StudioWorkspaceRefusesDocumentOverwrite);
        Run("studio_workspace_saves_utf8_without_bom_and_reopens", StudioWorkspaceSavesUtf8WithoutBomAndReopens);
        Run("studio_workspace_checks_unsaved_buffer", StudioWorkspaceChecksUnsavedBuffer);
        Run("studio_workspace_build_document_saves_and_emits_pe", StudioWorkspaceBuildDocumentSavesAndEmitsPe);
        Run("studio_workspace_run_document_saves_and_executes", StudioWorkspaceRunDocumentSavesAndExecutes);
        Run("studio_workspace_failed_save_preserves_file_and_dirty", StudioWorkspaceFailedSavePreservesFileAndDirty);
        Run("studio_workspace_refuses_external_file_conflict", StudioWorkspaceRefusesExternalFileConflict);
        Run("studio_workspace_detects_external_deletion_when_clean", StudioWorkspaceDetectsExternalDeletionWhenClean);

        Console.WriteLine();
        Console.WriteLine(
            $"Smoke tests: {_passed} aprovados, {_failed} reprovados.");
        return _failed == 0 ? 0 : 1;
    }

    private static void VersionHasProductAndVersion()
    {
        CommandResult result = CommandRouter.Execute(["--version"]);
        Equal(0, result.ExitCode);
        Contains(ProductInfo.ProductName, result.StandardOutput);
        Contains(ProductInfo.Version, result.StandardOutput);
    }

    private static void HelpListsFoundationCommands()
    {
        CommandResult result = CommandRouter.Execute(["--help"]);
        Equal(0, result.ExitCode);
        Contains("clarp doctor", result.StandardOutput);
        Contains("clarp check", result.StandardOutput);
        Contains("clarp build", result.StandardOutput);
        Contains("clarp run", result.StandardOutput);
        if (result.StandardOutput.Contains(
                "Comandos reservados",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "a ajuda ainda apresenta comandos obrigatórios "
                + "como reservados");
        }
    }

    private static void DoctorReportsEnvironment()
    {
        CommandResult result = CommandRouter.Execute(["doctor"]);
        Equal(0, result.ExitCode);
        Contains("C Larp Doctor", result.StandardOutput);
        Contains("Arquitetura:", result.StandardOutput);
    }

    private static void UnknownCommandIsError()
    {
        CommandResult result = CommandRouter.Execute(["not-a-command"]);
        Equal(2, result.ExitCode);
        Contains("CLI001", result.StandardError);
    }

    private static void BannerContainsTitleAndShortcuts()
    {
        string banner = StudioBanner.Render();
        Contains("C LARP COMPILER", banner);
        Contains(ProductInfo.Version, banner);
        Contains("F5 Executar", banner);
        Contains("F7 Compilar", banner);
    }

    private static void BannerHasConsistentWidth()
    {
        string[] lines = StudioBanner.Render().Split(Environment.NewLine);
        int expectedWidth = lines[0].Length;
        if (lines.Any(line => line.Length != expectedWidth))
        {
            throw new InvalidOperationException(
                "todas as linhas do banner precisam possuir a mesma largura");
        }
    }

    private static void OfficialCorpusIsValid()
    {
        string corpusRoot = FindCorpusRoot();
        CorpusValidationReport report = CorpusValidator.Validate(corpusRoot);
        if (!report.Success)
        {
            throw new InvalidOperationException(report.ToDisplayString());
        }

        Equal(51, report.Total);
        Equal(22, report.Accepted);
        Equal(29, report.Rejected);
    }

    private static void CorpusCommandReportsCounts()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "validate", FindCorpusRoot()]);
        Equal(0, result.ExitCode);
        Contains("Casos:       51", result.StandardOutput);
        Contains("Corpus estruturalmente válido.", result.StandardOutput);
    }

    private static void CorpusCommandUsesDefaultDirectory()
    {
        CommandResult result =
            CommandRouter.Execute(["corpus", "validate"]);
        Equal(0, result.ExitCode);
        Contains("Casos:       51", result.StandardOutput);
    }

    private static void CorpusCommandHandlesInvalidPath()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "validate", "bad\0corpus"]);
        Equal(4, result.ExitCode);
        Contains("CLI020", result.StandardError);
    }

    private static void MissingCorpusIsRejected()
    {
        string missing = Path.Combine(
            FindCorpusRoot(),
            "__directory_that_does_not_exist__");
        CorpusValidationReport report = CorpusValidator.Validate(missing);
        if (report.Success)
        {
            throw new InvalidOperationException(
                "corpus sem manifesto não pode ser aprovado");
        }

        Contains("C0001", report.Issues[0].Code);
    }

    private static void InvalidCorpusCommandIsRejected()
    {
        CommandResult result = CommandRouter.Execute(["corpus", "unknown"]);
        Equal(2, result.ExitCode);
        Contains("CLI002", result.StandardError);
    }

    private static void LexerRecognizesVocabulary()
    {
        const string text =
            """
            namespace use as bi0 fn finish to get i32 u32 bool str void
            true false if else while for break continue identifier
            0 42i32 42u32 0b101 0b10u32 "texto"
            ( ) { } ; , . :: + - * / % ! = == != < <= > >= && ||
            += -= *= /= %=
            // comentário
            /* comentário de bloco */
            """;
        LexResult result = Lexer.Lex(new SourceText(text));
        Equal(0, result.Diagnostics.Count);

        TokenKind[] expectedKinds =
        [
            .. Enum.GetValues<TokenKind>().Where(
                kind => kind != TokenKind.BadToken),
        ];

        foreach (TokenKind expected in expectedKinds)
        {
            if (!result.Tokens.Any(token => token.Kind == expected))
            {
                throw new InvalidOperationException(
                    $"token esperado não encontrado: {expected}");
            }
        }
    }

    private static void LexerDecodesLiteralValues()
    {
        const string text = "42 7u32 0b101i32 \"A\\n\\t\\\"\\\\\\0\"";
        LexResult result = Lexer.Lex(new SourceText(text));
        Equal(0, result.Diagnostics.Count);

        SyntaxToken[] integers =
        [
            .. result.Tokens.Where(
                token => token.Kind == TokenKind.IntegerLiteralToken),
        ];
        Equal(3, integers.Length);

        var decimalValue = (IntegerLiteralValue)integers[0].Value!;
        Equal("42", decimalValue.Value.ToString());
        Equal(10, decimalValue.Radix);
        Equal(NumericSuffix.None, decimalValue.Suffix);

        var unsignedValue = (IntegerLiteralValue)integers[1].Value!;
        Equal("7", unsignedValue.Value.ToString());
        Equal(NumericSuffix.U32, unsignedValue.Suffix);

        var binaryValue = (IntegerLiteralValue)integers[2].Value!;
        Equal("5", binaryValue.Value.ToString());
        Equal(2, binaryValue.Radix);
        Equal(NumericSuffix.I32, binaryValue.Suffix);

        SyntaxToken stringToken = result.Tokens.Single(
            token => token.Kind == TokenKind.StringLiteralToken);
        Equal("A\n\t\"\\\0", (string)stringToken.Value!);
    }

    private static void LexerTracksCrlfPosition()
    {
        const string text = "namespace sample;\r\n$\r\nfinish";
        var source = new SourceText(text, "position.clarp");
        LexResult result = Lexer.Lex(source);
        Equal(1, result.Diagnostics.Count);
        Equal("L0005", result.Diagnostics[0].Code);
        Equal(new LinePosition(2, 1), source.GetLinePosition(
            result.Diagnostics[0].Span.Start));

        SyntaxToken finish = result.Tokens.Single(
            token => token.Kind == TokenKind.FinishKeyword);
        Equal(new LinePosition(3, 1), source.GetLinePosition(finish.Span.Start));
    }

    private static void LexerHandlesBigInteger()
    {
        string digits = new('9', 200);
        LexResult result = Lexer.Lex(new SourceText(digits));
        Equal(0, result.Diagnostics.Count);
        var value = (IntegerLiteralValue)result.Tokens[0].Value!;
        Equal(digits, value.Value.ToString());
    }

    private static void LexerRecoversAfterBadCharacter()
    {
        LexResult result = Lexer.Lex(new SourceText("$ true"));
        Equal(1, result.Diagnostics.Count);
        Equal("L0005", result.Diagnostics[0].Code);
        Equal(TokenKind.BadToken, result.Tokens[0].Kind);
        Equal(TokenKind.TrueKeyword, result.Tokens[1].Kind);
        Equal(TokenKind.EndOfFileToken, result.Tokens[^1].Kind);
    }

    private static void LexerReportsSurrogatePairOnce()
    {
        LexResult result = Lexer.Lex(new SourceText("😀 true"));
        Equal(1, result.Diagnostics.Count);
        Equal("L0005", result.Diagnostics[0].Code);
        Equal(2, result.Tokens[0].Span.Length);
        Equal("😀", result.Tokens[0].Text);
        Equal(TokenKind.TrueKeyword, result.Tokens[1].Kind);
    }

    private static void SourceTextAcceptsUtf8Bom()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"clarp-bom-{Guid.NewGuid():N}.clarp");
        const string content = "namespace bom;";
        try
        {
            byte[] payload = Encoding.UTF8.GetBytes(content);
            File.WriteAllBytes(path, [0xEF, 0xBB, 0xBF, .. payload]);
            SourceText source = SourceText.Load(path);
            Equal(content, source.Content);
            LexResult result = Lexer.Lex(source);
            Equal(0, result.Diagnostics.Count);
            Equal(TokenKind.NamespaceKeyword, result.Tokens[0].Kind);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void LexerMatchesCorpusContract()
    {
        string corpusRoot = FindCorpusRoot();
        string manifestPath = Path.Combine(corpusRoot, "manifest.json");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(manifestPath))!;

        foreach (CorpusCase corpusCase in manifest.Cases)
        {
            string path = Path.Combine(
                corpusRoot,
                corpusCase.Path.Replace('/', Path.DirectorySeparatorChar));
            LexResult result = Lexer.Lex(SourceText.Load(path));

            if (corpusCase.Expect == "reject"
                && corpusCase.Phase == "lexer")
            {
                Equal(1, result.Diagnostics.Count);
                Equal(
                    corpusCase.ExpectedDiagnostic!,
                    result.Diagnostics[0].Code);
                continue;
            }

            if (result.Diagnostics.Count != 0)
            {
                throw new InvalidOperationException(
                    $"{corpusCase.Id} produziu diagnóstico léxico inesperado "
                    + $"{result.Diagnostics[0].Code}");
            }
        }
    }

    private static void LexicalCorpusHasNoDivergence()
    {
        LexicalCorpusReport report =
            LexicalCorpusVerifier.Verify(FindCorpusRoot());
        if (!report.Success)
        {
            throw new InvalidOperationException(report.ToDisplayString());
        }

        Equal(51, report.Total);
        Equal(46, report.ExpectedClean);
        Equal(5, report.ExpectedRejected);
    }

    private static void LexerIsTotalForFuzz()
    {
        const string alphabet =
            "abcXYZ_019+-*/%=!<>&|:;,.(){}\"\\ \t\r\ná$\0";
        var random = new Random(0xC1A4);

        for (int sample = 0; sample < 500; sample++)
        {
            int length = random.Next(0, 160);
            var characters = new char[length];
            for (int index = 0; index < characters.Length; index++)
            {
                characters[index] = alphabet[random.Next(alphabet.Length)];
            }

            string text = new(characters);
            LexResult result = Lexer.Lex(
                new SourceText(text, $"fuzz-{sample}.clarp"));
            Equal(TokenKind.EndOfFileToken, result.Tokens[^1].Kind);

            int previousEnd = 0;
            foreach (SyntaxToken token in result.Tokens)
            {
                if (token.Span.Start < previousEnd
                    || token.Span.End > text.Length)
                {
                    throw new InvalidOperationException(
                        $"span inválido na amostra {sample}");
                }

                previousEnd = token.Span.End;
            }
        }
    }

    private static void EmitTokensReportsValidSource()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "017_std_io_write_line.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "tokens", path]);
        Equal(0, result.ExitCode);
        Contains("StringLiteralToken", result.StandardOutput);
        Contains("Diagnósticos léxicos: 0", result.StandardOutput);
        Equal("", result.StandardError);
    }

    private static void EmitTokensReportsLexicalError()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "rejected",
            "004_invalid_binary_digit.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "tokens", path]);
        Equal(1, result.ExitCode);
        Contains("IntegerLiteralToken", result.StandardOutput);
        Contains("L0004", result.StandardError);
        Contains("(4,24)", result.StandardError);
    }

    private static void EmitTokensRejectsMissingFile()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "__missing_source__.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "tokens", path]);
        Equal(4, result.ExitCode);
        Contains("CLI004", result.StandardError);
    }

    private static void EmitTokensRejectsInvalidUtf8()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            $"clarp-invalid-utf8-{Guid.NewGuid():N}.clarp");
        try
        {
            File.WriteAllBytes(path, [0xC3, 0x28]);
            CommandResult result =
                CommandRouter.Execute(["emit", "tokens", path]);
            Equal(4, result.ExitCode);
            Contains("CLI005", result.StandardError);
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void CorpusLexReportsConformance()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "lex", FindCorpusRoot()]);
        Equal(0, result.ExitCode);
        Contains("Rejeições léxicas esperadas: 5", result.StandardOutput);
        Contains("Divergências:                0", result.StandardOutput);
        Contains("Lexer em conformidade", result.StandardOutput);
    }

    private static void ParserCorpusHasNoDivergence()
    {
        ParserCorpusReport report =
            ParserCorpusVerifier.Verify(FindCorpusRoot());
        if (!report.Success)
        {
            throw new InvalidOperationException(report.ToDisplayString());
        }

        Equal(51, report.Total);
        Equal(5, report.SkippedLexical);
        Equal(39, report.ExpectedClean);
        Equal(7, report.ExpectedRejected);
    }

    private static void ParserRespectsPrecedence()
    {
        ExpressionSyntax expression = ParseFinishExpression(
            "1 + 2 * 3 == 7 || false");
        var logicalOr = RequireBinary(expression, TokenKind.PipePipeToken);
        var equality = RequireBinary(
            logicalOr.Left,
            TokenKind.EqualEqualToken);
        var addition = RequireBinary(
            equality.Left,
            TokenKind.PlusToken);
        RequireBinary(addition.Right, TokenKind.StarToken);
    }

    private static void ParserUsesLeftAssociativity()
    {
        ExpressionSyntax expression = ParseFinishExpression("10 - 3 - 2");
        var outer = RequireBinary(expression, TokenKind.MinusToken);
        RequireBinary(outer.Left, TokenKind.MinusToken);
    }

    private static void ParserBindsUnaryFirst()
    {
        ExpressionSyntax expression = ParseFinishExpression("-1 * 2");
        var multiplication = RequireBinary(
            expression,
            TokenKind.StarToken);
        if (multiplication.Left is not UnaryExpressionSyntax unary)
        {
            throw new InvalidOperationException(
                "o lado esquerdo deveria ser expressão unária");
        }

        Equal(TokenKind.MinusToken, unary.OperatorToken.Kind);
    }

    private static void ParserBuildsMemberCall()
    {
        ParseResult result = ParseProgram(
            """
            use<std.io> as io;

            bi0 main() {
                io::write_line("ok");
                finish to 0;
            }
            """);
        Equal(0, result.Diagnostics.Count);
        MainDeclarationSyntax main =
            result.Root.Members.OfType<MainDeclarationSyntax>().Single();
        var statement =
            (ExpressionStatementSyntax)main.Body.Statements[0];
        var call = (CallExpressionSyntax)statement.Expression;
        if (call.Callee is not MemberAccessExpressionSyntax member)
        {
            throw new InvalidOperationException(
                "a chamada deveria possuir acesso de membro");
        }

        Equal("io", ((NameExpressionSyntax)member.Receiver)
            .IdentifierToken.Text);
        Equal("write_line", member.Name.Text);
        Equal(1, call.Arguments.Count);
    }

    private static void ParserBuildsParameters()
    {
        ParseResult result = ParseProgram(
            """
            fn i32 add(get i32 as first, get i32 as second) {
                finish to first + second;
            }

            bi0 main() {
                finish to add(1, 2);
            }
            """);
        Equal(0, result.Diagnostics.Count);
        FunctionDeclarationSyntax function =
            result.Root.Members.OfType<FunctionDeclarationSyntax>().Single();
        Equal(2, function.Parameters.Count);
        Equal(1, function.CommaTokens.Count);
        Equal("first", function.Parameters[0].Identifier.Text);
        Equal("second", function.Parameters[1].Identifier.Text);
    }

    private static void ParserMarksMissingTokens()
    {
        ParseResult result = Parser.Parse(
            new SourceText(
                """
                namespace test.missing

                bi0 main() {
                    finish to 0;
                }
                """,
                "missing.clarp"));
        Equal(1, result.ParserDiagnostics.Count);
        Equal("P1002", result.ParserDiagnostics[0].Code);
        if (!result.Root.Namespace.SemicolonToken.IsMissing)
        {
            throw new InvalidOperationException(
                "o ponto e vírgula sintético precisa ser marcado ausente");
        }
    }

    private static void ParserRecoversUnexpected()
    {
        ParseResult result = Parser.Parse(
            new SourceText(
                """
                namespace test.recovery;

                bi0 main() {
                    else;
                    finish to 0;
                }
                """,
                "recovery.clarp"));
        Equal(1, result.ParserDiagnostics.Count);
        Equal("P1099", result.ParserDiagnostics[0].Code);
        MainDeclarationSyntax main =
            result.Root.Members.OfType<MainDeclarationSyntax>().Single();
        if (main.Body.Statements[^1] is not FinishStatementSyntax)
        {
            throw new InvalidOperationException(
                "o parser não recuperou até a instrução finish");
        }
    }

    private static void ParserIsTotalForFuzz()
    {
        const string alphabet =
            "abcXYZ_019+-*/%=!<>&|:;,.(){}\"\\ \t\r\ná$\0";
        var random = new Random(0xA57);

        for (int sample = 0; sample < 500; sample++)
        {
            int length = random.Next(0, 180);
            var characters = new char[length];
            for (int index = 0; index < characters.Length; index++)
            {
                characters[index] = alphabet[random.Next(alphabet.Length)];
            }

            ParseResult result = Parser.Parse(
                new SourceText(
                    new string(characters),
                    $"parser-fuzz-{sample}.clarp"));
            Equal(
                TokenKind.EndOfFileToken,
                result.Root.EndOfFileToken.Kind);
            ValidateTreeSpans(result.Root, length);
        }
    }

    private static void AstFormatterIsDeterministic()
    {
        ParseResult result = ParseProgram(
            """
            bi0 main() {
                get i32 as value = 2 + 3 * 4;
                finish to value;
            }
            """);
        string first = AstFormatter.Format(result);
        string second = AstFormatter.Format(result);
        Equal(first, second);
        Contains("BinaryExpression", first);
        Contains("StarToken `*`", first);
    }

    private static void EmitAstReportsValidSource()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "020_composed_functions.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "ast", path]);
        Equal(0, result.ExitCode);
        Contains("CompilationUnit", result.StandardOutput);
        Contains("FunctionDeclaration", result.StandardOutput);
        Contains("Diagnósticos sintáticos: 0", result.StandardOutput);
    }

    private static void EmitAstReportsSyntaxError()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "rejected",
            "011_assignment_in_condition.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "ast", path]);
        Equal(1, result.ExitCode);
        Contains("AssignmentExpression", result.StandardOutput);
        Contains("P1006", result.StandardError);
        Contains("(6,9)", result.StandardError);
    }

    private static void CorpusParseReportsConformance()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "parse", FindCorpusRoot()]);
        Equal(0, result.ExitCode);
        Contains(
            "Rejeições sintáticas esperadas: 7",
            result.StandardOutput);
        Contains("Divergências:                   0", result.StandardOutput);
        Contains("Parser em conformidade", result.StandardOutput);
    }

    private static void SemanticCorpusHasNoDivergence()
    {
        SemanticCorpusReport report =
            SemanticCorpusVerifier.Verify(FindCorpusRoot());
        if (!report.Success)
        {
            throw new InvalidOperationException(report.ToDisplayString());
        }

        Equal(51, report.Total);
        Equal(12, report.SkippedFrontEnd);
        Equal(22, report.ExpectedClean);
        Equal(17, report.ExpectedRejected);
    }

    private static void SemanticModelRecordsTypes()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "020_composed_functions.clarp");
        SemanticAnalysisResult result =
            SemanticAnalyzer.Analyze(SourceText.Load(path));
        Equal(0, result.Diagnostics.Count);
        Equal(3, result.Model.Functions.Count);

        MainDeclarationSyntax main =
            result.ParseResult.Root.Members
                .OfType<MainDeclarationSyntax>()
                .Single();
        var finish = (FinishStatementSyntax)main.Body.Statements.Single();
        Equal(TypeSymbol.I32, result.Model.GetType(finish.Expression!));
        if (result.Model.GetSymbol(finish.Expression!) is not FunctionSymbol)
        {
            throw new InvalidOperationException(
                "a chamada externa deveria estar vinculada à função add");
        }
    }

    private static void SemanticAcceptsBranchMerge()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                get i32 as value;
                if (true) {
                    value = 1;
                } else {
                    value = 2;
                }
                finish to value;
            }
            """);
        Equal(0, result.Diagnostics.Count);
    }

    private static void SemanticRejectsPartialInit()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                get i32 as value;
                if (true) {
                    value = 1;
                }
                finish to value;
            }
            """);
        EqualDiagnostic("V4001", result.SemanticDiagnostics);
    }

    private static void SemanticRejectsLoopInit()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                get i32 as value;
                while (false) {
                    value = 1;
                }
                finish to value;
            }
            """);
        EqualDiagnostic("V4001", result.SemanticDiagnostics);
    }

    private static void SemanticAcceptsAssignmentInit()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                get i32 as value;
                value = 42;
                finish to value;
            }
            """);
        Equal(0, result.Diagnostics.Count);
    }

    private static void SemanticUsesContinuingBranch()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                get i32 as value;
                if (true) {
                    finish to 0;
                } else {
                    value = 42;
                }
                finish to value;
            }
            """);
        Equal(0, result.Diagnostics.Count);
    }

    private static void SemanticProvesBranchReturn()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            fn i32 choose(get bool as condition) {
                if (condition) {
                    finish to 1;
                } else {
                    finish to 2;
                }
            }

            bi0 main() {
                finish to choose(true);
            }
            """);
        Equal(0, result.Diagnostics.Count);
    }

    private static void SemanticRejectsPartialReturn()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            fn i32 choose(get bool as condition) {
                if (condition) {
                    finish to 1;
                }
            }

            bi0 main() {
                finish to choose(true);
            }
            """);
        EqualDiagnostic("V4004", result.SemanticDiagnostics);
    }

    private static void SemanticChecksBuiltinArgument()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            use<std.io> as io;

            bi0 main() {
                io::write_i32(true);
                finish to 0;
            }
            """);
        EqualDiagnostic("T3008", result.SemanticDiagnostics);
    }

    private static void SemanticAcceptsInputBuiltins()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            use<std.io> as io;

            bi0 main() {
                get str as text = io::read_line();
                get i32 as number = io::read_i32();
                get bool as answer = io::read_bool();
                io::write_line(text);
                io::write_i32(number);
                io::write_bool(answer);
                finish to 0;
            }
            """);
        Equal(0, result.Diagnostics.Count);

        CallExpressionSyntax[] calls = result.ParseResult.Root.Members
            .OfType<MainDeclarationSyntax>()
            .Single()
            .Body
            .Statements
            .OfType<VariableDeclarationStatementSyntax>()
            .Select(declaration =>
                (CallExpressionSyntax)declaration.Initializer!)
            .ToArray();
        Equal(TypeSymbol.Str, result.Model.GetType(calls[0]));
        Equal(TypeSymbol.I32, result.Model.GetType(calls[1]));
        Equal(TypeSymbol.Bool, result.Model.GetType(calls[2]));
    }

    private static void SemanticRejectsInputBuiltinArguments()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            use<std.io> as io;

            bi0 main() {
                get str as text = io::read_line("unexpected");
                finish to 0;
            }
            """);
        EqualDiagnostic("T3004", result.SemanticDiagnostics);
    }

    private static void SemanticReportsUnknownFunction()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                finish to missing(1);
            }
            """);
        EqualDiagnostic("R2002", result.SemanticDiagnostics);
    }

    private static void SemanticAcceptsI32Minimum()
    {
        SemanticAnalysisResult result = AnalyzeProgram(
            """
            bi0 main() {
                get i32 as minimum = -2147483648;
                finish to 0;
            }
            """);
        Equal(0, result.Diagnostics.Count);
    }

    private static void SemanticIsTotalForGeneratedPrograms()
    {
        string[] leaves = ["0", "1", "true", "false", "value"];
        string[] operations = ["+", "-", "*", "==", "<", "&&", "||"];
        var random = new Random(0x5EAA);

        for (int sample = 0; sample < 300; sample++)
        {
            string left = leaves[random.Next(leaves.Length)];
            string right = leaves[random.Next(leaves.Length)];
            string operation = operations[random.Next(operations.Length)];
            SemanticAnalysisResult result = AnalyzeProgram(
                "bi0 main() {\n"
                + "    get i32 as value = 1;\n"
                + $"    finish to {left} {operation} {right};\n"
                + "}");

            foreach (var diagnostic in result.Diagnostics)
            {
                if (diagnostic.Span.Start < 0
                    || diagnostic.Span.End > result.Source.Length)
                {
                    throw new InvalidOperationException(
                        $"diagnóstico fora da fonte na amostra {sample}");
                }
            }
        }
    }

    private static void CheckAcceptsValidSource()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "017_std_io_write_line.clarp");
        CommandResult result =
            CommandRouter.Execute(["check", path]);
        Equal(0, result.ExitCode);
        Contains("Arquivo semanticamente válido.", result.StandardOutput);
        Contains("Diagnósticos: 0", result.StandardOutput);
    }

    private static void CheckReportsSemanticError()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "rejected",
            "027_argument_type_mismatch.clarp");
        CommandResult result =
            CommandRouter.Execute(["check", path]);
        Equal(1, result.ExitCode);
        Contains("Arquivo rejeitado.", result.StandardOutput);
        Contains("T3008", result.StandardError);
    }

    private static void CheckPreservesFrontendError()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "rejected",
            "007_missing_namespace_semicolon.clarp");
        CommandResult result =
            CommandRouter.Execute(["check", path]);
        Equal(1, result.ExitCode);
        Contains("P1002", result.StandardError);
        if (result.StandardError.Contains("R2005", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "análise semântica não deve rodar após erro de parser");
        }
    }

    private static void CorpusSemanticReportsConformance()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "semantic", FindCorpusRoot()]);
        Equal(0, result.ExitCode);
        Contains(
            "Rejeições semânticas esperadas: 17",
            result.StandardOutput);
        Contains("Divergências:                   0", result.StandardOutput);
        Contains(
            "Análise semântica em conformidade",
            result.StandardOutput);
    }

    private static void IrCorpusHasNoDivergence()
    {
        IrCorpusReport report = IrCorpusVerifier.Verify(FindCorpusRoot());
        if (!report.Success)
        {
            throw new InvalidOperationException(report.ToDisplayString());
        }

        Equal(51, report.Total);
        Equal(22, report.ExpectedLowered);
        Equal(29, report.SkippedRejected);
    }

    private static void TypedIrFormatsMinimalProgram()
    {
        TypedIrResult result = LowerProgram(
            "bi0 main() { finish to 42; }");
        Equal(0, result.VerificationErrors.Count);
        string expected =
            """
            typed-ir 1
            namespace tests.ir

            fn @main() -> i32 {
              entry:
                %t0: i32 = const 42
                return %t0
            }
            """;
        Equal(expected, TypedIrFormatter.Format(result.Program!));
    }

    private static void TypedIrLowersArithmetic()
    {
        TypedIrResult result = LowerProgram(
            "bi0 main() { finish to 2 + 3 * 4; }");
        string text = TypedIrFormatter.Format(result.Program!);
        int multiply = text.IndexOf("binary.mul", StringComparison.Ordinal);
        int add = text.IndexOf("binary.add", StringComparison.Ordinal);
        if (multiply < 0 || add <= multiply)
        {
            throw new InvalidOperationException(
                "a multiplicação precisa ser emitida antes da soma");
        }
    }

    private static void TypedIrPreservesShortCircuit()
    {
        TypedIrResult result = LowerProgram(
            """
            bi0 main() {
                get bool as left = true;
                get bool as right = false;
                if (left && right || left) {
                    finish to 0;
                }
                finish to 1;
            }
            """);
        string text = TypedIrFormatter.Format(result.Program!);
        Contains("logic.right.", text);
        Contains("logic.end.", text);
        Contains("[synthetic]", text);
        Contains("branch ", text);
        if (text.Contains("binary.and", StringComparison.Ordinal)
            || text.Contains("binary.or", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "lógica curta não pode virar operação binária ansiosa");
        }
    }

    private static void TypedIrLowersIfElse()
    {
        TypedIrResult result = LowerProgram(
            """
            bi0 main() {
                get i32 as value = 1;
                if (value == 1) {
                    finish to 7;
                } else {
                    finish to 9;
                }
            }
            """);
        string text = TypedIrFormatter.Format(result.Program!);
        Contains("if.then.", text);
        Contains("if.else.", text);
        Contains("branch ", text);
        Equal(3, result.Program!.Functions.Single().Blocks.Count);
    }

    private static void TypedIrLowersWhile()
    {
        TypedIrResult result = LowerProgram(
            """
            bi0 main() {
                get i32 as value = 0;
                while (value < 2) {
                    value += 1;
                }
                finish to value;
            }
            """);
        string text = TypedIrFormatter.Format(result.Program!);
        Contains("while.condition.", text);
        Contains("while.body.", text);
        Contains("while.end.", text);
        Contains("jump while.condition.", text);
    }

    private static void TypedIrLowersForContinue()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "013_continue_loop.clarp");
        TypedIrResult result =
            TypedIrLowerer.Lower(SourceText.Load(path));
        Equal(0, result.VerificationErrors.Count);
        string text = TypedIrFormatter.Format(result.Program!);
        Contains("for.condition.", text);
        Contains("for.increment.", text);
        Contains("jump for.increment.", text);
    }

    private static void TypedIrLowersCompoundAssignment()
    {
        TypedIrResult result = LowerProgram(
            """
            bi0 main() {
                get i32 as value = 3;
                value *= 4;
                finish to value;
            }
            """);
        string text = TypedIrFormatter.Format(result.Program!);
        Contains("binary.mul", text);
        Contains("load %v0", text);
        Contains("store %v0", text);
    }

    private static void TypedIrRecordsCalls()
    {
        TypedIrResult result = LowerProgram(
            """
            use<std.io> as io;

            fn i32 twice(get i32 as value) {
                finish to value * 2;
            }

            bi0 main() {
                io::write_i32(twice(21));
                finish to 0;
            }
            """);
        Equal(1, result.Program!.ExternalFunctions.Count);
        Equal(2, result.Program.Functions.Count);
        string text = TypedIrFormatter.Format(result.Program);
        Contains("extern fn @std.io::write_i32(i32) -> void", text);
        Contains("call @twice(", text);
        Contains("call @std.io::write_i32(", text);
    }

    private static void TypedIrRecordsInputBuiltinReturns()
    {
        TypedIrResult result = LowerProgram(
            """
            use<std.io> as io;

            bi0 main() {
                get str as text = io::read_line();
                get i32 as number = io::read_i32();
                get bool as answer = io::read_bool();
                io::write_line(text);
                io::write_i32(number);
                io::write_bool(answer);
                finish to 0;
            }
            """);
        Equal(0, result.VerificationErrors.Count);
        Equal(6, result.Program!.ExternalFunctions.Count);

        string text = TypedIrFormatter.Format(result.Program);
        Contains("extern fn @std.io::read_line() -> str", text);
        Contains("extern fn @std.io::read_i32() -> i32", text);
        Contains("extern fn @std.io::read_bool() -> bool", text);
        Contains(": str = call @std.io::read_line()", text);
        Contains(": i32 = call @std.io::read_i32()", text);
        Contains(": bool = call @std.io::read_bool()", text);
    }

    private static void TypedIrAddsVoidReturn()
    {
        TypedIrResult result = LowerProgram(
            """
            fn void noop() {
            }

            bi0 main() {
                noop();
                finish to 0;
            }
            """);
        IrFunction noop = result.Program!.Functions
            .Single(function => function.Name == "noop");
        var terminator = (IrReturnTerminator)noop.Blocks.Single().Terminator;
        if (terminator.Value is not null)
        {
            throw new InvalidOperationException(
                "retorno implícito void não pode possuir valor");
        }
    }

    private static void TypedIrAcceptsI32Minimum()
    {
        TypedIrResult result = LowerProgram(
            "bi0 main() { finish to -2147483648; }");
        Equal(0, result.VerificationErrors.Count);
        Contains(
            "const -2147483648",
            TypedIrFormatter.Format(result.Program!));
    }

    private static void TypedIrFormatterIsDeterministic()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "020_composed_functions.clarp");
        TypedIrResult first =
            TypedIrLowerer.Lower(SourceText.Load(path));
        TypedIrResult second =
            TypedIrLowerer.Lower(SourceText.Load(path));
        Equal(
            TypedIrFormatter.Format(first.Program!),
            TypedIrFormatter.Format(second.Program!));
    }

    private static void TypedIrVerifierRejectsMissingLabel()
    {
        var span = new TextSpan(0, 0);
        var function = new IrFunction(
            "broken",
            TypeSymbol.Void,
            [],
            [],
            [
                new IrBasicBlock(
                    new IrLabel("entry"),
                    [],
                    new IrJumpTerminator(
                        new IrLabel("missing"),
                        span)),
            ]);
        var program = new IrProgram(
            "tests.invalid",
            [],
            [function]);
        IReadOnlyList<string> errors =
            TypedIrVerifier.Verify(program);
        Contains(
            "rótulo inexistente",
            string.Join(Environment.NewLine, errors));
    }

    private static void TypedIrSourceSpansAreValid()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "006_boolean_logic.clarp");
        SourceText source = SourceText.Load(path);
        TypedIrResult result = TypedIrLowerer.Lower(source);
        foreach (IrFunction function in result.Program!.Functions)
        {
            foreach (IrBasicBlock block in function.Blocks)
            {
                foreach (IrInstruction instruction in block.Instructions)
                {
                    ValidateIrSpan(instruction.SourceSpan, source.Length);
                }

                ValidateIrSpan(block.Terminator.SourceSpan, source.Length);
            }
        }
    }

    private static void TypedIrIsTotalForGeneratedPrograms()
    {
        string[] operations = ["+", "-", "*", "%"];
        var random = new Random(0x1A6);

        for (int sample = 0; sample < 300; sample++)
        {
            int first = random.Next(0, 1000);
            int second = random.Next(1, 1000);
            int third = random.Next(1, 1000);
            string firstOperation =
                operations[random.Next(operations.Length)];
            string secondOperation =
                operations[random.Next(operations.Length)];
            TypedIrResult result = LowerProgram(
                "bi0 main() {\n"
                + $"    get i32 as value = {first};\n"
                + $"    value = value {firstOperation} {second};\n"
                + $"    finish to value {secondOperation} {third};\n"
                + "}");
            Equal(0, result.VerificationErrors.Count);
        }
    }

    private static void EmitTypedIrReportsValidSource()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "accepted",
            "011_for_sum.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "typed-ir", path]);
        Equal(0, result.ExitCode);
        Contains("typed-ir 1", result.StandardOutput);
        Contains("for.condition.", result.StandardOutput);
        Equal("", result.StandardError);
    }

    private static void EmitTypedIrPreservesSemanticError()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "rejected",
            "027_argument_type_mismatch.clarp");
        CommandResult result =
            CommandRouter.Execute(["emit", "typed-ir", path]);
        Equal(1, result.ExitCode);
        Contains("IR tipada não gerada.", result.StandardOutput);
        Contains("T3008", result.StandardError);
    }

    private static void CorpusIrReportsConformance()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "ir", FindCorpusRoot()]);
        Equal(0, result.ExitCode);
        Contains("Devem produzir IR:             22", result.StandardOutput);
        Contains("Divergências:                   0", result.StandardOutput);
        Contains("IR tipada em conformidade", result.StandardOutput);
    }

    private static void BackendCorpusHasNoDivergence()
    {
        BackendCorpusReport report =
            BackendCorpusVerifier.Verify(FindCorpusRoot());
        if (!report.Success)
        {
            throw new InvalidOperationException(report.ToDisplayString());
        }

        Equal(51, report.Total);
        Equal(22, report.ExpectedImages);
        Equal(29, report.SkippedRejected);
        if (report.TotalImageBytes <= 0)
        {
            throw new InvalidOperationException(
                "o backend não produziu bytes nativos");
        }
    }

    private static void BackendEmitsValidPe32Plus()
    {
        NativeCompilationResult result = CompileNativeProgram(
            "bi0 main() { finish to 42; }");
        byte[] image = RequireNativeImage(result);
        Equal((byte)'M', image[0]);
        Equal((byte)'Z', image[1]);
        Equal(0, PeImageVerifier.Verify(image).Count);
    }

    private static void BackendIsByteDeterministic()
    {
        const string program =
            """
            fn i32 add(get i32 as left, get i32 as right) {
                finish to left + right;
            }

            bi0 main() {
                finish to add(20, 22);
            }
            """;
        byte[] first = RequireNativeImage(CompileNativeProgram(program));
        byte[] second = RequireNativeImage(CompileNativeProgram(program));
        if (!first.AsSpan().SequenceEqual(second))
        {
            throw new InvalidOperationException(
                "duas compilações idênticas geraram bytes diferentes");
        }
    }

    private static void BackendPreservesSemanticError()
    {
        NativeCompilationResult result = WindowsX64Backend.Compile(
            new SourceText(
                """
                namespace tests.backend;
                fn i32 identity(get i32 as value) {
                    finish to value;
                }
                bi0 main() { finish to identity(true); }
                """,
                "semantic-error.clarp"));
        if (result.Success || result.Image is not null)
        {
            throw new InvalidOperationException(
                "programa semanticamente inválido produziu executável");
        }

        Contains(
            "T3008",
            string.Join(
                ",",
                result.IrResult.SemanticResult.Diagnostics.Select(
                    item => item.Code)));
    }

    private static void BackendPeVerifierRejectsCorruption()
    {
        byte[] image = RequireNativeImage(
            CompileNativeProgram("bi0 main() { finish to 0; }"));
        byte[] corrupted = (byte[])image.Clone();
        corrupted[0] = 0;
        IReadOnlyList<string> errors = PeImageVerifier.Verify(corrupted);
        if (errors.Count == 0)
        {
            throw new InvalidOperationException(
                "verificador aceitou uma imagem sem assinatura DOS");
        }

        Contains("MZ", string.Join(";", errors));
    }

    private static void BackendImportsKernel32Runtime()
    {
        byte[] image = RequireNativeImage(
            CompileNativeProgram(
                """
                use<std.io> as io;

                bi0 main() {
                    io::write_line("backend");
                    finish to 0;
                }
                """));
        string ascii = Encoding.ASCII.GetString(image);
        Contains("KERNEL32.dll", ascii);
        Contains("ExitProcess", ascii);
        Contains("GetStdHandle", ascii);
        Contains("WriteFile", ascii);
    }

    private static void BackendSupportsAllIrTypes()
    {
        NativeCompilationResult result = CompileNativeProgram(
            """
            bi0 main() {
                get i32 as signed = -7;
                get u32 as unsigned = 7u32;
                get bool as condition = signed < 0 && unsigned == 7u32;
                get str as text = "tipos";
                if (condition && text == "tipos") {
                    finish to 0;
                }

                finish to 1;
            }
            """);
        Equal(0, PeImageVerifier.Verify(RequireNativeImage(result)).Count);
    }

    private static void BackendSupportsMoreThanFourArguments()
    {
        NativeCompilationResult result = CompileNativeProgram(
            """
            fn i32 sum6(
                get i32 as a,
                get i32 as b,
                get i32 as c,
                get i32 as d,
                get i32 as e,
                get i32 as f) {
                finish to a + b + c + d + e + f;
            }

            bi0 main() {
                finish to sum6(1, 2, 3, 4, 5, 6);
            }
            """);
        Equal(0, PeImageVerifier.Verify(RequireNativeImage(result)).Count);
    }

    private static void BackendSupportsStringEquality()
    {
        NativeCompilationResult result = CompileNativeProgram(
            """
            bi0 main() {
                if ("Olá" == "Olá" && "a" != "b") {
                    finish to 0;
                }

                finish to 1;
            }
            """);
        Equal(0, PeImageVerifier.Verify(RequireNativeImage(result)).Count);
    }

    private static void BackendSupportsI32MinimumOutput()
    {
        NativeCompilationResult result = CompileNativeProgram(
            """
            use<std.io> as io;

            bi0 main() {
                io::write_i32(-2147483648);
                finish to 0;
            }
            """);
        Equal(0, PeImageVerifier.Verify(RequireNativeImage(result)).Count);
    }

    private static void BackendRejectsFrameOverLimit()
    {
        var program = new StringBuilder();
        program.AppendLine("bi0 main() {");
        for (int index = 0; index < 260; index++)
        {
            program.AppendLine($"get i32 as local{index} = {index};");
        }

        program.AppendLine("finish to local259;");
        program.AppendLine("}");

        NativeCompilationResult result =
            CompileNativeProgram(program.ToString(), requireSuccess: false);
        if (result.Success || result.Image is not null)
        {
            throw new InvalidOperationException(
                "frame maior que o limite documentado foi aceito");
        }

        Contains(
            "B5002",
            string.Join(",", result.Diagnostics.Select(item => item.Code)));
    }

    private static void BuildCommandWritesNativeExecutable()
    {
        string directory = CreateTemporaryTestDirectory();
        try
        {
            string input = Path.Combine(directory, "program.clarp");
            string output = Path.Combine(directory, "program.exe");
            File.WriteAllText(
                input,
                "namespace tests.build;\n"
                + "bi0 main() { finish to 0; }\n",
                new UTF8Encoding(false));

            CommandResult result = CommandRouter.Execute(
                ["build", input, "-o", output]);
            Equal(0, result.ExitCode);
            Equal("", result.StandardError);
            Contains("Windows x64 PE32+", result.StandardOutput);
            if (!File.Exists(output))
            {
                throw new InvalidOperationException(
                    "o comando build não criou o arquivo de saída");
            }

            Equal(
                0,
                PeImageVerifier.Verify(File.ReadAllBytes(output)).Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void BuildCommandRejectsNonExeOutput()
    {
        CommandResult result = CommandRouter.Execute(
            ["build", "program.clarp", "-o", "program.bin"]);
        Equal(2, result.ExitCode);
        Contains("CLI009", result.StandardError);
        Contains(".exe", result.StandardError);
    }

    private static void BuildServicePreservesInvalidExtensionInput()
    {
        string directory = CreateTemporaryTestDirectory();
        string input = Path.Combine(directory, "source.exe");
        byte[] original = Encoding.UTF8.GetBytes(
            "namespace tests.build.guard;\n"
            + "bi0 main() { finish to 0; }\n");
        File.WriteAllBytes(input, original);
        try
        {
            NativeBuildResult result =
                NativeBuildService.BuildFile(input);
            Equal(
                NativeBuildFailure.InvalidInputExtension,
                result.Failure);
            if (!original.AsSpan().SequenceEqual(
                    File.ReadAllBytes(input)))
            {
                throw new InvalidOperationException(
                    "o build alterou uma entrada com extensão inválida");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void BuildServiceRejectsInputOutputCollision()
    {
        string directory = CreateTemporaryTestDirectory();
        string input = Path.Combine(directory, "source.clarp");
        byte[] original = Encoding.UTF8.GetBytes(
            "namespace tests.build.collision;\n"
            + "bi0 main() { finish to 0; }\n");
        File.WriteAllBytes(input, original);
        try
        {
            NativeBuildResult result =
                NativeBuildService.BuildFile(input, input);
            Equal(
                NativeBuildFailure.InputOutputCollision,
                result.Failure);
            if (!original.AsSpan().SequenceEqual(
                    File.ReadAllBytes(input)))
            {
                throw new InvalidOperationException(
                    "a colisão entre entrada e saída alterou a fonte");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void BuildServiceRejectsSymbolicLinkSource()
    {
        string directory = CreateTemporaryTestDirectory();
        string target = Path.Combine(directory, "target.clarp");
        string link = Path.Combine(directory, "linked.clarp");
        byte[] original = Encoding.UTF8.GetBytes(
            "namespace tests.build.reparse;\n"
            + "bi0 main() { finish to 0; }\n");
        File.WriteAllBytes(target, original);
        try
        {
            try
            {
                File.CreateSymbolicLink(link, target);
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException
                or IOException
                or PlatformNotSupportedException)
            {
                // A decisão sobre FileAttributes é testada acima mesmo
                // quando a política local proíbe criar links simbólicos.
                return;
            }

            NativeBuildResult result =
                NativeBuildService.BuildFile(
                    link,
                    Path.Combine(directory, "linked.exe"));
            Equal(
                NativeBuildFailure.InputSymbolicLink,
                result.Failure);
            if (!original.AsSpan().SequenceEqual(
                    File.ReadAllBytes(target)))
            {
                throw new InvalidOperationException(
                    "o build alterou o alvo da fonte simbólica");
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void BuildServiceResolvesDirectorySymbolicLinkAlias()
    {
        string directory = CreateTemporaryTestDirectory();
        string physicalDirectory = Path.Combine(directory, "physical");
        string aliasDirectory = Path.Combine(directory, "alias");
        Directory.CreateDirectory(physicalDirectory);
        string physicalSource =
            Path.Combine(physicalDirectory, "source.clarp");
        string aliasedSource =
            Path.Combine(aliasDirectory, "source.clarp");
        byte[] original = Encoding.UTF8.GetBytes(
            "namespace tests.build.directory_alias;\n"
            + "bi0 main() { finish to 0; }\n");
        File.WriteAllBytes(physicalSource, original);
        try
        {
            try
            {
                Directory.CreateSymbolicLink(
                    aliasDirectory,
                    physicalDirectory);
            }
            catch (Exception exception) when (
                exception is UnauthorizedAccessException
                or IOException
                or PlatformNotSupportedException)
            {
                return;
            }

            string resolvedAlias =
                NativeBuildService.ResolvePathThroughDirectoryLinks(
                    aliasedSource);
            if (!string.Equals(
                    Path.GetFullPath(physicalSource),
                    resolvedAlias,
                    NativeHostSupport.PathComparison))
            {
                throw new InvalidOperationException(
                    "o caminho por diretório simbólico não foi resolvido "
                    + "para o arquivo físico");
            }

            if (NativeHostSupport.IsLinuxX64)
            {
                NativeBuildResult result =
                    NativeBuildService.BuildFile(
                        aliasedSource,
                        physicalSource);
                Equal(
                    NativeBuildFailure.InputOutputCollision,
                    result.Failure);
                if (!original.AsSpan().SequenceEqual(
                        File.ReadAllBytes(physicalSource)))
                {
                    throw new InvalidOperationException(
                        "a colisão por diretório simbólico alterou a fonte");
                }
            }
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static void AllExamplesCompileWithBackend()
    {
        string examplesRoot = Path.Combine(
            Directory.GetParent(FindCorpusRoot())!.FullName,
            "examples");
        string[] sources =
        [
            .. Directory.GetFiles(
                examplesRoot,
                "*.clarp",
                SearchOption.TopDirectoryOnly),
        ];
        Equal(6, sources.Length);

        string outputRoot = CreateTemporaryTestDirectory();
        try
        {
            foreach (string source in sources)
            {
                string output = Path.Combine(
                    outputRoot,
                    Path.GetFileNameWithoutExtension(source) + ".exe");
                NativeBuildResult result =
                    NativeBuildService.BuildFile(source, output);
                if (!result.Success)
                {
                    throw new InvalidOperationException(
                        $"exemplo `{Path.GetFileName(source)}` falhou: "
                        + $"{result.Failure} {result.ErrorMessage}");
                }
            }
        }
        finally
        {
            Directory.Delete(outputRoot, recursive: true);
        }
    }

    private static void BuildCommandPreservesSemanticError()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "rejected",
            "027_argument_type_mismatch.clarp");
        CommandResult result = CommandRouter.Execute(["build", path]);
        Equal(1, result.ExitCode);
        Contains("Executável não gerado.", result.StandardOutput);
        Contains("T3008", result.StandardError);
    }

    private static void CorpusBackendReportsConformance()
    {
        CommandResult result = CommandRouter.Execute(
            ["corpus", "backend", FindCorpusRoot()]);
        Equal(0, result.ExitCode);
        Contains("Devem produzir PE32+:          22", result.StandardOutput);
        Contains("Divergências:                   0", result.StandardOutput);
        Contains(
            "Backend Windows x64 em conformidade",
            result.StandardOutput);
    }

    private static void RunCommandPropagatesExitCode()
    {
        CommandResult result = CommandRouter.Execute(
            [
                "run",
                Path.Combine(
                    FindCorpusRoot(),
                    "accepted",
                    "002_exit_42.clarp"),
            ]);
        Equal(42, result.ExitCode);
        Equal("", result.StandardOutput);
        Equal("", result.StandardError);
        Equal(true, result.WriteStreamsVerbatim);
    }

    private static void RunCommandPreservesUtf8Stdout()
    {
        CommandResult result = CommandRouter.Execute(
            [
                "run",
                Path.Combine(
                    FindCorpusRoot(),
                    "accepted",
                    "017_std_io_write_line.clarp"),
            ]);
        Equal(0, result.ExitCode);
        Equal("Olá, C Larp!\n", result.StandardOutput);
        Equal("", result.StandardError);
        Equal(true, result.WriteStreamsVerbatim);
    }

    private static void RunCommandPreservesStdoutWithoutNewline()
    {
        CommandResult result = CommandRouter.Execute(
            [
                "run",
                Path.Combine(
                    FindCorpusRoot(),
                    "accepted",
                    "018_std_io_write_i32.clarp"),
            ]);
        Equal(0, result.ExitCode);
        Equal("42", result.StandardOutput);
        Equal("", result.StandardError);
        Equal(true, result.WriteStreamsVerbatim);
    }

    private static void RunCommandPreservesStderr()
    {
        CommandResult result = CommandRouter.Execute(
            [
                "run",
                Path.Combine(
                    FindCorpusRoot(),
                    "accepted",
                    "022_std_io_write_error.clarp"),
            ]);
        Equal(0, result.ExitCode);
        Equal("", result.StandardOutput);
        Equal("Falha controlada\n", result.StandardError);
        Equal(true, result.WriteStreamsVerbatim);
    }

    private static void RunCommandRejectsBadUsage()
    {
        CommandResult missing = CommandRouter.Execute(["run"]);
        Equal(2, missing.ExitCode);
        Contains("CLI010", missing.StandardError);

        CommandResult extra = CommandRouter.Execute(
            ["run", "program.clarp", "--", "argument"]);
        Equal(2, extra.ExitCode);
        Contains("CLI010", extra.StandardError);
    }

    private static void RunCommandPreservesSemanticError()
    {
        CommandResult result = CommandRouter.Execute(
            [
                "run",
                Path.Combine(
                    FindCorpusRoot(),
                    "rejected",
                    "027_argument_type_mismatch.clarp"),
            ]);
        Equal(1, result.ExitCode);
        Contains("Programa não executado.", result.StandardOutput);
        Contains("T3008", result.StandardError);
        Equal(false, result.WriteStreamsVerbatim);
    }

    private static void RunCommandRejectsMissingFile()
    {
        string path = Path.Combine(
            FindCorpusRoot(),
            "__missing_run_source__.clarp");
        CommandResult result = CommandRouter.Execute(["run", path]);
        Equal(4, result.ExitCode);
        Contains("CLI004", result.StandardError);
    }

    private static void NativeExecutionCleansTemporaryDirectory()
    {
        NativeExecutionResult result = NativeExecutionService.RunFile(
            Path.Combine(
                FindCorpusRoot(),
                "accepted",
                "001_minimal_main.clarp"));
        if (!result.Success)
        {
            throw new InvalidOperationException(
                $"execução nativa falhou: {result.Failure} "
                + result.ErrorMessage);
        }

        Equal(0, result.ExitCode!.Value);
        Equal("", result.CleanupWarning);
        if (Directory.Exists(result.TemporaryDirectory))
        {
            throw new InvalidOperationException(
                "o diretório temporário permaneceu após a execução");
        }
    }

    private static void NativeExecutionRejectsInvalidTimeout()
    {
        NativeExecutionResult result = NativeExecutionService.RunFile(
            "program.clarp",
            TimeSpan.Zero);
        Equal(
            NativeExecutionFailure.TemporaryStorage,
            result.Failure);
        Contains("tempo limite", result.ErrorMessage);
        Equal("", result.TemporaryDirectory);
    }

    private static void NativeExecutionEnforcesTimeout()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "infinite-loop.clarp");
        File.WriteAllText(
            source,
            """
            namespace tests.run.timeout;

            bi0 main() {
                while (true) {
                }

                finish to 0;
            }
            """,
            new UTF8Encoding(false));
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(
                    source,
                    TimeSpan.FromMilliseconds(150));
            Equal(NativeExecutionFailure.Timeout, result.Failure);
            Contains("150 ms", result.ErrorMessage);
            if (Directory.Exists(result.TemporaryDirectory))
            {
                throw new InvalidOperationException(
                    "timeout deixou o diretório temporário");
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionEnforcesOutputLimit()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "unbounded-output.clarp");
        File.WriteAllText(
            source,
            """
            namespace tests.run.output_limit;

            use<std.io> as io;

            bi0 main() {
                while (true) {
                    io::write_line("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx");
                }

                finish to 0;
            }
            """,
            new UTF8Encoding(false));
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(
                    source,
                    TimeSpan.FromSeconds(10));
            Equal(
                NativeExecutionFailure.OutputLimit,
                result.Failure);
            Equal(
                NativeExecutionService.MaximumCapturedCharacters,
                result.StandardOutput.Length);
            if (Directory.Exists(result.TemporaryDirectory))
            {
                throw new InvalidOperationException(
                    "limite de saída deixou o diretório temporário");
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionEnforcesStderrLimit()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "unbounded-error.clarp");
        string payload = new('e', 256);
        File.WriteAllText(
            source,
            "namespace tests.run.stderr_limit;\n\n"
            + "use<std.io> as io;\n\n"
            + "bi0 main() {\n"
            + "    while (true) {\n"
            + $"        io::write_error(\"{payload}\");\n"
            + "    }\n"
            + "    finish to 0;\n"
            + "}\n",
            new UTF8Encoding(false));
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(
                    source,
                    TimeSpan.FromSeconds(10));
            Equal(
                NativeExecutionFailure.OutputLimit,
                result.Failure);
            Equal(
                NativeExecutionService.MaximumCapturedCharacters,
                result.StandardError.Length);
            Equal("", result.StandardOutput);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionPreservesPartialOutputOnTimeout()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "partial-timeout.clarp");
        File.WriteAllText(
            source,
            """
            namespace tests.run.partial_timeout;

            use<std.io> as io;

            bi0 main() {
                io::write_line("antes");
                io::write_error("erro");
                while (true) {
                }

                finish to 0;
            }
            """,
            new UTF8Encoding(false));
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(
                    source,
                    TimeSpan.FromMilliseconds(200));
            Equal(NativeExecutionFailure.Timeout, result.Failure);
            Equal("antes\n", result.StandardOutput);
            Equal("erro\n", result.StandardError);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionDrainsBothStreams()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "both-streams.clarp");
        File.WriteAllText(
            source,
            """
            namespace tests.run.both_streams;

            use<std.io> as io;

            bi0 main() {
                get i32 as index = 0;
                while (index < 20000) {
                    io::write_line("O");
                    io::write_error("E");
                    index += 1;
                }

                finish to 0;
            }
            """,
            new UTF8Encoding(false));
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(
                    source,
                    TimeSpan.FromSeconds(15));
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    $"drenagem simultânea falhou: {result.Failure} "
                    + result.ErrorMessage);
            }

            Equal(
                string.Concat(Enumerable.Repeat("O\n", 20000)),
                result.StandardOutput);
            Equal(
                string.Concat(Enumerable.Repeat("E\n", 20000)),
                result.StandardError);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionPreservesSiblingExecutable()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "program.clarp");
        string sibling = Path.Combine(root, "program.exe");
        byte[] sentinel = [0x43, 0x4C, 0x41, 0x52, 0x50];
        File.Copy(
            Path.Combine(
                FindCorpusRoot(),
                "accepted",
                "001_minimal_main.clarp"),
            source);
        File.WriteAllBytes(sibling, sentinel);
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(source);
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    $"run isolado falhou: {result.Failure}");
            }

            byte[] after = File.ReadAllBytes(sibling);
            if (!sentinel.AsSpan().SequenceEqual(after))
            {
                throw new InvalidOperationException(
                    "run alterou o executável persistente vizinho");
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionPreservesNonBmpUtf8()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "emoji.clarp");
        File.WriteAllText(
            source,
            """
            namespace tests.run.emoji;

            use<std.io> as io;

            bi0 main() {
                io::write_line("C Larp 🚀");
                finish to 0;
            }
            """,
            new UTF8Encoding(false));
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(source);
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    $"UTF-8 não-BMP falhou: {result.Failure}");
            }

            Equal("C Larp 🚀\n", result.StandardOutput);
            Equal("", result.StandardError);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void NativeExecutionClassifiesPolicyCodes()
    {
        var integrity = new NativeExecutionResult(
            NativeExecutionFailure.ProcessStart,
            NativeErrorCode: 4551);
        var accessPolicy = new NativeExecutionResult(
            NativeExecutionFailure.ProcessStart,
            NativeErrorCode: 1260);
        var accessDenied = new NativeExecutionResult(
            NativeExecutionFailure.ProcessStart,
            NativeErrorCode: 5);
        Equal(true, integrity.PolicyBlocked);
        Equal(true, accessPolicy.PolicyBlocked);
        Equal(false, accessDenied.PolicyBlocked);
    }

    private static void NativeHostSupportRejectsArm64()
    {
        Equal(
            true,
            NativeHostSupport.Evaluate(
                isWindows: true,
                Architecture.X64));
        Equal(
            false,
            NativeHostSupport.Evaluate(
                isWindows: true,
                Architecture.Arm64));
        Equal(
            false,
            NativeHostSupport.Evaluate(
                isWindows: false,
                Architecture.X64));
    }

    private static void NativeExecutionHandlesSourcePathWithSpaces()
    {
        string root = CreateTemporaryTestDirectory();
        string directory = Path.Combine(root, "fonte com espaços");
        Directory.CreateDirectory(directory);
        string source = Path.Combine(directory, "programa teste.clarp");
        File.Copy(
            Path.Combine(
                FindCorpusRoot(),
                "accepted",
                "018_std_io_write_i32.clarp"),
            source);
        try
        {
            NativeExecutionResult result =
                NativeExecutionService.RunFile(source);
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    $"execução em caminho com espaços falhou: "
                    + result.Failure);
            }

            Equal("42", result.StandardOutput);
            Equal("", result.StandardError);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void RunCommandMapsOutputLimit()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "cli-output-limit.clarp");
        string payload = new('x', 32);
        File.WriteAllText(
            source,
            "namespace tests.run.output_limit;\n\n"
            + "use<std.io> as io;\n\n"
            + "bi0 main() {\n"
            + "    while (true) {\n"
            + $"        io::write_line(\"{payload}\");\n"
            + "    }\n"
            + "    finish to 0;\n"
            + "}\n",
            new UTF8Encoding(false));
        try
        {
            CommandResult result =
                CommandRouter.Execute(["run", source]);
            Equal(125, result.ExitCode);
            Equal(true, result.WriteStreamsVerbatim);
            Equal(
                NativeExecutionService.MaximumCapturedCharacters,
                result.StandardOutput.Length);
            Contains("CLI015", result.StandardError);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioEditorBufferHandlesUnicodeTextElements()
    {
        var inserted = new StudioEditorBuffer(
            Path.Combine(
                Path.GetTempPath(),
                "editor-unicode.clarp"),
            "");
        inserted.Insert("Ação 🙂 e\u0301");
        Equal("Ação 🙂 e\u0301", inserted.Text);
        Equal(true, inserted.IsDirty);
        Equal(inserted.Text.Length, inserted.CursorColumn);

        inserted.Backspace();
        Equal("Ação 🙂 ", inserted.Text);
        inserted.Backspace();
        Equal("Ação 🙂", inserted.Text);
        inserted.Backspace();
        Equal("Ação ", inserted.Text);

        var navigated = new StudioEditorBuffer(
            Path.Combine(
                Path.GetTempPath(),
                "editor-emoji.clarp"),
            "A🙂B");
        navigated.MoveRight();
        Equal(1, navigated.CursorColumn);
        navigated.MoveRight();
        Equal(3, navigated.CursorColumn);
        navigated.Delete();
        Equal("A🙂", navigated.Text);
        navigated.Backspace();
        Equal("A", navigated.Text);
        Equal(1, navigated.CursorColumn);
    }

    private static void StudioEditorKeyHandlerEditsText()
    {
        var buffer = new StudioEditorBuffer(
            Path.Combine(
                Path.GetTempPath(),
                "editor-keys.clarp"),
            "");

        Equal(
            StudioEditorAction.None,
            StudioEditorKeyHandler.Apply(
                buffer,
                CharacterKey('a', ConsoleKey.A),
                pageLineCount: 5));
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.Enter),
            pageLineCount: 5);
        StudioEditorKeyHandler.Apply(
            buffer,
            CharacterKey('β', ConsoleKey.B),
            pageLineCount: 5);
        Equal("a\nβ", buffer.Text);
        Equal(1, buffer.CursorLine);
        Equal(1, buffer.CursorColumn);

        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.Home),
            pageLineCount: 5);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.Backspace),
            pageLineCount: 5);
        Equal("aβ", buffer.Text);
        Equal(0, buffer.CursorLine);
        Equal(1, buffer.CursorColumn);

        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.Delete),
            pageLineCount: 5);
        Equal("a", buffer.Text);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.Tab),
            pageLineCount: 5);
        Equal("a   ", buffer.Text);
        Equal(4, buffer.CursorColumn);

        StudioEditorKeyHandler.Apply(
            buffer,
            CharacterKey(
                '{',
                ConsoleKey.D7,
                control: true,
                alt: true),
            pageLineCount: 5);
        Equal("a   {", buffer.Text);
        Equal(true, buffer.IsDirty);
    }

    private static void StudioEditorBufferMovesAndScrolls()
    {
        var buffer = new StudioEditorBuffer(
            Path.Combine(
                Path.GetTempPath(),
                "editor-navigation.clarp"),
            "12345\nx\nabcdef\nfour");
        buffer.MoveTo(0, 4);

        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.DownArrow),
            pageLineCount: 2);
        Equal(1, buffer.CursorLine);
        Equal(1, buffer.CursorColumn);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.DownArrow),
            pageLineCount: 2);
        Equal(2, buffer.CursorLine);
        Equal(4, buffer.CursorColumn);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.PageDown),
            pageLineCount: 2);
        Equal(3, buffer.CursorLine);
        Equal(4, buffer.CursorColumn);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.PageUp),
            pageLineCount: 2);
        Equal(1, buffer.CursorLine);
        Equal(1, buffer.CursorColumn);

        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.Home),
            pageLineCount: 2);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.LeftArrow),
            pageLineCount: 2);
        Equal(0, buffer.CursorLine);
        Equal(5, buffer.CursorColumn);
        StudioEditorKeyHandler.Apply(
            buffer,
            Key(ConsoleKey.RightArrow),
            pageLineCount: 2);
        Equal(1, buffer.CursorLine);
        Equal(0, buffer.CursorColumn);

        buffer.MoveTo(3, 4);
        buffer.EnsureCursorVisible(
            visibleLineCount: 2,
            visibleColumnCount: 3);
        Equal(2, buffer.TopLine);
        Equal(2, buffer.LeftColumn);
        buffer.MoveTo(0, 0);
        buffer.EnsureCursorVisible(
            visibleLineCount: 2,
            visibleColumnCount: 3);
        Equal(0, buffer.TopLine);
        Equal(0, buffer.LeftColumn);
    }

    private static void StudioEditorBufferPreservesLineEndings()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "editor-lines.clarp");
        var lf = new StudioEditorBuffer(
            path,
            "primeira\nsegunda\n");
        Equal("\n", lf.LineEnding);
        Equal(3, lf.LineCount);
        Equal("primeira\nsegunda\n", lf.Text);

        var crlf = new StudioEditorBuffer(
            path,
            "primeira\r\nsegunda\r\n");
        Equal("\r\n", crlf.LineEnding);
        Equal(3, crlf.LineCount);
        Equal("primeira\r\nsegunda\r\n", crlf.Text);

        var withoutFinalNewLine = new StudioEditorBuffer(
            path,
            "primeira\nsegunda");
        Equal(2, withoutFinalNewLine.LineCount);
        Equal("primeira\nsegunda", withoutFinalNewLine.Text);

        var mixed = new StudioEditorBuffer(
            path,
            "primeira\r\nsegunda\n");
        Equal("primeira\r\nsegunda\r\n", mixed.Text);
        Equal(true, mixed.IsDirty);
    }

    private static void StudioEditorKeyHandlerMapsActions()
    {
        var buffer = new StudioEditorBuffer(
            Path.Combine(
                Path.GetTempPath(),
                "editor-actions.clarp"),
            "");
        Equal(
            StudioEditorAction.Help,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.F1),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Run,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.F5),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Check,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.F6),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Build,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.F7),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.BackToCommands,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.Escape),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.BackToCommands,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.F8),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Save,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.S, control: true),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Quit,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.Q, control: true),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Save,
            StudioEditorKeyHandler.Apply(
                buffer,
                CharacterKey('\x13', (ConsoleKey)0),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.Quit,
            StudioEditorKeyHandler.Apply(
                buffer,
                CharacterKey('\x11', (ConsoleKey)0),
                pageLineCount: 10));
        Equal(
            StudioEditorAction.None,
            StudioEditorKeyHandler.Apply(
                buffer,
                Key(ConsoleKey.A, alt: true),
                pageLineCount: 10));
        Equal("", buffer.Text);
        Equal(false, buffer.IsDirty);
    }

    private static void StudioCommandParserSupportsEditorCommands()
    {
        Equal(
            StudioCommandKind.New,
            StudioCommandParser.Parse(
                "new \"novo arquivo.clarp\"").Kind);
        Equal(
            "\"novo arquivo.clarp\"",
            StudioCommandParser.Parse(
                "new \"novo arquivo.clarp\"").Argument);
        Equal(
            StudioCommandKind.New,
            StudioCommandParser.Parse("NOVO exemplo.clarp").Kind);
        Equal(
            StudioCommandKind.Edit,
            StudioCommandParser.Parse("edit").Kind);
        Equal(
            StudioCommandKind.Edit,
            StudioCommandParser.Parse("editar").Kind);
        Equal(
            StudioCommandKind.Save,
            StudioCommandParser.Parse("save").Kind);
        Equal(
            StudioCommandKind.Save,
            StudioCommandParser.Parse("salvar").Kind);
        Equal(
            StudioCommandKind.Close,
            StudioCommandParser.Parse("close").Kind);
        Equal(
            StudioCommandKind.Close,
            StudioCommandParser.Parse("fechar").Kind);
    }

    private static void StudioKeyBindingsSupportEditorShortcuts()
    {
        Equal(
            StudioShortcut.New,
            StudioKeyBindings.Map(
                Key(ConsoleKey.N, control: true)));
        Equal(
            StudioShortcut.Edit,
            StudioKeyBindings.Map(
                Key(ConsoleKey.E, control: true)));
        Equal(
            StudioShortcut.Save,
            StudioKeyBindings.Map(
                Key(ConsoleKey.S, control: true)));
        Equal(
            StudioShortcut.Save,
            StudioKeyBindings.Map(
                CharacterKey('\x13', (ConsoleKey)0)));
        Equal(
            StudioShortcut.Quit,
            StudioKeyBindings.Map(
                CharacterKey('\x11', (ConsoleKey)0)));
        Equal(
            StudioCommandKind.New,
            StudioActionRouter.FromShortcut(StudioShortcut.New));
        Equal(
            StudioCommandKind.Edit,
            StudioActionRouter.FromShortcut(StudioShortcut.Edit));
        Equal(
            StudioCommandKind.Save,
            StudioActionRouter.FromShortcut(StudioShortcut.Save));
    }

    private static void StudioCommandParserSupportsLarpFetch()
    {
        StudioCommandRequest plain =
            StudioCommandParser.Parse("larpfetch");
        Equal(StudioCommandKind.LarpFetch, plain.Kind);
        Equal("", plain.Argument);

        StudioCommandRequest themed =
            StudioCommandParser.Parse("larpfetch roxo");
        Equal(StudioCommandKind.LarpFetch, themed.Kind);
        Equal("roxo", themed.Argument);

        StudioCommandRequest alias =
            StudioCommandParser.Parse("FETCH temas");
        Equal(StudioCommandKind.LarpFetch, alias.Kind);
        Equal("temas", alias.Argument);
    }

    private static void StudioLarpFetchSupportsThemesAndSpecs()
    {
        TextWriter originalOutput = Console.Out;
        TextWriter originalError = Console.Error;
        var capturedOutput = new StringWriter();
        var capturedError = new StringWriter();
        try
        {
            Console.SetOut(capturedOutput);
            Console.SetError(capturedError);

            Equal(
                true,
                TerminalTheme.TryApply(
                    "roxo",
                    out string selected));
            Equal("roxo", selected);
            Equal("roxo", TerminalTheme.CurrentName);
            Equal(
                true,
                TerminalTheme.TryApply(
                    "padrão",
                    out selected));
            Equal("padrao", selected);
            Equal(7, TerminalTheme.AvailableNames.Count);

            string information = string.Join(
                "\n",
                StudioLarpFetch.BuildInformation(document: null));
            Contains(ProductInfo.ProductName, information);
            Contains(ProductInfo.Version, information);
            Contains("Windows x64 PE32+ nativo", information);
            Contains("std.io (7 funcoes)", information);
            Contains("Documento:   nenhum", information);

            var terminal = new StudioTerminal();
            Equal(
                true,
                terminal.ExecuteCommand("larpfetch verde"));
            Equal("verde", TerminalTheme.CurrentName);
            Contains("C LARP", capturedOutput.ToString());
            Contains("Tema:        verde", capturedOutput.ToString());

            capturedOutput.GetStringBuilder().Clear();
            Equal(
                true,
                terminal.ExecuteCommand("larpfetch temas"));
            Contains(
                "Temas disponíveis do C Larp",
                capturedOutput.ToString());
            Contains("* verde (atual)", capturedOutput.ToString());

            Equal(
                true,
                terminal.ExecuteCommand("larpfetch inexistente"));
            Contains(
                "tema desconhecido",
                capturedError.ToString());
            Equal("verde", TerminalTheme.CurrentName);
        }
        finally
        {
            _ = TerminalTheme.TryApply("padrao", out _);
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            capturedOutput.Dispose();
            capturedError.Dispose();
        }
    }

    private static void StudioTerminalDispatchesEditorLifecycle()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(
            root,
            "fluxo do terminal.clarp");
        TextWriter originalOutput = Console.Out;
        TextWriter originalError = Console.Error;
        var capturedOutput = new StringWriter();
        var capturedError = new StringWriter();
        try
        {
            Console.SetOut(capturedOutput);
            Console.SetError(capturedError);
            var workspace = new StudioWorkspace();
            var terminal = new StudioTerminal(workspace);

            Equal(
                true,
                terminal.ExecuteCommand($"new \"{source}\""));
            if (terminal.CurrentDocument is null)
            {
                throw new InvalidOperationException(
                    "o comando new não carregou o editor");
            }

            Equal(true, terminal.CurrentDocument.IsDirty);
            Equal(
                Path.GetFullPath(source),
                terminal.CurrentDocument.FilePath);
            Equal(true, terminal.ExecuteCommand("save"));
            Equal(true, File.Exists(source));
            Equal(false, terminal.CurrentDocument.IsDirty);
            Equal(true, terminal.ExecuteCommand("edit"));
            Equal(true, terminal.ExecuteCommand("check"));
            Equal(true, terminal.ExecuteCommand("close"));
            if (terminal.CurrentDocument is not null)
            {
                throw new InvalidOperationException(
                    "o comando close manteve o documento carregado");
            }

            Equal(true, terminal.ExecuteCommand($"open \"{source}\""));
            if (terminal.CurrentDocument is null)
            {
                throw new InvalidOperationException(
                    "o comando open não carregou o editor");
            }

            Equal(
                Path.GetFullPath(source),
                terminal.CurrentDocument.FilePath);
            Equal("", capturedError.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            capturedOutput.Dispose();
            capturedError.Dispose();
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceCreatesDocumentTemplate()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "meu-programa.clarp");
        try
        {
            var workspace = new StudioWorkspace();
            StudioOperationResult result =
                workspace.CreateDocument(
                    source,
                    out StudioEditorBuffer? document);
            Equal(true, result.Completed);
            if (document is null)
            {
                throw new InvalidOperationException(
                    "o workspace não retornou o novo documento");
            }

            Equal(Path.GetFullPath(source), workspace.CurrentFile!);
            Equal("meu-programa.clarp", document.DisplayName);
            Equal(true, document.IsDirty);
            Equal(false, File.Exists(source));
            Contains(
                "namespace programa_meu_programa;",
                document.Text);
            Contains("bi0 main()", document.Text);
            Equal(
                true,
                workspace.CheckDocument(document).Completed);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceRefusesDocumentOverwrite()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "existente.clarp");
        const string original =
            "namespace tests.original;\n"
            + "bi0 main() { finish to 0; }\n";
        File.WriteAllText(
            source,
            original,
            new UTF8Encoding(false));
        try
        {
            var workspace = new StudioWorkspace();
            StudioOperationResult result =
                workspace.CreateDocument(
                    source,
                    out StudioEditorBuffer? document);
            Equal(false, result.Completed);
            if (document is not null)
            {
                throw new InvalidOperationException(
                    "new retornou um buffer para arquivo existente");
            }

            Contains("já existe", result.StandardError);
            Equal(original, File.ReadAllText(source, Encoding.UTF8));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceSavesUtf8WithoutBomAndReopens()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "utf8.clarp");
        const string text =
            "namespace tests.editor_utf8;\n\n"
            + "use<std.io> as io;\n\n"
            + "bi0 main() {\n"
            + "    io::write_line(\"Olá, C Larp 🙂!\");\n"
            + "    finish to 0;\n"
            + "}\n";
        try
        {
            var workspace = new StudioWorkspace();
            var document = new StudioEditorBuffer(
                source,
                text,
                isDirty: true);
            StudioOperationResult saved =
                workspace.SaveDocument(document);
            Equal(true, saved.Completed);
            Equal(false, document.IsDirty);

            byte[] bytes = File.ReadAllBytes(source);
            if (bytes.Length >= 3
                && bytes[0] == 0xEF
                && bytes[1] == 0xBB
                && bytes[2] == 0xBF)
            {
                throw new InvalidOperationException(
                    "o editor gravou BOM UTF-8");
            }

            Equal(text, new UTF8Encoding(false, true).GetString(bytes));
            StudioOperationResult opened =
                workspace.OpenDocument(
                    source,
                    out StudioEditorBuffer? reopened);
            Equal(true, opened.Completed);
            if (reopened is null)
            {
                throw new InvalidOperationException(
                    "o arquivo salvo não foi reaberto");
            }

            Equal(text, reopened.Text);
            Equal(false, reopened.IsDirty);
            Equal(Path.GetFullPath(source), reopened.FilePath);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceChecksUnsavedBuffer()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "check-buffer.clarp");
        const string invalidDiskText =
            "namespace tests.editor_disk;\n"
            + "bi0 main() {\n"
            + "    get i32 as valor;\n"
            + "    finish to valor;\n"
            + "}\n";
        const string validBufferText =
            "namespace tests.editor_buffer;\n"
            + "bi0 main() { finish to 0; }\n";
        File.WriteAllText(
            source,
            invalidDiskText,
            new UTF8Encoding(false));
        try
        {
            var workspace = new StudioWorkspace();
            Equal(true, workspace.Open(source).Completed);
            var document = new StudioEditorBuffer(
                source,
                validBufferText,
                isDirty: true);

            StudioOperationResult inMemory =
                workspace.CheckDocument(document);
            Equal(true, inMemory.Completed);
            Equal(true, document.IsDirty);
            Equal(false, workspace.Check().Completed);
            Equal(
                invalidDiskText,
                File.ReadAllText(source, Encoding.UTF8));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceBuildDocumentSavesAndEmitsPe()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "build-buffer.clarp");
        string output = Path.Combine(root, "build-buffer.exe");
        const string text =
            "namespace tests.editor_build;\n"
            + "bi0 main() { finish to 0; }\n";
        try
        {
            var workspace = new StudioWorkspace();
            var document = new StudioEditorBuffer(
                source,
                text,
                isDirty: true);
            StudioOperationResult result =
                workspace.BuildDocument(document, output);
            Equal(true, result.Completed);
            Equal(false, document.IsDirty);
            Equal(text, File.ReadAllText(source, Encoding.UTF8));
            Equal(Path.GetFullPath(output), result.ArtifactPath);
            Equal(true, File.Exists(output));
            Equal(
                0,
                PeImageVerifier.Verify(
                    File.ReadAllBytes(output)).Count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceRunDocumentSavesAndExecutes()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "run-buffer.clarp");
        const string text =
            "namespace tests.editor_run;\n\n"
            + "use<std.io> as io;\n\n"
            + "bi0 main() {\n"
            + "    io::write_i32(73);\n"
            + "    finish to 0;\n"
            + "}\n";
        try
        {
            var workspace = new StudioWorkspace();
            var document = new StudioEditorBuffer(
                source,
                text,
                isDirty: true);
            StudioOperationResult result =
                workspace.RunDocument(document);
            Equal(true, result.Completed);
            Equal(true, result.IsProgramExecution);
            Equal(0, result.ProgramExitCode!.Value);
            Equal("73", result.StandardOutput);
            Equal("", result.StandardError);
            Equal(false, document.IsDirty);
            Equal(text, File.ReadAllText(source, Encoding.UTF8));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceFailedSavePreservesFileAndDirty()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "locked.clarp");
        const string original =
            "namespace tests.original;\n"
            + "bi0 main() { finish to 0; }\n";
        const string replacement =
            "namespace tests.replacement;\n"
            + "bi0 main() { finish to 1; }\n";
        File.WriteAllText(
            source,
            original,
            new UTF8Encoding(false));
        try
        {
            var workspace = new StudioWorkspace();
            var document = new StudioEditorBuffer(
                source,
                replacement,
                isDirty: true);
            StudioOperationResult result;
            using (var locked = new FileStream(
                       source,
                       FileMode.Open,
                       FileAccess.ReadWrite,
                       FileShare.None))
            {
                result = workspace.SaveDocument(document);
            }

            Equal(false, result.Completed);
            Equal(true, document.IsDirty);
            Equal(original, File.ReadAllText(source, Encoding.UTF8));
            Equal(
                0,
                Directory.EnumerateFiles(
                    root,
                    "." + Path.GetFileName(source) + ".*.tmp").Count());
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceRefusesExternalFileConflict()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "conflito.clarp");
        string recovered = Path.Combine(root, "recuperado.clarp");
        const string original =
            "namespace tests.original;\n"
            + "bi0 main() { finish to 0; }\n";
        const string external =
            "namespace tests.external;\n"
            + "bi0 main() { finish to 2; }\n";
        File.WriteAllText(
            source,
            original,
            new UTF8Encoding(false));
        try
        {
            var workspace = new StudioWorkspace();
            Equal(
                true,
                workspace.OpenDocument(
                    source,
                    out StudioEditorBuffer? document).Completed);
            if (document is null)
            {
                throw new InvalidOperationException(
                    "o documento do conflito não foi aberto");
            }

            document.MoveEnd();
            document.Insert(" ");
            File.WriteAllText(
                source,
                external,
                new UTF8Encoding(false));

            StudioOperationResult result =
                workspace.SaveDocument(document);
            Equal(false, result.Completed);
            Contains("alterado fora do editor", result.StandardError);
            Equal(true, document.IsDirty);
            Equal(external, File.ReadAllText(source, Encoding.UTF8));

            StudioOperationResult saveAs =
                workspace.SaveDocumentAs(document, recovered);
            Equal(true, saveAs.Completed);
            Equal(false, document.IsDirty);
            Equal(Path.GetFullPath(recovered), document.FilePath);
            Equal(true, File.Exists(recovered));
            Equal(external, File.ReadAllText(source, Encoding.UTF8));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceDetectsExternalDeletionWhenClean()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "removido.clarp");
        const string original =
            "namespace tests.removido;\n"
            + "bi0 main() { finish to 0; }\n";
        File.WriteAllText(
            source,
            original,
            new UTF8Encoding(false));
        try
        {
            var workspace = new StudioWorkspace();
            Equal(
                true,
                workspace.OpenDocument(
                    source,
                    out StudioEditorBuffer? document).Completed);
            if (document is null)
            {
                throw new InvalidOperationException(
                    "o documento removido não foi aberto");
            }

            Equal(false, document.IsDirty);
            File.Delete(source);

            StudioOperationResult? conflict =
                workspace.InspectDocumentDiskState(document);
            if (conflict is null)
            {
                throw new InvalidOperationException(
                    "a remoção externa não foi detectada");
            }

            Equal(false, conflict.Completed);
            Contains(
                "removido fora do editor",
                conflict.StandardError);
            Equal(original, document.Text);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioKeyBindingsCoverContract()
    {
        Equal(
            StudioShortcut.Help,
            StudioKeyBindings.Map(Key(ConsoleKey.F1)));
        Equal(
            StudioShortcut.Open,
            StudioKeyBindings.Map(Key(ConsoleKey.O, control: true)));
        Equal(
            StudioShortcut.Check,
            StudioKeyBindings.Map(Key(ConsoleKey.F6)));
        Equal(
            StudioShortcut.Build,
            StudioKeyBindings.Map(Key(ConsoleKey.F7)));
        Equal(
            StudioShortcut.Run,
            StudioKeyBindings.Map(Key(ConsoleKey.F5)));
        Equal(
            StudioShortcut.Clear,
            StudioKeyBindings.Map(Key(ConsoleKey.L, control: true)));
        Equal(
            StudioShortcut.Quit,
            StudioKeyBindings.Map(Key(ConsoleKey.Q, control: true)));
        Equal(
            StudioShortcut.None,
            StudioKeyBindings.Map(Key(ConsoleKey.A)));
        Equal(
            StudioShortcut.None,
            StudioKeyBindings.Map(
                Key(ConsoleKey.F5, control: true)));
        Equal(
            StudioShortcut.None,
            StudioKeyBindings.Map(
                Key(ConsoleKey.F6, shift: true)));
        Equal(
            StudioShortcut.None,
            StudioKeyBindings.Map(
                Key(ConsoleKey.O, control: true, shift: true)));
        Equal(
            true,
            StudioKeyBindings.ShouldActivate(
                StudioShortcut.Run,
                commandLength: 0));
        Equal(
            false,
            StudioKeyBindings.ShouldActivate(
                StudioShortcut.Run,
                commandLength: 3));
    }

    private static void StudioCommandParserCoversContract()
    {
        Equal(
            StudioCommandKind.Open,
            StudioCommandParser.Parse(
                "open \"C:\\fonte com espaços\\a.clarp\"").Kind);
        Equal(
            "\"C:\\fonte com espaços\\a.clarp\"",
            StudioCommandParser.Parse(
                "open \"C:\\fonte com espaços\\a.clarp\"").Argument);
        Equal(
            StudioCommandKind.Check,
            StudioCommandParser.Parse("CHECK").Kind);
        Equal(
            StudioCommandKind.Build,
            StudioCommandParser.Parse("build\tsaida.exe").Kind);
        Equal(
            "saida.exe",
            StudioCommandParser.Parse("build\tsaida.exe").Argument);
        Equal(
            StudioCommandKind.Run,
            StudioCommandParser.Parse("run").Kind);
        Equal(
            StudioCommandKind.Status,
            StudioCommandParser.Parse("status").Kind);
        Equal(
            StudioCommandKind.Clear,
            StudioCommandParser.Parse("clear").Kind);
        Equal(
            StudioCommandKind.Help,
            StudioCommandParser.Parse("help").Kind);
        Equal(
            StudioCommandKind.Quit,
            StudioCommandParser.Parse("exit").Kind);
        Equal(
            StudioCommandKind.Unknown,
            StudioCommandParser.Parse("debug").Kind);
        Equal(
            StudioCommandKind.Empty,
            StudioCommandParser.Parse("  ").Kind);
    }

    private static void StudioActionRouterConnectsShortcuts()
    {
        Equal(
            StudioCommandKind.Help,
            StudioActionRouter.FromShortcut(StudioShortcut.Help));
        Equal(
            StudioCommandKind.Open,
            StudioActionRouter.FromShortcut(StudioShortcut.Open));
        Equal(
            StudioCommandKind.Check,
            StudioActionRouter.FromShortcut(StudioShortcut.Check));
        Equal(
            StudioCommandKind.Build,
            StudioActionRouter.FromShortcut(StudioShortcut.Build));
        Equal(
            StudioCommandKind.Run,
            StudioActionRouter.FromShortcut(StudioShortcut.Run));
        Equal(
            StudioCommandKind.Clear,
            StudioActionRouter.FromShortcut(StudioShortcut.Clear));
        Equal(
            StudioCommandKind.Quit,
            StudioActionRouter.FromShortcut(StudioShortcut.Quit));
    }

    private static void StudioTerminalDispatchesToWorkspace()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "terminal-flow.clarp");
        File.Copy(
            Path.Combine(
                FindCorpusRoot(),
                "accepted",
                "001_minimal_main.clarp"),
            source);
        TextWriter originalOutput = Console.Out;
        TextWriter originalError = Console.Error;
        var capturedOutput = new StringWriter();
        var capturedError = new StringWriter();
        try
        {
            Console.SetOut(capturedOutput);
            Console.SetError(capturedError);
            var workspace = new StudioWorkspace();
            var terminal = new StudioTerminal(workspace);

            Equal(
                true,
                terminal.ExecuteCommand($"open \"{source}\""));
            Equal(Path.GetFullPath(source), workspace.CurrentFile!);
            Equal(
                true,
                terminal.ExecuteShortcut(StudioShortcut.Check));
            Contains(
                "Arquivo semanticamente válido.",
                capturedOutput.ToString());
            Equal("", capturedError.ToString());
        }
        finally
        {
            Console.SetOut(originalOutput);
            Console.SetError(originalError);
            capturedOutput.Dispose();
            capturedError.Dispose();
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceRequiresCurrentFile()
    {
        var workspace = new StudioWorkspace();
        StudioOperationResult check = workspace.Check();
        StudioOperationResult build = workspace.Build();
        StudioOperationResult run = workspace.Run();
        Equal(false, check.Completed);
        Equal(false, build.Completed);
        Equal(false, run.Completed);
        Contains("nenhum arquivo selecionado", check.StandardError);
        Contains("nenhum arquivo selecionado", build.StandardError);
        Contains("nenhum arquivo selecionado", run.StandardError);
    }

    private static void StudioWorkspaceOpensQuotedPath()
    {
        string root = CreateTemporaryTestDirectory();
        string directory = Path.Combine(root, "pasta com espaços");
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "arquivo teste.clarp");
        File.WriteAllText(
            path,
            "namespace tests.studio;\n"
            + "bi0 main() { finish to 0; }\n",
            new UTF8Encoding(false));
        try
        {
            var workspace = new StudioWorkspace();
            StudioOperationResult result =
                workspace.Open($"\"{path}\"");
            Equal(true, result.Completed);
            Equal(Path.GetFullPath(path), workspace.CurrentFile!);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceRejectsInvalidPath()
    {
        var workspace = new StudioWorkspace();
        StudioOperationResult result = workspace.Open("bad\0path.clarp");
        Equal(false, result.Completed);
        Contains("inválido", result.StandardError);
    }

    private static void StudioWorkspaceChecksCurrentFile()
    {
        var workspace = new StudioWorkspace();
        StudioOperationResult opened = workspace.Open(
            Path.Combine(
                FindCorpusRoot(),
                "accepted",
                "014_function_add.clarp"));
        Equal(true, opened.Completed);
        StudioOperationResult result = workspace.Check();
        Equal(true, result.Completed);
        Contains("Arquivo semanticamente válido.", result.StandardOutput);
        Equal("", result.StandardError);
    }

    private static void StudioWorkspaceBuildsCurrentFile()
    {
        string root = CreateTemporaryTestDirectory();
        string source = Path.Combine(root, "studio-build.clarp");
        File.Copy(
            Path.Combine(
                FindCorpusRoot(),
                "accepted",
                "001_minimal_main.clarp"),
            source);
        try
        {
            var workspace = new StudioWorkspace();
            Equal(true, workspace.Open(source).Completed);
            StudioOperationResult result = workspace.Build();
            Equal(true, result.Completed);
            if (!File.Exists(result.ArtifactPath))
            {
                throw new InvalidOperationException(
                    "o Studio não criou o executável");
            }

            Equal(
                0,
                PeImageVerifier.Verify(
                    File.ReadAllBytes(result.ArtifactPath)).Count);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void StudioWorkspaceRunsCurrentFile()
    {
        var workspace = new StudioWorkspace();
        Equal(
            true,
            workspace.Open(
                Path.Combine(
                    FindCorpusRoot(),
                    "accepted",
                    "018_std_io_write_i32.clarp")).Completed);
        StudioOperationResult result = workspace.Run();
        Equal(true, result.Completed);
        Equal(true, result.IsProgramExecution);
        Equal(0, result.ProgramExitCode!.Value);
        Equal(true, result.Succeeded);
        Equal("42", result.StandardOutput);
        Equal("", result.StandardError);
    }

    private static void StudioWorkspaceMarksNonzeroExit()
    {
        var workspace = new StudioWorkspace();
        Equal(
            true,
            workspace.Open(
                Path.Combine(
                    FindCorpusRoot(),
                    "accepted",
                    "002_exit_42.clarp")).Completed);
        StudioOperationResult result = workspace.Run();
        Equal(true, result.Completed);
        Equal(false, result.Succeeded);
        Equal(42, result.ProgramExitCode!.Value);
    }

    private static ConsoleKeyInfo Key(
        ConsoleKey key,
        bool control = false,
        bool shift = false,
        bool alt = false) =>
        new(
            keyChar: '\0',
            key,
            shift,
            alt,
            control);

    private static ConsoleKeyInfo CharacterKey(
        char value,
        ConsoleKey key,
        bool shift = false,
        bool alt = false,
        bool control = false) =>
        new(
            value,
            key,
            shift,
            alt,
            control);

    private static NativeCompilationResult CompileNativeProgram(
        string members,
        bool requireSuccess = true)
    {
        string source = "namespace tests.backend;\n\n" + members + "\n";
        NativeCompilationResult result = WindowsX64Backend.Compile(
            new SourceText(source, "backend.clarp"));
        if (requireSuccess && !result.Success)
        {
            throw new InvalidOperationException(
                "compilação nativa falhou: "
                + string.Join(
                    ", ",
                    result.IrResult.SemanticResult.Diagnostics.Select(
                        item => item.Code))
                + string.Join(
                    ", ",
                    result.Diagnostics.Select(item => item.ToString())));
        }

        return result;
    }

    private static byte[] RequireNativeImage(
        NativeCompilationResult result)
    {
        if (!result.Success || result.Image is null)
        {
            throw new InvalidOperationException(
                "o backend não produziu uma imagem nativa válida");
        }

        return result.Image;
    }

    private static string CreateTemporaryTestDirectory()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "clarp-smoke-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static TypedIrResult LowerProgram(string members)
    {
        string source = "namespace tests.ir;\n\n" + members + "\n";
        TypedIrResult result = TypedIrLowerer.Lower(
            new SourceText(source, "typed-ir.clarp"));
        if (!result.Success)
        {
            throw new InvalidOperationException(
                "lowering falhou: "
                + string.Join(
                    ", ",
                    result.SemanticResult.Diagnostics.Select(item => item.Code))
                + string.Join(", ", result.VerificationErrors));
        }

        return result;
    }

    private static void ValidateIrSpan(TextSpan span, int sourceLength)
    {
        if (span.Start < 0
            || span.Length < 0
            || span.End > sourceLength)
        {
            throw new InvalidOperationException(
                $"span de IR inválido: {span}");
        }
    }

    private static SemanticAnalysisResult AnalyzeProgram(string members)
    {
        string source = "namespace tests.semantic;\n\n" + members + "\n";
        return SemanticAnalyzer.Analyze(
            new SourceText(source, "semantic.clarp"));
    }

    private static void EqualDiagnostic(
        string expected,
        IReadOnlyList<CLarp.Compiler.Diagnostics.SourceDiagnostic> diagnostics)
    {
        Equal(1, diagnostics.Count);
        Equal(expected, diagnostics[0].Code);
    }

    private static ParseResult ParseProgram(string members)
    {
        string source = "namespace tests.program;\n\n" + members + "\n";
        return Parser.Parse(new SourceText(source, "program.clarp"));
    }

    private static ExpressionSyntax ParseFinishExpression(string expression)
    {
        ParseResult result = ParseProgram(
            $"bi0 main() {{ finish to {expression}; }}");
        if (!result.Success)
        {
            throw new InvalidOperationException(
                string.Join(
                    ", ",
                    result.Diagnostics.Select(item => item.Code)));
        }

        MainDeclarationSyntax main =
            result.Root.Members.OfType<MainDeclarationSyntax>().Single();
        var finish = (FinishStatementSyntax)main.Body.Statements.Single();
        return finish.Expression!;
    }

    private static BinaryExpressionSyntax RequireBinary(
        ExpressionSyntax expression,
        TokenKind operatorKind)
    {
        if (expression is not BinaryExpressionSyntax binary)
        {
            throw new InvalidOperationException(
                $"esperava BinaryExpression; recebeu {expression.Kind}");
        }

        Equal(operatorKind, binary.OperatorToken.Kind);
        return binary;
    }

    private static void ValidateTreeSpans(
        ISyntaxElement element,
        int sourceLength)
    {
        if (element.Span.Start < 0
            || element.Span.Length < 0
            || element.Span.End > sourceLength)
        {
            throw new InvalidOperationException(
                $"span inválido: {element.Span}");
        }

        if (element is not SyntaxNode node)
        {
            return;
        }

        foreach (ISyntaxElement child in node.GetChildren())
        {
            ValidateTreeSpans(child, sourceLength);
        }
    }

    private static string FindCorpusRoot()
    {
        foreach (string start in new[]
                 {
                     Environment.CurrentDirectory,
                     AppContext.BaseDirectory,
                 })
        {
            var directory = new DirectoryInfo(start);
            while (directory is not null)
            {
                string candidate = Path.Combine(
                    directory.FullName,
                    "corpus",
                    "manifest.json");
                if (File.Exists(candidate))
                {
                    return Path.GetDirectoryName(candidate)!;
                }

                directory = directory.Parent;
            }
        }

        throw new DirectoryNotFoundException(
            "não foi possível encontrar corpus/manifest.json");
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[ok] {name}");
        }
        catch (Exception exception)
        {
            _failed++;
            Console.Error.WriteLine($"[falha] {name}: {exception.Message}");
        }
    }

    private static void Equal<T>(T expected, T actual)
        where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"esperado `{expected}`, encontrado `{actual}`");
        }
    }

    private static void Contains(string expected, string actual)
    {
        if (!actual.Contains(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"texto esperado não encontrado: `{expected}`");
        }
    }
}
