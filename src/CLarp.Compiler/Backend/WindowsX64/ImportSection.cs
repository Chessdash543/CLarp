using System.Buffers.Binary;
using System.Text;

namespace CLarp.Compiler.Backend.WindowsX64;

internal sealed class ImportSection
{
    private static readonly string[] FunctionNames =
    [
        "ExitProcess",
        "GetConsoleMode",
        "GetProcessHeap",
        "GetStdHandle",
        "HeapAlloc",
        "ReadConsoleW",
        "ReadFile",
        "WriteFile",
    ];

    private readonly Dictionary<string, int> _iatOffsets =
        new(StringComparer.Ordinal);

    public const int ImportDirectorySize = 40;

    public static int IatOffset =>
        ImportDirectorySize + TableSize;

    public static int IatSize => TableSize;

    public int Length
    {
        get
        {
            int offset = DllNameOffset + "KERNEL32.dll".Length + 1;
            foreach (string functionName in FunctionNames)
            {
                offset = Align(offset, 2);
                offset = checked(
                    offset
                    + sizeof(ushort)
                    + functionName.Length
                    + 1);
            }

            return Align(offset, 16);
        }
    }

    private static int TableSize =>
        checked((FunctionNames.Length + 1) * sizeof(ulong));

    private static int DllNameOffset =>
        checked(IatOffset + TableSize);

    public int GetIatOffset(string name)
    {
        if (!_iatOffsets.TryGetValue(name, out int offset))
        {
            throw new NativeImageException(
                "B5004",
                $"import inexistente `{name}`.");
        }

        return offset;
    }

    public byte[] Build(int sectionRva)
    {
        const int lookupOffset = ImportDirectorySize;
        int[] hintNameOffsets = new int[FunctionNames.Length];
        int nextHintName =
            DllNameOffset + "KERNEL32.dll".Length + 1;
        for (int index = 0; index < FunctionNames.Length; index++)
        {
            nextHintName = Align(nextHintName, 2);
            hintNameOffsets[index] = nextHintName;
            nextHintName = checked(
                nextHintName
                + sizeof(ushort)
                + FunctionNames[index].Length
                + 1);
        }

        byte[] bytes = new byte[Length];

        WriteUInt32(bytes, 0, sectionRva + lookupOffset);
        WriteUInt32(bytes, 12, sectionRva + DllNameOffset);
        WriteUInt32(bytes, 16, sectionRva + IatOffset);

        for (int index = 0;
             index < FunctionNames.Length;
             index++)
        {
            ulong hintNameRva =
                checked((ulong)(sectionRva + hintNameOffsets[index]));
            WriteUInt64(
                bytes,
                lookupOffset + index * sizeof(ulong),
                hintNameRva);
            WriteUInt64(
                bytes,
                IatOffset + index * sizeof(ulong),
                hintNameRva);
            _iatOffsets[FunctionNames[index]] =
                IatOffset + index * sizeof(ulong);
        }

        WriteAscii(bytes, DllNameOffset, "KERNEL32.dll");
        for (int index = 0;
             index < FunctionNames.Length;
             index++)
        {
            WriteUInt16(bytes, hintNameOffsets[index], 0);
            WriteAscii(
                bytes,
                hintNameOffsets[index] + sizeof(ushort),
                FunctionNames[index]);
        }

        return bytes;
    }

    private static int Align(int value, int alignment) =>
        checked((value + alignment - 1) / alignment * alignment);

    private static void WriteAscii(
        byte[] target,
        int offset,
        string value)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        bytes.CopyTo(target, offset);
        target[offset + bytes.Length] = 0;
    }

    private static void WriteUInt16(
        byte[] target,
        int offset,
        ushort value) =>
        BinaryPrimitives.WriteUInt16LittleEndian(
            target.AsSpan(offset, sizeof(ushort)),
            value);

    private static void WriteUInt32(
        byte[] target,
        int offset,
        int value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(
            target.AsSpan(offset, sizeof(uint)),
            checked((uint)value));

    private static void WriteUInt64(
        byte[] target,
        int offset,
        ulong value) =>
        BinaryPrimitives.WriteUInt64LittleEndian(
            target.AsSpan(offset, sizeof(ulong)),
            value);
}
