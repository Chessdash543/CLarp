using CLarp.Compiler.Text;

namespace CLarp.Compiler.Syntax;

public interface ISyntaxElement
{
    TextSpan Span { get; }
}
