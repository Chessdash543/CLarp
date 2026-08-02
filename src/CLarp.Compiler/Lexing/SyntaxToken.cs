using CLarp.Compiler.Text;
using CLarp.Compiler.Syntax;

namespace CLarp.Compiler.Lexing;

public sealed record SyntaxToken(
    TokenKind Kind,
    TextSpan Span,
    string Text,
    object? Value = null,
    bool IsMissing = false) : ISyntaxElement;
