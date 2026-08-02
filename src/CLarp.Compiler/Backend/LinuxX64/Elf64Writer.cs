using System.Buffers.Binary;

namespace CLarp.Compiler.Backend.LinuxX64;

internal static class Elf64Writer
{
    private const int ElfHeaderSize = 64;
    private const int ProgramHeaderSize = 56;
    private const int ProgramHeaderCount = 3;
    private const int PageSize = 0x1000;
    private const int TextOffset = PageSize;
    private const ulong ImageBase = 0x0000000000400000;

    public static byte[] Write(LinuxNativeCodeEmission emission)
    {
        ArgumentNullException.ThrowIfNull(emission);

        byte[] readOnlyData = emission.ReadOnlyData.ToArray();
        int textSize = emission.Code.Position;
        int dataOffset = Align(
            checked(TextOffset + Math.Max(textSize, 1)),
            PageSize);
        int dataSize = Math.Max(readOnlyData.Length, 1);
        int imageSize = checked(dataOffset + dataSize);

        long textAddress = checked((long)ImageBase + TextOffset);
        long dataAddress = checked((long)ImageBase + dataOffset);
        byte[] text = emission.Code.Resolve(
            textAddress,
            (kind, name) => kind switch
            {
                LinuxFixupTargetKind.Text =>
                    checked(
                        textAddress
                        + emission.Code.GetLabelOffset(name)),
                LinuxFixupTargetKind.ReadOnlyData =>
                    checked(
                        dataAddress
                        + emission.ReadOnlyData.GetLabelOffset(name)),
                _ => throw new LinuxNativeImageException(
                    "B5104",
                    $"tipo de fixup ELF desconhecido `{kind}`."),
            });

        ulong entryPoint = checked(
            ImageBase
            + TextOffset
            + (ulong)emission.Code.GetLabelOffset(
                emission.EntryPointLabel));

        byte[] image = new byte[imageSize];
        WriteElfHeader(image, entryPoint);
        WriteProgramHeader(
            image,
            ElfHeaderSize,
            type: 1,
            flags: 0x5,
            fileOffset: 0,
            virtualAddress: ImageBase,
            fileSize: checked((ulong)dataOffset),
            memorySize: checked((ulong)dataOffset));
        WriteProgramHeader(
            image,
            ElfHeaderSize + ProgramHeaderSize,
            type: 1,
            flags: 0x4,
            fileOffset: checked((ulong)dataOffset),
            virtualAddress: checked(
                ImageBase + (ulong)dataOffset),
            fileSize: checked((ulong)dataSize),
            memorySize: checked((ulong)dataSize));
        WriteProgramHeader(
            image,
            ElfHeaderSize + ProgramHeaderSize * 2,
            type: 0x6474E551,
            flags: 0x6,
            fileOffset: 0,
            virtualAddress: 0,
            fileSize: 0,
            memorySize: 0,
            alignment: 16);

        text.CopyTo(image, TextOffset);
        readOnlyData.CopyTo(image, dataOffset);
        return image;
    }

    private static void WriteElfHeader(
        byte[] image,
        ulong entryPoint)
    {
        image[0] = 0x7F;
        image[1] = (byte)'E';
        image[2] = (byte)'L';
        image[3] = (byte)'F';
        image[4] = 2;
        image[5] = 1;
        image[6] = 1;
        image[7] = 0;

        WriteUInt16(image, 16, 2);
        WriteUInt16(image, 18, 0x3E);
        WriteUInt32(image, 20, 1);
        WriteUInt64(image, 24, entryPoint);
        WriteUInt64(image, 32, ElfHeaderSize);
        WriteUInt64(image, 40, 0);
        WriteUInt32(image, 48, 0);
        WriteUInt16(image, 52, ElfHeaderSize);
        WriteUInt16(image, 54, ProgramHeaderSize);
        WriteUInt16(image, 56, ProgramHeaderCount);
        WriteUInt16(image, 58, 0);
        WriteUInt16(image, 60, 0);
        WriteUInt16(image, 62, 0);
    }

    private static void WriteProgramHeader(
        byte[] image,
        int offset,
        uint type,
        uint flags,
        ulong fileOffset,
        ulong virtualAddress,
        ulong fileSize,
        ulong memorySize,
        ulong alignment = PageSize)
    {
        WriteUInt32(image, offset, type);
        WriteUInt32(image, offset + 4, flags);
        WriteUInt64(image, offset + 8, fileOffset);
        WriteUInt64(image, offset + 16, virtualAddress);
        WriteUInt64(image, offset + 24, virtualAddress);
        WriteUInt64(image, offset + 32, fileSize);
        WriteUInt64(image, offset + 40, memorySize);
        WriteUInt64(image, offset + 48, alignment);
    }

    private static int Align(int value, int alignment) =>
        checked((value + alignment - 1) / alignment * alignment);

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
        uint value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(
            target.AsSpan(offset, sizeof(uint)),
            value);

    private static void WriteUInt64(
        byte[] target,
        int offset,
        ulong value) =>
        BinaryPrimitives.WriteUInt64LittleEndian(
            target.AsSpan(offset, sizeof(ulong)),
            value);
}
