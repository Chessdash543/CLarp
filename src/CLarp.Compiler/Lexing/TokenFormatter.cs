using System.Text;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Lexing;

public static class TokenFormatter
{
    public static string Format(LexResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Tokens");
        builder.AppendLine("=============");
        builder.Append("Arquivo: ");
        builder.AppendLine(result.Source.Path);
        builder.Append("Tokens: ");
        builder.AppendLine(result.Tokens.Count.ToString());
        builder.Append("Diagnósticos léxicos: ");
        builder.AppendLine(result.Diagnostics.Count.ToString());
        builder.AppendLine();

        foreach (SyntaxToken token in result.Tokens)
        {
            LinePosition position =
                result.Source.GetLinePosition(token.Span.Start);
            builder.Append(position.Line.ToString().PadLeft(4));
            builder.Append(':');
            builder.Append(position.Column.ToString().PadRight(4));
            builder.Append(' ');
            builder.Append(token.Kind.ToString().PadRight(27));
            builder.Append(' ');
            builder.Append('`');
            builder.Append(
                token.Kind == TokenKind.EndOfFileToken
                    ? "<eof>"
                    : Escape(token.Text));
            builder.Append('`');

            string? value = FormatValue(token.Value);
            if (value is not null)
            {
                builder.Append("  valor=");
                builder.Append(value);
            }

            builder.AppendLine();
        }

        return builder.ToString().TrimEnd();
    }

    private static string? FormatValue(object? value) =>
        value switch
        {
            null => null,
            string text => $"\"{Escape(text)}\"",
            IntegerLiteralValue integer =>
                $"{integer.Value} (base={integer.Radix}, "
                + $"sufixo={integer.Suffix.ToString().ToLowerInvariant()})",
            _ => value.ToString(),
        };

    private static string Escape(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\0", "\\0", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal)
            .Replace("`", "\\`", StringComparison.Ordinal);
}
