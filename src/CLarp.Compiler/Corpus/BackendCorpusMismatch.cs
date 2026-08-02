namespace CLarp.Compiler.Corpus;

public sealed record BackendCorpusMismatch(
    string CaseId,
    string Message);
