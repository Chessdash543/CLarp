namespace CLarp.Compiler.Corpus;

public sealed record CorpusValidationIssue(
    string Code,
    string Message,
    string? CaseId = null)
{
    public override string ToString()
    {
        string prefix = CaseId is null ? "" : $"[{CaseId}] ";
        return $"{Code}: {prefix}{Message}";
    }
}

