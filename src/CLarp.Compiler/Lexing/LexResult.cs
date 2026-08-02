using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Lexing;

public sealed class LexResult
{
    public LexResult(
        SourceText source,
        IReadOnlyList<SyntaxToken> tokens,
        IReadOnlyList<SourceDiagnostic> diagnostics)
    {
        Source = source;
        Tokens = tokens;
        Diagnostics = diagnostics;
    }

    public SourceText Source { get; }

    public IReadOnlyList<SyntaxToken> Tokens { get; }

    public IReadOnlyList<SourceDiagnostic> Diagnostics { get; }

    public bool Success => Diagnostics.Count == 0;
}
