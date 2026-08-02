using System.Buffers.Binary;
using System.Text;

namespace CLarp.Compiler.Backend;

public static class PeImageVerifier
{
    public static IReadOnlyList<string> Verify(byte[] image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var errors = new List<string>();
        try
        {
            VerifyCore(image, errors);
        }
        catch (Exception exception) when (
            exception is ArgumentOutOfRangeException
            or IndexOutOfRangeException
            or OverflowException)
        {
            errors.Add(
                "estrutura PE truncada ou fora dos limites: "
                + exception.Message);
        }

        return errors;
    }

    private static void VerifyCore(
        byte[] image,
        List<string> errors)
    {
        if (image.Length < 0x200)
        {
            errors.Add("imagem menor que o cabeçalho PE mínimo.");
            return;
        }

        if (image[0] != (byte)'M' || image[1] != (byte)'Z')
        {
            errors.Add("assinatura DOS `MZ` ausente.");
            return;
        }

        int peOffset = ReadInt32(image, 0x3C);
        if (peOffset < 0x40 || peOffset > image.Length - 24)
        {
            errors.Add("e_lfanew aponta para fora da imagem.");
            return;
        }

        if (image[peOffset] != (byte)'P'
            || image[peOffset + 1] != (byte)'E'
            || image[peOffset + 2] != 0
            || image[peOffset + 3] != 0)
        {
            errors.Add("assinatura `PE\\0\\0` ausente.");
            return;
        }

        int coff = peOffset + 4;
        ushort machine = ReadUInt16(image, coff);
        ushort sectionCount = ReadUInt16(image, coff + 2);
        ushort optionalSize = ReadUInt16(image, coff + 16);
        ushort characteristics = ReadUInt16(image, coff + 18);
        if (machine != 0x8664)
        {
            errors.Add($"Machine é 0x{machine:X4}, esperado AMD64.");
        }

        if (sectionCount != 7)
        {
            errors.Add(
                $"quantidade de seções é {sectionCount}, esperado 7.");
        }

        if (optionalSize != 0xF0)
        {
            errors.Add(
                $"SizeOfOptionalHeader é {optionalSize}, esperado 240.");
        }

        if ((characteristics & 0x0002) == 0
            || (characteristics & 0x0020) == 0)
        {
            errors.Add(
                "características COFF não marcam executável "
                + "large-address-aware.");
        }

        int optional = coff + 20;
        EnsureRange(image, optional, optionalSize);
        if (ReadUInt16(image, optional) != 0x020B)
        {
            errors.Add("Magic não identifica PE32+.");
        }

        int entryRva = ReadInt32(image, optional + 16);
        ulong imageBase = ReadUInt64(image, optional + 24);
        int sectionAlignment = ReadInt32(image, optional + 32);
        int fileAlignment = ReadInt32(image, optional + 36);
        int sizeOfImage = ReadInt32(image, optional + 56);
        int sizeOfHeaders = ReadInt32(image, optional + 60);
        ushort subsystem = ReadUInt16(image, optional + 68);
        uint directoryCount = ReadUInt32(image, optional + 108);

        if (imageBase != 0x0000000140000000)
        {
            errors.Add("ImageBase não corresponde ao alvo Windows x64.");
        }

        if (sectionAlignment != 0x1000
            || fileAlignment != 0x200)
        {
            errors.Add("alinhamentos PE não são 0x1000/0x200.");
        }

        if (sizeOfHeaders != 0x400
            || sizeOfHeaders > image.Length)
        {
            errors.Add("SizeOfHeaders inválido.");
        }

        if (sizeOfImage <= 0
            || sizeOfImage % sectionAlignment != 0)
        {
            errors.Add("SizeOfImage não está alinhado.");
        }

        if (subsystem != 3)
        {
            errors.Add("subsystem não é Windows CUI.");
        }

        if (directoryCount != 16)
        {
            errors.Add("NumberOfRvaAndSizes precisa ser 16.");
        }

        int sectionTable = optional + optionalSize;
        EnsureRange(
            image,
            sectionTable,
            checked(sectionCount * 40));
        var sections = new List<Section>();
        for (int index = 0; index < sectionCount; index++)
        {
            int header = sectionTable + index * 40;
            string name = ReadSectionName(image, header);
            int virtualSize = ReadInt32(image, header + 8);
            int rva = ReadInt32(image, header + 12);
            int rawSize = ReadInt32(image, header + 16);
            int rawPointer = ReadInt32(image, header + 20);
            uint sectionCharacteristics =
                ReadUInt32(image, header + 36);
            var section = new Section(
                name,
                virtualSize,
                rva,
                rawSize,
                rawPointer,
                sectionCharacteristics);
            sections.Add(section);

            if (rva <= 0 || rva % sectionAlignment != 0)
            {
                errors.Add($"seção `{name}` possui RVA desalinhado.");
            }

            if (rawPointer < sizeOfHeaders
                || rawPointer % fileAlignment != 0
                || rawSize <= 0
                || rawSize % fileAlignment != 0
                || (long)rawPointer + rawSize > image.Length)
            {
                errors.Add(
                    $"seção `{name}` possui faixa física inválida.");
            }
        }

        string[] expectedSections =
        [
            ".text",
            ".rdata",
            ".data",
            ".idata",
            ".pdata",
            ".xdata",
            ".reloc",
        ];
        if (!sections.Select(item => item.Name)
            .SequenceEqual(expectedSections, StringComparer.Ordinal))
        {
            errors.Add("ordem ou nomes das seções são inválidos.");
        }

        Section? writableData = FindSection(sections, ".data");
        if (writableData is null
            || (writableData.Characteristics & 0x80000000) == 0
            || (writableData.Characteristics & 0x20000000) != 0)
        {
            errors.Add(
                "seção `.data` precisa ser gravável e não executável.");
        }

        for (int index = 1; index < sections.Count; index++)
        {
            Section previous = sections[index - 1];
            Section current = sections[index];
            if (previous.RawPointer + previous.RawSize
                > current.RawPointer)
            {
                errors.Add("seções físicas se sobrepõem.");
            }

            if (previous.Rva + Math.Max(
                    previous.VirtualSize,
                    previous.RawSize)
                > current.Rva)
            {
                errors.Add("seções virtuais se sobrepõem.");
            }
        }

        Section? text = FindSection(sections, ".text");
        if (text is null || !ContainsRva(text, entryRva, 1))
        {
            errors.Add("AddressOfEntryPoint não pertence a `.text`.");
        }

        DataDirectory import = ReadDirectory(image, optional, 1);
        DataDirectory exception = ReadDirectory(image, optional, 3);
        DataDirectory relocation = ReadDirectory(image, optional, 5);
        DataDirectory iat = ReadDirectory(image, optional, 12);
        DataDirectory cli = ReadDirectory(image, optional, 14);

        ValidateDirectory(
            import,
            ".idata",
            sections,
            errors);
        ValidateDirectory(
            exception,
            ".pdata",
            sections,
            errors);
        ValidateDirectory(
            relocation,
            ".reloc",
            sections,
            errors);
        ValidateDirectory(iat, ".idata", sections, errors);
        if (cli.Rva != 0 || cli.Size != 0)
        {
            errors.Add(
                "imagem nativa não pode possuir diretório CLR.");
        }

        VerifyImports(
            image,
            sections,
            import,
            iat,
            errors);
        VerifyExceptionTable(
            image,
            sections,
            exception,
            errors);
    }

