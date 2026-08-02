using System.Buffers.Binary;
using System.Text;

namespace CLarp.Compiler.Backend.WindowsX64;

internal static class Pe32PlusWriter
{
    private const int FileAlignment = 0x200;
    private const int SectionAlignment = 0x1000;
    private const int HeaderSize = 0x400;
    private const int TextRva = 0x1000;
    private const ulong ImageBase = 0x0000000140000000;

    public static byte[] Write(NativeCodeEmission emission)
    {
        ArgumentNullException.ThrowIfNull(emission);

        byte[] readOnlyData = emission.ReadOnlyData.ToArray();
        byte[] writableData = emission.WritableData.ToArray();
        var imports = new ImportSection();
        int textSize = emission.Code.Position;
        int rdataRva = NextSectionRva(TextRva, textSize);
        int dataRva = NextSectionRva(rdataRva, readOnlyData.Length);
        int idataRva = NextSectionRva(dataRva, writableData.Length);
        int pdataSize = checked(emission.Functions.Count * 12);
        int pdataRva = NextSectionRva(idataRva, imports.Length);
        int xdataRva = NextSectionRva(pdataRva, pdataSize);
        XDataResult xdata = BuildXData(emission.Functions);
        int relocRva = NextSectionRva(xdataRva, xdata.Bytes.Length);
        byte[] reloc = BuildRelocationSection(TextRva);
        int sizeOfImage = Align(
            checked(relocRva + reloc.Length),
            SectionAlignment);

        byte[] idata = imports.Build(idataRva);
        byte[] text = emission.Code.Resolve(
            TextRva,
            (kind, name) => kind switch
            {
                NativeFixupTargetKind.Text =>
                    checked(
                        TextRva
                        + emission.Code.GetLabelOffset(name)),
                NativeFixupTargetKind.ReadOnlyData =>
                    checked(
                        rdataRva
                        + emission.ReadOnlyData.GetLabelOffset(name)),
                NativeFixupTargetKind.WritableData =>
                    checked(
                        dataRva
                        + emission.WritableData.GetLabelOffset(name)),
                NativeFixupTargetKind.ImportAddress =>
                    checked(
                        idataRva
                        + imports.GetIatOffset(name)),
                _ => throw new NativeImageException(
                    "B5004",
                    $"tipo de fixup desconhecido `{kind}`."),
            });
        byte[] pdata = BuildPData(
            emission.Functions,
            xdata.Offsets,
            TextRva,
            xdataRva);

        Section[] sections =
        [
            new(
                ".text",
                text,
                TextRva,
                0x60000020),
            new(
                ".rdata",
                readOnlyData,
                rdataRva,
                0x40000040),
            new(
                ".data",
                writableData,
                dataRva,
                0xC0000040),
            new(
                ".idata",
                idata,
                idataRva,
                0xC0000040),
            new(
                ".pdata",
                pdata,
                pdataRva,
                0x40000040),
            new(
                ".xdata",
                xdata.Bytes,
                xdataRva,
                0x40000040),
            new(
                ".reloc",
                reloc,
                relocRva,
                0x42000040),
        ];

        int rawPointer = HeaderSize;
        foreach (Section section in sections)
        {
            section.RawPointer = rawPointer;
            section.RawSize = Align(
                Math.Max(section.Data.Length, 1),
                FileAlignment);
            rawPointer = checked(rawPointer + section.RawSize);
        }

        byte[] image = new byte[rawPointer];
        WriteDosHeader(image);
        WritePeHeaders(
            image,
            sections,
            checked(
                TextRva
                + emission.Code.GetLabelOffset(
                    emission.EntryPointLabel)),
            sizeOfImage,
            idataRva,
            pdataRva,
            pdata.Length,
            relocRva,
            reloc.Length);

        foreach (Section section in sections)
        {
            section.Data.CopyTo(image, section.RawPointer);
        }

        return image;
    }

    private static void WriteDosHeader(byte[] image)
    {
        image[0] = (byte)'M';
        image[1] = (byte)'Z';
        WriteUInt16(image, 0x02, 0x0090);
        WriteUInt16(image, 0x04, 0x0003);
        WriteUInt16(image, 0x08, 0x0004);
        WriteUInt16(image, 0x18, 0x0040);
        WriteUInt32(image, 0x3C, 0x00000080);

        byte[] message = Encoding.ASCII.GetBytes(
            "This program cannot be run in DOS mode.\r\r\n$");
        message.CopyTo(image, 0x40);
    }

