using System.Text;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Syntax;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Parsing;

public static class AstFormatter
{
    public static string Format(ParseResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp AST");
        builder.AppendLine("==========");
        builder.Append("Arquivo: ");
        builder.AppendLine(result.Source.Path);
        builder.Append("Diagnósticos léxicos: ");
        builder.AppendLine(result.LexResult.Diagnostics.Count.ToString());
        builder.Append("Diagnósticos sintáticos: ");
        builder.AppendLine(result.ParserDiagnostics.Count.ToString());
        builder.AppendLine();
        WriteElement(
            builder,
            result.Source,
            result.Root,
            "",
            isLast: true);
        return builder.ToString().TrimEnd();
    }

    private static void WriteElement(
        StringBuilder builder,
        SourceText source,
        ISyntaxElement element,
        string indent,
        bool isLast)
    {
        builder.Append(indent);
        builder.Append(isLast ? "└── " : "├── ");

        if (element is SyntaxToken token)
        {
            WriteToken(builder, source, token);
            return;
        }

        var node = (SyntaxNode)element;
        LinePosition position = source.GetLinePosition(node.Span.Start);
        builder.Append(node.Kind);
        builder.Append(" @");
        builder.Append(position);
        builder.AppendLine();

        ISyntaxElement[] children = [.. node.GetChildren()];
        string childIndent = indent + (isLast ? "    " : "│   ");
        for (int index = 0; index < children.Length; index++)
        {
            WriteElement(
                builder,
                source,
                children[index],
                childIndent,
                index == children.Length - 1);
        }
    }

    private static void WriteToken(
        StringBuilder builder,
        SourceText source,
        SyntaxToken token)
    {
        LinePosition position = source.GetLinePosition(token.Span.Start);
        builder.Append(token.Kind);
        if (token.IsMissing)
        {
            builder.Append(" <ausente>");
        }
        else if (token.Kind == TokenKind.EndOfFileToken)
        {
            builder.Append(" `<eof>`");
        }
        else
        {
            builder.Append(" `");
            builder.Append(Escape(token.Text));
            builder.Append('`');
        }

        builder.Append(" @");
        builder.Append(position);
        builder.AppendLine();
    }

    private static string Escape(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\0", "\\0", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal);
}
