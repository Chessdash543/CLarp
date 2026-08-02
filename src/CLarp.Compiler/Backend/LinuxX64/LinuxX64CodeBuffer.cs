using System.Buffers.Binary;

namespace CLarp.Compiler.Backend.LinuxX64;

internal enum LinuxFixupTargetKind
{
    Text,
    ReadOnlyData,
}

internal sealed record LinuxNativeFixup(
    int DisplacementOffset,
    LinuxFixupTargetKind TargetKind,
    string TargetName);

internal sealed class LinuxX64CodeBuffer
{
    private readonly List<byte> _bytes = [];
    private readonly Dictionary<string, int> _labels =
        new(StringComparer.Ordinal);
    private readonly List<LinuxNativeFixup> _fixups = [];

    public int Position => _bytes.Count;

    public void MarkLabel(string name)
    {
        if (!_labels.TryAdd(name, Position))
        {
            throw new LinuxNativeImageException(
                "B5103",
                $"rótulo nativo duplicado `{name}`.");
        }
    }

    public int GetLabelOffset(string name)
    {
        if (!_labels.TryGetValue(name, out int offset))
        {
            throw new LinuxNativeImageException(
                "B5103",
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
        AddFixup(LinuxFixupTargetKind.Text, targetLabel);
    }

    public void EmitJump(string targetLabel)
    {
        WriteByte(0xE9);
        AddFixup(LinuxFixupTargetKind.Text, targetLabel);
    }

    public void EmitConditionalJump(
        byte conditionOpcode,
        string targetLabel)
    {
        WriteBytes(0x0F, conditionOpcode);
        AddFixup(LinuxFixupTargetKind.Text, targetLabel);
    }

    public void EmitLeaRaxData(string dataLabel)
    {
        WriteBytes(0x48, 0x8D, 0x05);
        AddFixup(LinuxFixupTargetKind.ReadOnlyData, dataLabel);
    }

    public void EmitLeaRdiData(string dataLabel)
    {
        WriteBytes(0x48, 0x8D, 0x3D);
        AddFixup(LinuxFixupTargetKind.ReadOnlyData, dataLabel);
    }

    public byte[] Resolve(
        long textAddress,
        Func<LinuxFixupTargetKind, string, long> targetResolver)
    {
        byte[] result = _bytes.ToArray();
        foreach (LinuxNativeFixup fixup in _fixups)
        {
            long targetAddress = targetResolver(
                fixup.TargetKind,
                fixup.TargetName);
            long nextInstructionAddress = checked(
                textAddress
                + fixup.DisplacementOffset
                + sizeof(int));
            long displacement = checked(
                targetAddress - nextInstructionAddress);
            if (displacement < int.MinValue
                || displacement > int.MaxValue)
            {
                throw new LinuxNativeImageException(
                    "B5104",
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
        LinuxFixupTargetKind kind,
        string targetName)
    {
        int displacementOffset = Position;
        WriteInt32(0);
        _fixups.Add(
            new LinuxNativeFixup(
                displacementOffset,
                kind,
                targetName));
    }
}
