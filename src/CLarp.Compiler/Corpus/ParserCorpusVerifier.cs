using System.Text.Json;
using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Parsing;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Corpus;

public static class ParserCorpusVerifier
{
    public static ParserCorpusReport Verify(string corpusRoot)
    {
        string root = Path.GetFullPath(corpusRoot);
        string manifestPath = Path.Combine(root, "manifest.json");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(manifestPath)) ?? throw new InvalidDataException(
            "manifesto do corpus não pôde ser carregado");
        var mismatches = new List<ParserCorpusMismatch>();
        int skippedLexical = 0;
        int expectedRejected = 0;

        foreach (CorpusCase corpusCase in manifest.Cases)
        {
            string path = Path.Combine(
                root,
                corpusCase.Path.Replace('/', Path.DirectorySeparatorChar));
            SourceText source = SourceText.Load(path);
            LexResult lexResult = Lexer.Lex(source);

            if (corpusCase.Expect == "reject"
                && corpusCase.Phase == "lexer")
            {
                skippedLexical++;
                continue;
            }

            ParseResult result = Parser.Parse(lexResult);
            if (lexResult.Diagnostics.Count > 0)
            {
                mismatches.Add(
                    new ParserCorpusMismatch(
                        corpusCase.Id,
                        "produziu erro léxico inesperado antes do parser"));
                continue;
            }

            bool shouldReject =
                corpusCase.Expect == "reject"
                && corpusCase.Phase == "parser";
            if (!shouldReject)
            {
                if (result.ParserDiagnostics.Count > 0)
                {
                    mismatches.Add(
                        new ParserCorpusMismatch(
                            corpusCase.Id,
                            "esperava passagem sintática limpa, mas recebeu "
                            + string.Join(
                                ", ",
                                result.ParserDiagnostics.Select(
                                    diagnostic => diagnostic.Code))));
                }

                continue;
            }

            expectedRejected++;
            string expectedCode = corpusCase.ExpectedDiagnostic!;
            SourceDiagnostic[] actual = [.. result.ParserDiagnostics];
            if (actual.Length != 1 || actual[0].Code != expectedCode)
            {
                string actualCodes = actual.Length == 0
                    ? "nenhum diagnóstico"
                    : string.Join(
                        ", ",
                        actual.Select(diagnostic => diagnostic.Code));
                mismatches.Add(
                    new ParserCorpusMismatch(
                        corpusCase.Id,
                        $"esperava somente {expectedCode}; recebeu "
                        + actualCodes));
                continue;
            }

            string needle = corpusCase.Needle!;
            int needleStart = source.Content.IndexOf(
                needle,
                StringComparison.Ordinal);
            int needleEnd = needleStart + needle.Length;
            bool overlapsNeedle =
                actual[0].Span.Start < needleEnd
                && needleStart < actual[0].Span.End;
            if (!overlapsNeedle)
            {
                mismatches.Add(
                    new ParserCorpusMismatch(
                        corpusCase.Id,
                        $"{expectedCode} não aponta para o trecho esperado"));
            }
        }

        int expectedClean =
            manifest.Cases.Count - skippedLexical - expectedRejected;
        return new ParserCorpusReport(
            manifest.Cases.Count,
            skippedLexical,
            expectedClean,
            expectedRejected,
            mismatches);
    }
}