    private static void VerifyImports(
        byte[] image,
        IReadOnlyList<Section> sections,
        DataDirectory import,
        DataDirectory iat,
        List<string> errors)
    {
        if (!TryRvaToOffset(
                sections,
                import.Rva,
                out int descriptorOffset))
        {
            return;
        }

        int lookupRva = ReadInt32(image, descriptorOffset);
        int nameRva = ReadInt32(image, descriptorOffset + 12);
        int firstThunkRva = ReadInt32(
            image,
            descriptorOffset + 16);
        string library = ReadAsciiAtRva(
            image,
            sections,
            nameRva);
        if (library != "KERNEL32.dll")
        {
            errors.Add(
                $"biblioteca importada é `{library}`, "
                + "esperado `KERNEL32.dll`.");
        }

        if (firstThunkRva != iat.Rva
            || iat.Size != WindowsX64.ImportSection.IatSize)
        {
            errors.Add("diretório IAT não corresponde ao import descriptor.");
        }

        if (!TryRvaToOffset(
                sections,
                lookupRva,
                out int lookupOffset))
        {
            errors.Add("Import Lookup Table fora das seções.");
            return;
        }

        var names = new List<string>();
        for (int index = 0; index < 16; index++)
        {
            ulong entry = ReadUInt64(
                image,
                lookupOffset + index * sizeof(ulong));
            if (entry == 0)
            {
                break;
            }

            if ((entry & 0x8000000000000000) != 0)
            {
                errors.Add("import por ordinal não é esperado.");
                continue;
            }

            int hintNameRva = checked((int)entry);
            names.Add(
                ReadAsciiAtRva(
                    image,
                    sections,
                    checked(hintNameRva + 2)));
        }

        string[] expected =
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
        if (!names.SequenceEqual(expected, StringComparer.Ordinal))
        {
            errors.Add("lista de imports do kernel32 é divergente.");
        }
    }

