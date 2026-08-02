using System.Buffers.Binary;

namespace CLarp.Compiler.Backend.WindowsX64;

internal enum NativeFixupTargetKind
{
    Text,
    ReadOnlyData,
    WritableData,
    ImportAddress,
}

internal sealed record NativeFixup(
    int DisplacementOffset,
    NativeFixupTargetKind TargetKind,
    string TargetName);

internal sealed class X64CodeBuffer
{
    private readonly List<byte> _bytes = [];
    private readonly Dictionary<string, int> _labels =
        new(StringComparer.Ordinal);
    private readonly List<NativeFixup> _fixups = [];

    public int Position => _bytes.Count;

    public IReadOnlyDictionary<string, int> Labels => _labels;

    public void MarkLabel(string name)
    {
        if (!_labels.TryAdd(name, Position))
        {
            throw new NativeImageException(
                "B5003",
                $"rótulo nativo duplicado `{name}`.");
        }
    }

    public int GetLabelOffset(string name)
    {
        if (!_labels.TryGetValue(name, out int offset))
        {
            throw new NativeImageException(
                "B5003",
                $"rótulo nativo inexistente `{name}`.");
        }

        return offset;
    }

    public void WriteByte(byte value) => _bytes.Add(value);

    public void WriteBytes(params byte[] values) =>
        _bytes.AddRange(values);

    public void WriteInt32(int value)
    {
        Span<byte> buffer = stackalloc byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(buffer, value);
        foreach (byte item in buffer)
        {
            _bytes.Add(item);
        }
    }

    public void WriteInt64(long value)
    {
        Span<byte> buffer = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64LittleEndian(buffer, value);
        foreach (byte item in buffer)
        {
            _bytes.Add(item);
        }
    }

    public void EmitCall(string targetLabel)
    {
        WriteByte(0xE8);
        AddFixup(NativeFixupTargetKind.Text, targetLabel);
    }

    public void EmitJump(string targetLabel)
    {
        WriteByte(0xE9);
        AddFixup(NativeFixupTargetKind.Text, targetLabel);
    }

    public void EmitConditionalJump(
        byte conditionOpcode,
        string targetLabel)
    {
        WriteBytes(0x0F, conditionOpcode);
        AddFixup(NativeFixupTargetKind.Text, targetLabel);
    }

    public void EmitCallImport(string importName)
    {
        WriteBytes(0xFF, 0x15);
        AddFixup(
            NativeFixupTargetKind.ImportAddress,
            importName);
    }

    public void EmitLeaRaxData(string dataLabel)
    {
        WriteBytes(0x48, 0x8D, 0x05);
        AddFixup(
            NativeFixupTargetKind.ReadOnlyData,
            dataLabel);
    }

    public void EmitLeaRcxData(string dataLabel)
    {
        WriteBytes(0x48, 0x8D, 0x0D);
        AddFixup(
            NativeFixupTargetKind.ReadOnlyData,
            dataLabel);
    }

    public void EmitLeaR10WritableData(string dataLabel)
    {
        WriteBytes(0x4C, 0x8D, 0x15);
        AddFixup(
            NativeFixupTargetKind.WritableData,
            dataLabel);
    }

    public byte[] Resolve(
        int textRva,
        Func<NativeFixupTargetKind, string, int> targetResolver)
    {
        byte[] result = _bytes.ToArray();
        foreach (NativeFixup fixup in _fixups)
        {
            int targetRva = targetResolver(
                fixup.TargetKind,
                fixup.TargetName);
            int nextInstructionRva =
                checked(textRva + fixup.DisplacementOffset + sizeof(int));
            long displacement =
                (long)targetRva - nextInstructionRva;
            if (displacement < int.MinValue
                || displacement > int.MaxValue)
            {
                throw new NativeImageException(
                    "B5004",
                    $"destino `{fixup.TargetName}` está fora do "
                    + "alcance RIP-relative.");
            }

            BinaryPrimitives.WriteInt32LittleEndian(
                result.AsSpan(
                    fixup.DisplacementOffset,
                    sizeof(int)),
                (int)displacement);
        }

        return result;
    }

    private void AddFixup(
        NativeFixupTargetKind kind,
        string targetName)
    {
        int displacementOffset = Position;
        WriteInt32(0);
        _fixups.Add(
            new NativeFixup(
                displacementOffset,
                kind,
                targetName));
    }
}