    private static void WritePeHeaders(
        byte[] image,
        IReadOnlyList<Section> sections,
        int entryPointRva,
        int sizeOfImage,
        int importRva,
        int exceptionRva,
        int exceptionSize,
        int relocRva,
        int relocSize)
    {
        int offset = 0x80;
        image[offset++] = (byte)'P';
        image[offset++] = (byte)'E';
        image[offset++] = 0;
        image[offset++] = 0;

        WriteUInt16(image, ref offset, 0x8664);
        WriteUInt16(
            image,
            ref offset,
            checked((ushort)sections.Count));
        WriteUInt32(image, ref offset, 0);
        WriteUInt32(image, ref offset, 0);
        WriteUInt32(image, ref offset, 0);
        WriteUInt16(image, ref offset, 0x00F0);
        WriteUInt16(image, ref offset, 0x0022);

        int optionalStart = offset;
        WriteUInt16(image, ref offset, 0x020B);
        image[offset++] = 0;
        image[offset++] = 1;
        WriteUInt32(
            image,
            ref offset,
            checked((uint)sections[0].RawSize));
        uint initializedSize = checked(
            (uint)sections.Skip(1).Sum(item => item.RawSize));
        WriteUInt32(image, ref offset, initializedSize);
        WriteUInt32(image, ref offset, 0);
        WriteUInt32(
            image,
            ref offset,
            checked((uint)entryPointRva));
        WriteUInt32(image, ref offset, TextRva);
        WriteUInt64(image, ref offset, ImageBase);
        WriteUInt32(image, ref offset, SectionAlignment);
        WriteUInt32(image, ref offset, FileAlignment);
        WriteUInt16(image, ref offset, 6);
        WriteUInt16(image, ref offset, 0);
        WriteUInt16(image, ref offset, 0);
        WriteUInt16(image, ref offset, 0);
        WriteUInt16(image, ref offset, 6);
        WriteUInt16(image, ref offset, 0);
        WriteUInt32(image, ref offset, 0);
        WriteUInt32(
            image,
            ref offset,
            checked((uint)sizeOfImage));
        WriteUInt32(image, ref offset, HeaderSize);
        WriteUInt32(image, ref offset, 0);
        WriteUInt16(image, ref offset, 3);
        WriteUInt16(image, ref offset, 0x8160);
        WriteUInt64(image, ref offset, 0x00100000);
        WriteUInt64(image, ref offset, 0x00001000);
        WriteUInt64(image, ref offset, 0x00100000);
        WriteUInt64(image, ref offset, 0x00001000);
        WriteUInt32(image, ref offset, 0);
        WriteUInt32(image, ref offset, 16);

        for (int directory = 0; directory < 16; directory++)
        {
            (uint rva, uint size) = directory switch
            {
                1 => (
                    checked((uint)importRva),
                    (uint)ImportSection.ImportDirectorySize),
                3 => (
                    checked((uint)exceptionRva),
                    checked((uint)exceptionSize)),
                5 => (
                    checked((uint)relocRva),
                    checked((uint)relocSize)),
                12 => (
                    checked(
                        (uint)(importRva + ImportSection.IatOffset)),
                    (uint)ImportSection.IatSize),
                _ => (0U, 0U),
            };
            WriteUInt32(image, ref offset, rva);
            WriteUInt32(image, ref offset, size);
        }

        if (offset - optionalStart != 0xF0)
        {
            throw new NativeImageException(
                "B5004",
                "cabeçalho opcional PE32+ possui tamanho incorreto.");
        }

        foreach (Section section in sections)
        {
            WriteSectionHeader(image, ref offset, section);
        }

        if (offset > HeaderSize)
        {
            throw new NativeImageException(
                "B5004",
                "cabeçalhos PE excederam SizeOfHeaders.");
        }
    }

    private static void WriteSectionHeader(
        byte[] image,
        ref int offset,
        Section section)
    {
        byte[] name = Encoding.ASCII.GetBytes(section.Name);
        if (name.Length > 8)
        {
            throw new NativeImageException(
                "B5004",
                $"nome de seção PE longo demais `{section.Name}`.");
        }

        name.CopyTo(image, offset);
        offset += 8;
        WriteUInt32(
            image,
            ref offset,
            checked((uint)section.Data.Length));
        WriteUInt32(
            image,
            ref offset,
            checked((uint)section.Rva));
        WriteUInt32(
            image,
            ref offset,
            checked((uint)section.RawSize));
        WriteUInt32(
            image,
            ref offset,
            checked((uint)section.RawPointer));
        WriteUInt32(image, ref offset, 0);
        WriteUInt32(image, ref offset, 0);
        WriteUInt16(image, ref offset, 0);
        WriteUInt16(image, ref offset, 0);
        WriteUInt32(image, ref offset, section.Characteristics);
    }

