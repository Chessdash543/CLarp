using System.Text;

namespace CLarp.Compiler.Corpus;

public sealed class ParserCorpusReport
{
    public ParserCorpusReport(
        int total,
        int skippedLexical,
        int expectedClean,
        int expectedRejected,
        IReadOnlyList<ParserCorpusMismatch> mismatches)
    {
        Total = total;
        SkippedLexical = skippedLexical;
        ExpectedClean = expectedClean;
        ExpectedRejected = expectedRejected;
        Mismatches = mismatches;
    }

    public int Total { get; }

    public int SkippedLexical { get; }

    public int ExpectedClean { get; }

    public int ExpectedRejected { get; }

    public IReadOnlyList<ParserCorpusMismatch> Mismatches { get; }

    public bool Success => Mismatches.Count == 0;

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Parser × Corpus");
        builder.AppendLine("======================");
        builder.AppendLine($"Casos:                          {Total}");
        builder.AppendLine($"Ignorados após erro léxico:     {SkippedLexical}");
        builder.AppendLine($"Devem passar pelo parser:       {ExpectedClean}");
        builder.AppendLine($"Rejeições sintáticas esperadas: {ExpectedRejected}");
        builder.AppendLine($"Divergências:                   {Mismatches.Count}");

        if (Mismatches.Count == 0)
        {
            builder.AppendLine();
            builder.Append("Parser em conformidade com o corpus.");
            return builder.ToString();
        }

        builder.AppendLine();
        foreach (ParserCorpusMismatch mismatch in Mismatches)
        {
            builder.Append("- ");
            builder.Append(mismatch.CaseId);
            builder.Append(": ");
            builder.AppendLine(mismatch.Message);
        }

        return builder.ToString().TrimEnd();
    }
}
