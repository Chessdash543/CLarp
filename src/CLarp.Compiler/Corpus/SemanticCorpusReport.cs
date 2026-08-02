using System.Text;

namespace CLarp.Compiler.Corpus;

public sealed class SemanticCorpusReport
{
    public SemanticCorpusReport(
        int total,
        int skippedFrontEnd,
        int expectedClean,
        int expectedRejected,
        IReadOnlyList<SemanticCorpusMismatch> mismatches)
    {
        Total = total;
        SkippedFrontEnd = skippedFrontEnd;
        ExpectedClean = expectedClean;
        ExpectedRejected = expectedRejected;
        Mismatches = mismatches;
    }

    public int Total { get; }

    public int SkippedFrontEnd { get; }

    public int ExpectedClean { get; }

    public int ExpectedRejected { get; }

    public IReadOnlyList<SemanticCorpusMismatch> Mismatches { get; }

    public bool Success => Mismatches.Count == 0;

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Semântica × Corpus");
        builder.AppendLine("=========================");
        builder.AppendLine($"Casos:                         {Total}");
        builder.AppendLine($"Interrompidos antes da análise: {SkippedFrontEnd}");
        builder.AppendLine($"Devem passar pela semântica:    {ExpectedClean}");
        builder.AppendLine($"Rejeições semânticas esperadas: {ExpectedRejected}");
        builder.AppendLine($"Divergências:                   {Mismatches.Count}");

        if (Mismatches.Count == 0)
        {
            builder.AppendLine();
            builder.Append("Análise semântica em conformidade com o corpus.");
            return builder.ToString();
        }

        builder.AppendLine();
        foreach (SemanticCorpusMismatch mismatch in Mismatches)
        {
            builder.Append("- ");
            builder.Append(mismatch.CaseId);
            builder.Append(": ");
            builder.AppendLine(mismatch.Message);
        }

        return builder.ToString().TrimEnd();
    }
}
