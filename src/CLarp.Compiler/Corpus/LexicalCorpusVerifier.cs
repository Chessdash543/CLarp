using System.Text.Json;
using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Corpus;

public static class LexicalCorpusVerifier
{
    public static LexicalCorpusReport Verify(string corpusRoot)
    {
        string root = Path.GetFullPath(corpusRoot);
        string manifestPath = Path.Combine(root, "manifest.json");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(manifestPath)) ?? throw new InvalidDataException(
            "manifesto do corpus não pôde ser carregado");
        var mismatches = new List<LexicalCorpusMismatch>();
        int expectedRejected = 0;

        foreach (CorpusCase corpusCase in manifest.Cases)
        {
            string path = Path.Combine(
                root,
                corpusCase.Path.Replace('/', Path.DirectorySeparatorChar));
            LexResult result = Lexer.Lex(SourceText.Load(path));
            bool shouldReject =
                corpusCase.Expect == "reject"
                && corpusCase.Phase == "lexer";

            if (!shouldReject)
            {
                if (result.Diagnostics.Count > 0)
                {
                    mismatches.Add(
                        new LexicalCorpusMismatch(
                            corpusCase.Id,
                            "esperava passagem limpa, mas recebeu "
                            + string.Join(
                                ", ",
                                result.Diagnostics.Select(
                                    diagnostic => diagnostic.Code))));
                }

                continue;
            }

            expectedRejected++;
            string expectedCode = corpusCase.ExpectedDiagnostic!;
            string[] actualCodes =
            [
                .. result.Diagnostics.Select(diagnostic => diagnostic.Code),
            ];

            if (actualCodes.Length != 1 || actualCodes[0] != expectedCode)
            {
                string actual = actualCodes.Length == 0
                    ? "nenhum diagnóstico"
                    : string.Join(", ", actualCodes);
                mismatches.Add(
                    new LexicalCorpusMismatch(
                        corpusCase.Id,
                        $"esperava somente {expectedCode}; recebeu {actual}"));
                continue;
            }

            string needle = corpusCase.Needle!;
            int needleStart = result.Source.Content.IndexOf(
                needle,
                StringComparison.Ordinal);
            int needleEnd = needleStart + needle.Length;
            SourceDiagnostic diagnostic = result.Diagnostics[0];
            bool overlapsNeedle =
                diagnostic.Span.Start < needleEnd
                && needleStart < diagnostic.Span.End;

            if (!overlapsNeedle)
            {
                mismatches.Add(
                    new LexicalCorpusMismatch(
                        corpusCase.Id,
                        $"{expectedCode} não aponta para o trecho esperado"));
            }
        }

        return new LexicalCorpusReport(
            manifest.Cases.Count,
            manifest.Cases.Count - expectedRejected,
            expectedRejected,
            mismatches);
    }
}
