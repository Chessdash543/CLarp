using System.Text.Json;
using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Parsing;
using CLarp.Compiler.Semantics;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Corpus;

public static class SemanticCorpusVerifier
{
    private static readonly HashSet<string> SemanticPhases =
        new(StringComparer.Ordinal)
        {
            "resolution",
            "type",
            "verifier",
        };

    public static SemanticCorpusReport Verify(string corpusRoot)
    {
        string root = Path.GetFullPath(corpusRoot);
        string manifestPath = Path.Combine(root, "manifest.json");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(manifestPath)) ?? throw new InvalidDataException(
            "manifesto do corpus não pôde ser carregado");
        var mismatches = new List<SemanticCorpusMismatch>();
        int skippedFrontEnd = 0;
        int expectedRejected = 0;

        foreach (CorpusCase corpusCase in manifest.Cases)
        {
            if (corpusCase.Expect == "reject"
                && corpusCase.Phase is "lexer" or "parser")
            {
                skippedFrontEnd++;
                continue;
            }

            string path = Path.Combine(
                root,
                corpusCase.Path.Replace('/', Path.DirectorySeparatorChar));
            SourceText source = SourceText.Load(path);
            ParseResult parseResult = Parser.Parse(source);
            if (!parseResult.Success)
            {
                mismatches.Add(
                    new SemanticCorpusMismatch(
                        corpusCase.Id,
                        "produziu erro de front-end inesperado antes da "
                        + "semântica"));
                continue;
            }

            SemanticAnalysisResult result =
                SemanticAnalyzer.Analyze(parseResult);
            bool shouldReject =
                corpusCase.Expect == "reject"
                && SemanticPhases.Contains(corpusCase.Phase);
            if (!shouldReject)
            {
                if (result.SemanticDiagnostics.Count > 0)
                {
                    mismatches.Add(
                        new SemanticCorpusMismatch(
                            corpusCase.Id,
                            "esperava análise limpa, mas recebeu "
                            + string.Join(
                                ", ",
                                result.SemanticDiagnostics.Select(
                                    diagnostic => diagnostic.Code))));
                }

                continue;
            }

            expectedRejected++;
            string expectedCode = corpusCase.ExpectedDiagnostic!;
            SourceDiagnostic[] actual =
            [
                .. result.SemanticDiagnostics,
            ];
            if (actual.Length != 1 || actual[0].Code != expectedCode)
            {
                string actualCodes = actual.Length == 0
                    ? "nenhum diagnóstico"
                    : string.Join(
                        ", ",
                        actual.Select(diagnostic => diagnostic.Code));
                mismatches.Add(
                    new SemanticCorpusMismatch(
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
                    new SemanticCorpusMismatch(
                        corpusCase.Id,
                        $"{expectedCode} não aponta para o trecho esperado"));
            }
        }

        int expectedClean =
            manifest.Cases.Count - skippedFrontEnd - expectedRejected;
        return new SemanticCorpusReport(
            manifest.Cases.Count,
            skippedFrontEnd,
            expectedClean,
            expectedRejected,
            mismatches);
    }
}
