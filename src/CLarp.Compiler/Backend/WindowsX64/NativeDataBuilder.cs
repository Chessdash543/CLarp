using System.Buffers.Binary;
using System.Text;

namespace CLarp.Compiler.Backend.WindowsX64;

internal sealed class NativeDataBuilder
{
    private readonly List<byte> _bytes = [];
    private readonly Dictionary<string, int> _labels =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _strings =
        new(StringComparer.Ordinal);
    private int _nextString;

    public int Length => _bytes.Count;

    public void AddRaw(string label, params byte[] bytes)
    {
        MarkLabel(label);
        _bytes.AddRange(bytes);
    }

    public string AddString(string value)
    {
        if (_strings.TryGetValue(value, out string? existing))
        {
            return existing;
        }

        Align(8);
        byte[] utf8 = Encoding.UTF8.GetBytes(value);
        Span<byte> length = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(length, utf8.Length);
        foreach (byte item in length)
        {
            _bytes.Add(item);
        }

        string label = $"string.{_nextString++}";
        MarkLabel(label);
        _bytes.AddRange(utf8);
        _strings.Add(value, label);
        return label;
    }

    public int GetLabelOffset(string label)
    {
        if (!_labels.TryGetValue(label, out int offset))
        {
            throw new NativeImageException(
                "B5004",
                $"dado nativo inexistente `{label}`.");
        }

        return offset;
    }

    public byte[] ToArray() => _bytes.ToArray();

    private void MarkLabel(string label)
    {
        if (!_labels.TryAdd(label, _bytes.Count))
        {
            throw new NativeImageException(
                "B5004",
                $"rótulo de dados duplicado `{label}`.");
        }
    }

    private void Align(int alignment)
    {
        while (_bytes.Count % alignment != 0)
        {
            _bytes.Add(0);
        }
    }
}
