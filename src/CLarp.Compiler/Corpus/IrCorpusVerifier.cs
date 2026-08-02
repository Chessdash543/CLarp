using System.Text.Json;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Corpus;

public static class IrCorpusVerifier
{
    public static IrCorpusReport Verify(string corpusRoot)
    {
        string root = Path.GetFullPath(corpusRoot);
        string manifestPath = Path.Combine(root, "manifest.json");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(manifestPath)) ?? throw new InvalidDataException(
            "manifesto do corpus não pôde ser carregado");
        var mismatches = new List<IrCorpusMismatch>();
        int expectedLowered = 0;
        int skippedRejected = 0;

        foreach (CorpusCase corpusCase in manifest.Cases)
        {
            if (corpusCase.Expect == "reject")
            {
                skippedRejected++;
                continue;
            }

            expectedLowered++;
            string path = Path.Combine(
                root,
                corpusCase.Path.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            try
            {
                TypedIrResult result =
                    TypedIrLowerer.Lower(SourceText.Load(path));
                if (!result.Success || result.Program is null)
                {
                    string details =
                        result.SemanticResult.Diagnostics.Count > 0
                            ? string.Join(
                                ", ",
                                result.SemanticResult.Diagnostics.Select(
                                    item => item.Code))
                            : string.Join(
                                "; ",
                                result.VerificationErrors);
                    mismatches.Add(
                        new IrCorpusMismatch(
                            corpusCase.Id,
                            "não produziu IR válida: " + details));
                    continue;
                }

                string first = TypedIrFormatter.Format(result.Program);
                string second = TypedIrFormatter.Format(result.Program);
                if (!string.Equals(
                        first,
                        second,
                        StringComparison.Ordinal))
                {
                    mismatches.Add(
                        new IrCorpusMismatch(
                            corpusCase.Id,
                            "formatação da IR não é determinística"));
                }

                if (result.Program.Functions.Count == 0
                    || result.Program.Functions.All(
                        function => function.Name != "main"))
                {
                    mismatches.Add(
                        new IrCorpusMismatch(
                            corpusCase.Id,
                            "IR não contém a função de entrada `main`"));
                }
            }
            catch (Exception exception)
            {
                mismatches.Add(
                    new IrCorpusMismatch(
                        corpusCase.Id,
                        $"lowering lançou {exception.GetType().Name}: "
                        + exception.Message));
            }
        }

        return new IrCorpusReport(
            manifest.Cases.Count,
            expectedLowered,
            skippedRejected,
            mismatches);
    }
}