    private static XDataResult BuildXData(
        IReadOnlyList<NativeFunctionRange> functions)
    {
        var bytes = new List<byte>();
        var offsets = new List<int>();

        foreach (NativeFunctionRange function in functions)
        {
            while (bytes.Count % 4 != 0)
            {
                bytes.Add(0);
            }

            offsets.Add(bytes.Count);
            int frameSize = function.FrameSize;
            if (frameSize <= 0
                || frameSize % 8 != 0
                || frameSize > 4080)
            {
                throw new NativeImageException(
                    "B5002",
                    $"frame de `{function.Name}` possui tamanho "
                    + $"inválido: {frameSize} bytes.");
            }

            bool small = frameSize <= 128;
            bytes.Add(1);
            bytes.Add(11);
            bytes.Add(small ? (byte)3 : (byte)4);
            bytes.Add(5);

            bytes.Add(11);
            if (small)
            {
                int operationInfo = frameSize / 8 - 1;
                bytes.Add(
                    checked((byte)((operationInfo << 4) | 2)));
            }
            else
            {
                bytes.Add(1);
                ushort scaled = checked((ushort)(frameSize / 8));
                bytes.Add((byte)(scaled & 0xFF));
                bytes.Add((byte)(scaled >> 8));
            }

            bytes.Add(4);
            bytes.Add(3);
            bytes.Add(1);
            bytes.Add(0x50);

            if (small)
            {
                bytes.Add(0);
                bytes.Add(0);
            }
        }

        return new XDataResult(bytes.ToArray(), offsets.ToArray());
    }

    private static byte[] BuildPData(
        IReadOnlyList<NativeFunctionRange> functions,
        IReadOnlyList<int> unwindOffsets,
        int textRva,
        int xdataRva)
    {
        byte[] bytes = new byte[checked(functions.Count * 12)];
        for (int index = 0; index < functions.Count; index++)
        {
            NativeFunctionRange function = functions[index];
            int offset = index * 12;
            WriteUInt32(
                bytes,
                offset,
                checked(textRva + function.BeginOffset));
            WriteUInt32(
                bytes,
                offset + 4,
                checked(textRva + function.EndOffset));
            WriteUInt32(
                bytes,
                offset + 8,
                checked(xdataRva + unwindOffsets[index]));
        }

        return bytes;
    }

    private static byte[] BuildRelocationSection(int pageRva)
    {
        byte[] bytes = new byte[12];
        WriteUInt32(bytes, 0, pageRva);
        WriteUInt32(bytes, 4, 12);
        WriteUInt16(bytes, 8, 0);
        WriteUInt16(bytes, 10, 0);
        return bytes;
    }

    private static int NextSectionRva(int currentRva, int currentSize) =>
        Align(
            checked(currentRva + Math.Max(currentSize, 1)),
            SectionAlignment);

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
        int value) =>
        BinaryPrimitives.WriteUInt32LittleEndian(
            target.AsSpan(offset, sizeof(uint)),
            checked((uint)value));

    private static void WriteUInt16(
        byte[] target,
        ref int offset,
        ushort value)
    {
        WriteUInt16(target, offset, value);
        offset += sizeof(ushort);
    }

    private static void WriteUInt32(
        byte[] target,
        ref int offset,
        uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(
            target.AsSpan(offset, sizeof(uint)),
            value);
        offset += sizeof(uint);
    }

    private static void WriteUInt64(
        byte[] target,
        ref int offset,
        ulong value)
    {
        BinaryPrimitives.WriteUInt64LittleEndian(
            target.AsSpan(offset, sizeof(ulong)),
            value);
        offset += sizeof(ulong);
    }

    private sealed class Section
    {
        public Section(
            string name,
            byte[] data,
            int rva,
            uint characteristics)
        {
            Name = name;
            Data = data;
            Rva = rva;
            Characteristics = characteristics;
        }

        public string Name { get; }

        public byte[] Data { get; }

        public int Rva { get; }

        public uint Characteristics { get; }

        public int RawPointer { get; set; }

        public int RawSize { get; set; }
    }

    private sealed record XDataResult(
        byte[] Bytes,
        IReadOnlyList<int> Offsets);
}
