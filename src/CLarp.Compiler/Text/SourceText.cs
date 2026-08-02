using System.Text;

namespace CLarp.Compiler.Text;

public sealed class SourceText
{
    private static readonly UTF8Encoding StrictUtf8 =
        new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private readonly int[] _lineStarts;

    public SourceText(string content, string path = "<memória>")
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
        Path = string.IsNullOrWhiteSpace(path) ? "<memória>" : path;
        _lineStarts = BuildLineStarts(content);
    }

    public string Content { get; }

    public string Path { get; }

    public int Length => Content.Length;

    public int LineCount => _lineStarts.Length;

    public char this[int index] => Content[index];

    public static SourceText Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        string fullPath = System.IO.Path.GetFullPath(path);
        byte[] bytes = File.ReadAllBytes(fullPath);
        int offset = HasUtf8Bom(bytes) ? 3 : 0;
        string content = StrictUtf8.GetString(bytes, offset, bytes.Length - offset);
        return new SourceText(content, fullPath);
    }

    public string Slice(TextSpan span)
    {
        ValidateSpan(span);
        return Content.Substring(span.Start, span.Length);
    }

    public LinePosition GetLinePosition(int offset)
    {
        if (offset < 0 || offset > Length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset));
        }

        int index = Array.BinarySearch(_lineStarts, offset);
        int lineIndex = index >= 0 ? index : ~index - 1;
        return new LinePosition(
            Line: lineIndex + 1,
            Column: offset - _lineStarts[lineIndex] + 1);
    }

    public string GetLineText(int oneBasedLine)
    {
        if (oneBasedLine < 1 || oneBasedLine > LineCount)
        {
            throw new ArgumentOutOfRangeException(nameof(oneBasedLine));
        }

        int lineIndex = oneBasedLine - 1;
        int start = _lineStarts[lineIndex];
        int end = lineIndex + 1 < _lineStarts.Length
            ? _lineStarts[lineIndex + 1]
            : Length;

        while (end > start
               && (Content[end - 1] == '\r' || Content[end - 1] == '\n'))
        {
            end--;
        }

        return Content.Substring(start, end - start);
    }

    private static int[] BuildLineStarts(string content)
    {
        var starts = new List<int> { 0 };

        for (int index = 0; index < content.Length; index++)
        {
            if (content[index] == '\r')
            {
                if (index + 1 < content.Length && content[index + 1] == '\n')
                {
                    index++;
                }

                starts.Add(index + 1);
            }
            else if (content[index] == '\n')
            {
                starts.Add(index + 1);
            }
        }

        return [.. starts];
    }

    private static bool HasUtf8Bom(IReadOnlyList<byte> bytes) =>
        bytes.Count >= 3
        && bytes[0] == 0xEF
        && bytes[1] == 0xBB
        && bytes[2] == 0xBF;

    private void ValidateSpan(TextSpan span)
    {
        if (span.Start < 0 || span.Length < 0 || span.End > Length)
        {
            throw new ArgumentOutOfRangeException(nameof(span));
        }
    }
}
