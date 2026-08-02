using System.Text;

namespace CLarp.Compiler.Corpus;

public sealed class CorpusValidationReport
{
    public CorpusValidationReport(
        int total,
        int accepted,
        int rejected,
        IReadOnlyList<CorpusValidationIssue> issues)
    {
        Total = total;
        Accepted = accepted;
        Rejected = rejected;
        Issues = issues;
    }

    public int Total { get; }

    public int Accepted { get; }

    public int Rejected { get; }

    public IReadOnlyList<CorpusValidationIssue> Issues { get; }

    public bool Success => Issues.Count == 0;

    public string ToDisplayString()
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Corpus");
        builder.AppendLine("==============");
        builder.AppendLine($"Casos:       {Total}");
        builder.AppendLine($"Aceitos:     {Accepted}");
        builder.AppendLine($"Rejeitados:  {Rejected}");
        builder.AppendLine($"Problemas:   {Issues.Count}");
        builder.AppendLine();

        if (Success)
        {
            builder.Append("Corpus estruturalmente válido.");
            return builder.ToString();
        }

        builder.AppendLine("Falhas:");
        foreach (CorpusValidationIssue issue in Issues)
        {
            builder.Append("  - ");
            builder.AppendLine(issue.ToString());
        }

        return builder.ToString().TrimEnd();
    }
}

