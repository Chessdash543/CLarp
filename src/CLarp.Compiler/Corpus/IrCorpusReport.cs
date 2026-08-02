using System.Text;

namespace CLarp.Compiler.Corpus;

public sealed class IrCorpusReport
{
    public IrCorpusReport(
        int total,
        int expectedLowered,
        int skippedRejected,
        IReadOnlyList<IrCorpusMismatch> mismatches)
    {
        Total = total;
        ExpectedLowered = expectedLowered;
        SkippedRejected = skippedRejected;
        Mismatches = mismatches;
    }

    public int Total { get; }

    public int ExpectedLowered { get; }

    public int SkippedRejected { get; }

    public IReadOnlyList<IrCorpusMismatch> Mismatches { get; }

    public bool Success => Mismatches.Count == 0;

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp IR Tipada × Corpus");
        builder.AppendLine("=========================");
        builder.AppendLine($"Casos:                         {Total}");
        builder.AppendLine($"Devem produzir IR:             {ExpectedLowered}");
        builder.AppendLine($"Rejeitados antes da IR:        {SkippedRejected}");
        builder.AppendLine($"Divergências:                   {Mismatches.Count}");

        if (Success)
        {
            builder.AppendLine();
            builder.Append("IR tipada em conformidade com o corpus.");
            return builder.ToString();
        }

        builder.AppendLine();
        foreach (IrCorpusMismatch mismatch in Mismatches)
        {
            builder.Append("- ");
            builder.Append(mismatch.CaseId);
            builder.Append(": ");
            builder.AppendLine(mismatch.Message);
        }

        return builder.ToString().TrimEnd();
    }
}
