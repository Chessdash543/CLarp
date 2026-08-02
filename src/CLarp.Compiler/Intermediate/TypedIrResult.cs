using CLarp.Compiler.Semantics;

namespace CLarp.Compiler.Intermediate;

public sealed class TypedIrResult
{
    public TypedIrResult(
        SemanticAnalysisResult semanticResult,
        IrProgram? program,
        IReadOnlyList<string> verificationErrors)
    {
        SemanticResult = semanticResult;
        Program = program;
        VerificationErrors = verificationErrors;
    }

    public SemanticAnalysisResult SemanticResult { get; }

    public IrProgram? Program { get; }

    public IReadOnlyList<string> VerificationErrors { get; }

    public bool Success =>
        SemanticResult.Success
        && Program is not null
        && VerificationErrors.Count == 0;
}
