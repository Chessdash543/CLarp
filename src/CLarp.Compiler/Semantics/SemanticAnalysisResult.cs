using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Parsing;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Semantics;

public sealed class SemanticAnalysisResult
{
    public SemanticAnalysisResult(
        SourceText source,
        ParseResult parseResult,
        SemanticModel model,
        IReadOnlyList<SourceDiagnostic> semanticDiagnostics)
    {
        Source = source;
        ParseResult = parseResult;
        Model = model;
        SemanticDiagnostics = semanticDiagnostics;
        Diagnostics =
        [
            .. parseResult.Diagnostics,
            .. semanticDiagnostics,
        ];
    }

    public SourceText Source { get; }

    public ParseResult ParseResult { get; }

    public SemanticModel Model { get; }

    public IReadOnlyList<SourceDiagnostic> SemanticDiagnostics { get; }

    public IReadOnlyList<SourceDiagnostic> Diagnostics { get; }

    public bool Success => Diagnostics.Count == 0;
}