    private static void VerifyExceptionTable(
        byte[] image,
        IReadOnlyList<Section> sections,
        DataDirectory exception,
        List<string> errors)
    {
        if (exception.Size <= 0 || exception.Size % 12 != 0)
        {
            errors.Add("diretório de exceções não contém RUNTIME_FUNCTION.");
            return;
        }

        if (!TryRvaToOffset(
                sections,
                exception.Rva,
                out int tableOffset))
        {
            return;
        }

        int previousBegin = -1;
        int entries = exception.Size / 12;
        for (int index = 0; index < entries; index++)
        {
            int offset = tableOffset + index * 12;
            int begin = ReadInt32(image, offset);
            int end = ReadInt32(image, offset + 4);
            int unwind = ReadInt32(image, offset + 8);
            if (begin <= previousBegin || end <= begin)
            {
                errors.Add(
                    $"RUNTIME_FUNCTION {index} está fora de ordem.");
            }

            previousBegin = begin;
            Section? text = FindSection(sections, ".text");
            if (text is null
                || !ContainsRva(text, begin, checked(end - begin)))
            {
                errors.Add(
                    $"RUNTIME_FUNCTION {index} está fora de `.text`.");
            }

            if (!TryRvaToOffset(
                    sections,
                    unwind,
                    out int unwindOffset))
            {
                errors.Add(
                    $"unwind de RUNTIME_FUNCTION {index} é inválido.");
                continue;
            }

            byte version = (byte)(image[unwindOffset] & 0x07);
            byte prologSize = image[unwindOffset + 1];
            byte codeCount = image[unwindOffset + 2];
            if (version != 1
                || prologSize != 11
                || codeCount is not (3 or 4))
            {
                errors.Add(
                    $"UNWIND_INFO {index} não descreve o prólogo padrão.");
            }
        }
    }

    private static void ValidateDirectory(
        DataDirectory directory,
        string expectedSection,
        IReadOnlyList<Section> sections,
        List<string> errors)
    {
        Section? section = FindSection(sections, expectedSection);
        if (directory.Rva <= 0
            || directory.Size <= 0
            || section is null
            || !ContainsRva(
                section,
                directory.Rva,
                directory.Size))
        {
            errors.Add(
                $"diretório de dados não pertence a `{expectedSection}`.");
        }
    }

    private static DataDirectory ReadDirectory(
        byte[] image,
        int optional,
        int index)
    {
        int offset = optional + 112 + index * 8;
        return new DataDirectory(
            ReadInt32(image, offset),
            ReadInt32(image, offset + 4));
    }

    private static string ReadAsciiAtRva(
        byte[] image,
        IReadOnlyList<Section> sections,
        int rva)
    {
        if (!TryRvaToOffset(sections, rva, out int offset))
        {
            return "";
        }

        int end = offset;
        while (end < image.Length
               && image[end] != 0
               && end - offset < 512)
        {
            end++;
        }

        return Encoding.ASCII.GetString(
            image,
            offset,
            end - offset);
    }

    private static bool TryRvaToOffset(
        IReadOnlyList<Section> sections,
        int rva,
        out int offset)
    {
        foreach (Section section in sections)
        {
            if (ContainsRva(section, rva, 1))
            {
                offset = checked(
                    section.RawPointer + rva - section.Rva);
                return true;
            }
        }

        offset = 0;
        return false;
    }

    private static bool ContainsRva(
        Section section,
        int rva,
        int size)
    {
        int mappedSize = Math.Max(
            section.VirtualSize,
            section.RawSize);
        return rva >= section.Rva
            && size >= 0
            && (long)rva + size
                <= (long)section.Rva + mappedSize;
    }

    private static Section? FindSection(
        IReadOnlyList<Section> sections,
        string name) =>
        sections.FirstOrDefault(
            item => item.Name == name);

    private static string ReadSectionName(
        byte[] image,
        int offset)
    {
        int length = 0;
        while (length < 8 && image[offset + length] != 0)
        {
            length++;
        }

        return Encoding.ASCII.GetString(image, offset, length);
    }

    private static void EnsureRange(
        byte[] image,
        int offset,
        int length)
    {
        if (offset < 0
            || length < 0
            || (long)offset + length > image.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(offset),
                "faixa fora da imagem");
        }
    }

    private static ushort ReadUInt16(byte[] image, int offset)
    {
        EnsureRange(image, offset, sizeof(ushort));
        return BinaryPrimitives.ReadUInt16LittleEndian(
            image.AsSpan(offset, sizeof(ushort)));
    }

    private static int ReadInt32(byte[] image, int offset)
    {
        EnsureRange(image, offset, sizeof(int));
        return BinaryPrimitives.ReadInt32LittleEndian(
            image.AsSpan(offset, sizeof(int)));
    }

    private static uint ReadUInt32(byte[] image, int offset)
    {
        EnsureRange(image, offset, sizeof(uint));
        return BinaryPrimitives.ReadUInt32LittleEndian(
            image.AsSpan(offset, sizeof(uint)));
    }

    private static ulong ReadUInt64(byte[] image, int offset)
    {
        EnsureRange(image, offset, sizeof(ulong));
        return BinaryPrimitives.ReadUInt64LittleEndian(
            image.AsSpan(offset, sizeof(ulong)));
    }

    private sealed record Section(
        string Name,
        int VirtualSize,
        int Rva,
        int RawSize,
        int RawPointer,
        uint Characteristics);

    private readonly record struct DataDirectory(
        int Rva,
        int Size);
}
