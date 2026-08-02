using System.Globalization;

namespace CLarp.Studio;

public sealed class StudioEditorBuffer
{
    private readonly List<string> _lines;
    private int? _preferredColumn;

    public StudioEditorBuffer(
        string filePath,
        string text,
        bool isDirty = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        ArgumentNullException.ThrowIfNull(text);

        FilePath = Path.GetFullPath(filePath);
        LineEnding = DetectNewLine(text);
        _lines = SplitLines(text);
        IsDirty =
            isDirty
            || !string.Equals(
                Text,
                text,
                StringComparison.Ordinal);
    }

    public string FilePath { get; private set; }

    public string DisplayName => Path.GetFileName(FilePath);

    public IReadOnlyList<string> Lines => _lines;

    public int LineCount => _lines.Count;

    public int CursorLine { get; private set; }

    public int CursorColumn { get; private set; }

    public int TopLine { get; private set; }

    public int LeftColumn { get; private set; }

    public bool IsDirty { get; private set; }

    public string LineEnding { get; }

    public string Text => string.Join(LineEnding, _lines);

    internal bool HasDiskSnapshot { get; private set; }

    internal bool ExpectedFileExists { get; private set; }

    internal string ExpectedFileHash { get; private set; } = "";

    public void Insert(char value) =>
        Insert(value.ToString());

    public void Insert(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Length == 0)
        {
            return;
        }

        string normalized = value
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        string[] parts = normalized.Split('\n');
        for (int index = 0; index < parts.Length; index++)
        {
            if (parts[index].Length > 0)
            {
                InsertInline(parts[index]);
            }

            if (index + 1 < parts.Length)
            {
                InsertNewLine(markDirty: false);
            }
        }

