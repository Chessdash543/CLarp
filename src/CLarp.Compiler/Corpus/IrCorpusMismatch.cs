namespace CLarp.Compiler.Corpus;

public sealed record IrCorpusMismatch(
    string CaseId,
    string Message);
