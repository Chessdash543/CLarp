using System.Text;

namespace CLarp.Compiler.Corpus;

public sealed class LexicalCorpusReport
{
    public LexicalCorpusReport(
        int total,
        int expectedClean,
        int expectedRejected,
        IReadOnlyList<LexicalCorpusMismatch> mismatches)
    {
        Total = total;
        ExpectedClean = expectedClean;
        ExpectedRejected = expectedRejected;
        Mismatches = mismatches;
    }

    public int Total { get; }

    public int ExpectedClean { get; }

    public int ExpectedRejected { get; }

    public IReadOnlyList<LexicalCorpusMismatch> Mismatches { get; }

    public bool Success => Mismatches.Count == 0;

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Lexer × Corpus");
        builder.AppendLine("=====================");
        builder.AppendLine($"Casos:                       {Total}");
        builder.AppendLine($"Devem passar pelo lexer:     {ExpectedClean}");
        builder.AppendLine($"Rejeições léxicas esperadas: {ExpectedRejected}");
        builder.AppendLine($"Divergências:                {Mismatches.Count}");

        if (Mismatches.Count == 0)
        {
            builder.AppendLine();
            builder.Append("Lexer em conformidade com o corpus.");
            return builder.ToString();
        }

        builder.AppendLine();
        foreach (LexicalCorpusMismatch mismatch in Mismatches)
        {
            builder.Append("- ");
            builder.Append(mismatch.CaseId);
            builder.Append(": ");
            builder.AppendLine(mismatch.Message);
        }

        return builder.ToString().TrimEnd();
    }
}
