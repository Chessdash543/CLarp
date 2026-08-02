using System.Text;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Diagnostics;

public static class DiagnosticFormatter
{
    public static string Format(SourceDiagnostic diagnostic)
    {
        LinePosition position =
            diagnostic.Source.GetLinePosition(diagnostic.Span.Start);
        string lineText = diagnostic.Source.GetLineText(position.Line);
        int markerStart = Math.Min(position.Column - 1, lineText.Length);
        int rawMarkerLength = Math.Min(
            diagnostic.Span.Length,
            lineText.Length - markerStart);
        string markerText = rawMarkerLength > 0
            ? lineText.Substring(markerStart, rawMarkerLength)
            : "";
        int markerLength = Math.Max(1, ExpandTabs(markerText).Length);
        string lineNumber = position.Line.ToString();
        string gutter = new(' ', lineNumber.Length);
        string markerPrefix = lineText[..markerStart];
        string markerIndent = new(' ', ExpandTabs(markerPrefix).Length);

        var builder = new StringBuilder();
        builder.Append(diagnostic.Source.Path);
        builder.Append('(');
        builder.Append(position.Line);
        builder.Append(',');
        builder.Append(position.Column);
        builder.Append("): erro[");
        builder.Append(diagnostic.Code);
        builder.Append("]: ");
        builder.AppendLine(diagnostic.Message);
        builder.Append(gutter);
        builder.AppendLine(" |");
        builder.Append(lineNumber);
        builder.Append(" | ");
        builder.AppendLine(ExpandTabs(lineText));
        builder.Append(gutter);
        builder.Append(" | ");
        builder.Append(markerIndent);
        builder.Append(new string('^', markerLength));
        return builder.ToString();
    }

    public static string FormatAll(
        IEnumerable<SourceDiagnostic> diagnostics) =>
        string.Join(
            Environment.NewLine + Environment.NewLine,
            diagnostics.Select(Format));

    private static string ExpandTabs(string text) => text.Replace("\t", "    ");
}
