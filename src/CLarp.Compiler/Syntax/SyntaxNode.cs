using CLarp.Compiler.Lexing;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Syntax;

public abstract record SyntaxNode : ISyntaxElement
{
    public abstract SyntaxKind Kind { get; }

    public TextSpan Span
    {
        get
        {
            ISyntaxElement[] children = [.. GetChildren()];
            if (children.Length == 0)
            {
                return new TextSpan(0, 0);
            }

            return TextSpan.FromBounds(
                children[0].Span.Start,
                children[^1].Span.End);
        }
    }

    public abstract IEnumerable<ISyntaxElement> GetChildren();

    protected static IEnumerable<ISyntaxElement> Interleave<T>(
        IReadOnlyList<T> nodes,
        IReadOnlyList<SyntaxToken> separators)
        where T : ISyntaxElement
    {
        for (int index = 0; index < nodes.Count; index++)
        {
            yield return nodes[index];
            if (index < separators.Count)
            {
                yield return separators[index];
            }
        }
    }
}

public abstract record MemberSyntax : SyntaxNode;

public abstract record StatementSyntax : SyntaxNode;

public abstract record ExpressionSyntax : SyntaxNode;