        IsDirty = true;
        _preferredColumn = null;
    }

    public void NewLine() =>
        InsertNewLine(markDirty: true);

    public void Backspace()
    {
        if (CursorColumn > 0)
        {
            string line = _lines[CursorLine];
            int previous = PreviousTextElementStart(
                line,
                CursorColumn);
            _lines[CursorLine] = line.Remove(
                previous,
                CursorColumn - previous);
            CursorColumn = previous;
            IsDirty = true;
            _preferredColumn = null;
            return;
        }

        if (CursorLine == 0)
        {
            return;
        }

        string current = _lines[CursorLine];
        int previousLine = CursorLine - 1;
        int joinColumn = _lines[previousLine].Length;
        _lines[previousLine] += current;
        _lines.RemoveAt(CursorLine);
        CursorLine = previousLine;
        CursorColumn = joinColumn;
        IsDirty = true;
        _preferredColumn = null;
    }

    public void Delete()
    {
        string line = _lines[CursorLine];
        if (CursorColumn < line.Length)
        {
            int next = NextTextElementEnd(line, CursorColumn);
            _lines[CursorLine] = line.Remove(
                CursorColumn,
                next - CursorColumn);
            IsDirty = true;
            _preferredColumn = null;
            return;
        }

        if (CursorLine + 1 >= _lines.Count)
        {
            return;
        }

        _lines[CursorLine] += _lines[CursorLine + 1];
        _lines.RemoveAt(CursorLine + 1);
        IsDirty = true;
        _preferredColumn = null;
    }

    public void MoveLeft()
    {
        if (CursorColumn > 0)
        {
            CursorColumn = PreviousTextElementStart(
                _lines[CursorLine],
                CursorColumn);
        }
        else if (CursorLine > 0)
        {
            CursorLine--;
            CursorColumn = _lines[CursorLine].Length;
        }

        _preferredColumn = null;
    }

    public void MoveRight()
    {
        string line = _lines[CursorLine];
        if (CursorColumn < line.Length)
        {
            CursorColumn = NextTextElementEnd(
                line,
                CursorColumn);
        }
        else if (CursorLine + 1 < _lines.Count)
        {
            CursorLine++;
            CursorColumn = 0;
        }

        _preferredColumn = null;
    }

    public void MoveUp()
    {
        if (CursorLine == 0)
        {
            return;
        }

        _preferredColumn ??= CursorColumn;
        CursorLine--;
        CursorColumn = ClampToTextElementBoundary(
            _lines[CursorLine],
            Math.Min(_preferredColumn.Value, _lines[CursorLine].Length));
    }

    public void MoveDown()
    {
        if (CursorLine + 1 >= _lines.Count)
        {
            return;
        }

        _preferredColumn ??= CursorColumn;
        CursorLine++;
        CursorColumn = ClampToTextElementBoundary(
            _lines[CursorLine],
            Math.Min(_preferredColumn.Value, _lines[CursorLine].Length));
    }

    public void MoveHome()
    {
        CursorColumn = 0;
        _preferredColumn = null;
    }

    public void MoveEnd()
    {
        CursorColumn = _lines[CursorLine].Length;
        _preferredColumn = null;
    }

    public void MovePageUp(int lineCount)
    {
        if (lineCount <= 0)
        {
            return;
        }

        _preferredColumn ??= CursorColumn;
        CursorLine = Math.Max(0, CursorLine - lineCount);
        CursorColumn = ClampToTextElementBoundary(
            _lines[CursorLine],
            Math.Min(_preferredColumn.Value, _lines[CursorLine].Length));
    }

    public void MovePageDown(int lineCount)
    {
        if (lineCount <= 0)
        {
            return;
        }

        _preferredColumn ??= CursorColumn;
        CursorLine = Math.Min(
            _lines.Count - 1,
            CursorLine + lineCount);
        CursorColumn = ClampToTextElementBoundary(
            _lines[CursorLine],
            Math.Min(_preferredColumn.Value, _lines[CursorLine].Length));
    }

    public void MoveTo(int line, int column)
    {
        CursorLine = Math.Clamp(line, 0, _lines.Count - 1);
        CursorColumn = ClampToTextElementBoundary(
            _lines[CursorLine],
            Math.Clamp(column, 0, _lines[CursorLine].Length));
        _preferredColumn = null;
    }

    public void EnsureCursorVisible(
        int visibleLineCount,
        int visibleColumnCount)
    {
        visibleLineCount = Math.Max(1, visibleLineCount);
        visibleColumnCount = Math.Max(1, visibleColumnCount);

        if (CursorLine < TopLine)
        {
            TopLine = CursorLine;
        }
        else if (CursorLine >= TopLine + visibleLineCount)
        {
            TopLine = CursorLine - visibleLineCount + 1;
        }

        if (CursorColumn < LeftColumn)
        {
            LeftColumn = CursorColumn;
        }
        else if (CursorColumn >= LeftColumn + visibleColumnCount)
        {
            LeftColumn =
                CursorColumn - visibleColumnCount + 1;
        }

        TopLine = Math.Clamp(
            TopLine,
            0,
            Math.Max(0, _lines.Count - visibleLineCount));
        LeftColumn = Math.Max(0, LeftColumn);
        LeftColumn = ClampToTextElementBoundary(
            _lines[CursorLine],
            Math.Min(LeftColumn, _lines[CursorLine].Length));
    }

    public void MarkSaved()
    {
        IsDirty = false;
    }

    internal void ExpectNewFile()
    {
        HasDiskSnapshot = true;
        ExpectedFileExists = false;
        ExpectedFileHash = "";
    }

    internal void RecordDiskSnapshot(string hash)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hash);
        HasDiskSnapshot = true;
        ExpectedFileExists = true;
        ExpectedFileHash = hash;
    }

    internal void ChangeFilePath(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = Path.GetFullPath(filePath);
    }

    private void InsertInline(string value)
    {
        string line = _lines[CursorLine];
        _lines[CursorLine] = line.Insert(CursorColumn, value);
        CursorColumn += value.Length;
    }

    private void InsertNewLine(bool markDirty)
    {
        string line = _lines[CursorLine];
        string before = line[..CursorColumn];
        string after = line[CursorColumn..];
        _lines[CursorLine] = before;
        _lines.Insert(CursorLine + 1, after);
        CursorLine++;
        CursorColumn = 0;
        IsDirty |= markDirty;
        _preferredColumn = null;
    }

    private static List<string> SplitLines(string text)
    {
        string normalized = text
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');
        var lines = normalized.Split('\n').ToList();
        if (lines.Count == 0)
        {
            lines.Add("");
        }

        return lines;
    }

    private static string DetectNewLine(string text) =>
        text.Contains("\r\n", StringComparison.Ordinal)
            ? "\r\n"
            : "\n";

    private static int PreviousTextElementStart(
        string text,
        int index)
    {
        int[] starts = StringInfo.ParseCombiningCharacters(text);
        for (int position = starts.Length - 1; position >= 0; position--)
        {
            if (starts[position] < index)
            {
                return starts[position];
            }
        }

        return 0;
    }

    private static int NextTextElementEnd(
        string text,
        int index)
    {
        int[] starts = StringInfo.ParseCombiningCharacters(text);
        for (int position = 0; position < starts.Length; position++)
        {
            if (starts[position] > index)
            {
                return starts[position];
            }
        }

        return text.Length;
    }

    private static int ClampToTextElementBoundary(
        string text,
        int index)
    {
        if (index <= 0 || index >= text.Length)
        {
            return Math.Clamp(index, 0, text.Length);
        }

        int[] starts = StringInfo.ParseCombiningCharacters(text);
        int previous = 0;
        foreach (int start in starts)
        {
            if (start == index)
            {
                return index;
            }

            if (start > index)
            {
                return previous;
            }

            previous = start;
        }

        return previous;
    }
}
