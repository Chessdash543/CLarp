using System.Text;

namespace CLarp.Compiler.Corpus;

public sealed class BackendCorpusReport
{
    public BackendCorpusReport(
        int total,
        int expectedImages,
        int skippedRejected,
        long totalImageBytes,
        IReadOnlyList<BackendCorpusMismatch> mismatches)
    {
        Total = total;
        ExpectedImages = expectedImages;
        SkippedRejected = skippedRejected;
        TotalImageBytes = totalImageBytes;
        Mismatches = mismatches;
    }

    public int Total { get; }

    public int ExpectedImages { get; }

    public int SkippedRejected { get; }

    public long TotalImageBytes { get; }

    public IReadOnlyList<BackendCorpusMismatch> Mismatches { get; }

    public bool Success => Mismatches.Count == 0;

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Backend Windows x64 × Corpus");
        builder.AppendLine("==================================");
        builder.AppendLine($"Casos:                         {Total}");
        builder.AppendLine($"Devem produzir PE32+:          {ExpectedImages}");
        builder.AppendLine($"Rejeitados antes do backend:   {SkippedRejected}");
        builder.AppendLine($"Bytes nativos produzidos:      {TotalImageBytes}");
        builder.AppendLine($"Divergências:                   {Mismatches.Count}");

        if (Success)
        {
            builder.AppendLine();
            builder.Append(
                "Backend Windows x64 em conformidade com o corpus.");
            return builder.ToString();
        }

        builder.AppendLine();
        foreach (BackendCorpusMismatch mismatch in Mismatches)
        {
            builder.Append("- ");
            builder.Append(mismatch.CaseId);
            builder.Append(": ");
            builder.AppendLine(mismatch.Message);
        }

        return builder.ToString().TrimEnd();
    }
}
