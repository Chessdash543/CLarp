using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Syntax;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Parsing;

public sealed class ParseResult
{
    public ParseResult(
        SourceText source,
        LexResult lexResult,
        CompilationUnitSyntax root,
        IReadOnlyList<SourceDiagnostic> parserDiagnostics)
    {
        Source = source;
        LexResult = lexResult;
        Root = root;
        ParserDiagnostics = parserDiagnostics;
        Diagnostics =
        [
            .. lexResult.Diagnostics,
            .. parserDiagnostics,
        ];
    }

    public SourceText Source { get; }

    public LexResult LexResult { get; }

    public CompilationUnitSyntax Root { get; }

    public IReadOnlyList<SourceDiagnostic> ParserDiagnostics { get; }

    public IReadOnlyList<SourceDiagnostic> Diagnostics { get; }

    public bool Success => Diagnostics.Count == 0;
}
