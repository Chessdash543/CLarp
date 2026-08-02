using System.Text.Json;
using CLarp.Compiler.Backend;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Corpus;

public static class BackendCorpusVerifier
{
    public static BackendCorpusReport Verify(string corpusRoot)
    {
        string root = Path.GetFullPath(corpusRoot);
        string manifestPath = Path.Combine(root, "manifest.json");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(manifestPath)) ?? throw new InvalidDataException(
            "manifesto do corpus não pôde ser carregado");
        var mismatches = new List<BackendCorpusMismatch>();
        int expectedImages = 0;
        int skippedRejected = 0;
        long totalImageBytes = 0;

        foreach (CorpusCase corpusCase in manifest.Cases)
        {
            if (corpusCase.Expect == "reject")
            {
                skippedRejected++;
                continue;
            }

            expectedImages++;
            string path = Path.Combine(
                root,
                corpusCase.Path.Replace(
                    '/',
                    Path.DirectorySeparatorChar));
            try
            {
                SourceText source = SourceText.Load(path);
                NativeCompilationResult first =
                    WindowsX64Backend.Compile(source);
                if (!first.Success || first.Image is null)
                {
                    mismatches.Add(
                        new BackendCorpusMismatch(
                            corpusCase.Id,
                            DescribeFailure(first)));
                    continue;
                }

                NativeCompilationResult second =
                    WindowsX64Backend.Compile(source);
                if (!second.Success
                    || second.Image is null
                    || !first.Image.AsSpan()
                        .SequenceEqual(second.Image))
                {
                    mismatches.Add(
                        new BackendCorpusMismatch(
                            corpusCase.Id,
                            "imagem PE32+ não é determinística"));
                    continue;
                }

                IReadOnlyList<string> imageErrors =
                    PeImageVerifier.Verify(first.Image);
                if (imageErrors.Count > 0)
                {
                    mismatches.Add(
                        new BackendCorpusMismatch(
                            corpusCase.Id,
                            "imagem PE32+ inválida: "
                            + string.Join("; ", imageErrors)));
                    continue;
                }

                totalImageBytes += first.Image.Length;
            }
            catch (Exception exception)
            {
                mismatches.Add(
                    new BackendCorpusMismatch(
                        corpusCase.Id,
                        $"backend lançou {exception.GetType().Name}: "
                        + exception.Message));
            }
        }

        return new BackendCorpusReport(
            manifest.Cases.Count,
            expectedImages,
            skippedRejected,
            totalImageBytes,
            mismatches);
    }

    private static string DescribeFailure(
        NativeCompilationResult result)
    {
        if (result.IrResult.SemanticResult.Diagnostics.Count > 0)
        {
            return "front-end rejeitou o caso aceito: "
                + string.Join(
                    ", ",
                    result.IrResult.SemanticResult.Diagnostics.Select(
                        item => item.Code));
        }

        if (result.Diagnostics.Count > 0)
        {
            return string.Join(
                "; ",
                result.Diagnostics.Select(item => item.ToString()));
        }

        return "backend não produziu imagem sem diagnóstico";
    }
}
