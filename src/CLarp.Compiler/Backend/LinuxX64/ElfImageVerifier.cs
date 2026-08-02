using System.Buffers.Binary;

namespace CLarp.Compiler.Backend;

public static class ElfImageVerifier
{
    private const uint LoadSegment = 1;
    private const uint DynamicSegment = 2;
    private const uint InterpreterSegment = 3;
    private const uint GnuStackSegment = 0x6474E551;
    private const uint ExecuteFlag = 0x1;
    private const uint WriteFlag = 0x2;
    private const uint ReadFlag = 0x4;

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
                "estrutura ELF64 truncada ou fora dos limites: "
                + exception.Message);
        }

        return errors;
    }

    private static void VerifyCore(
        byte[] image,
        List<string> errors)
    {
        const int elfHeaderSize = 64;
        const int minimumProgramHeaderSize = 56;

        if (image.Length < elfHeaderSize)
        {
            errors.Add("imagem menor que o cabeçalho ELF64 mínimo.");
            return;
        }

        if (image[0] != 0x7F
            || image[1] != (byte)'E'
            || image[2] != (byte)'L'
            || image[3] != (byte)'F')
        {
            errors.Add("assinatura ELF ausente.");
        }

        if (image[4] != 2)
        {
            errors.Add("ELF não usa a classe de 64 bits.");
        }

        if (image[5] != 1)
        {
            errors.Add("ELF não usa codificação little-endian.");
        }

        if (image[6] != 1 || ReadUInt32(image, 20) != 1)
        {
            errors.Add("versão ELF inválida.");
        }

        if (ReadUInt16(image, 16) != 2)
        {
            errors.Add("ELF não é uma imagem executável ET_EXEC.");
        }

        if (ReadUInt16(image, 18) != 0x3E)
        {
            errors.Add("ELF não tem arquitetura AMD64.");
        }

        if (ReadUInt16(image, 52) != elfHeaderSize)
        {
            errors.Add("tamanho do cabeçalho ELF64 inválido.");
        }

        ulong entryPoint = ReadUInt64(image, 24);
        ulong programHeaderOffset = ReadUInt64(image, 32);
        ushort programHeaderSize = ReadUInt16(image, 54);
        ushort programHeaderCount = ReadUInt16(image, 56);

        if (programHeaderSize < minimumProgramHeaderSize)
        {
            errors.Add("entrada da tabela de programas ELF é curta.");
            return;
        }

        if (programHeaderCount == 0)
        {
            errors.Add("ELF não possui segmentos carregáveis.");
            return;
        }

        ulong tableSize = checked(
            (ulong)programHeaderSize * programHeaderCount);
        ulong tableEnd = checked(programHeaderOffset + tableSize);
        if (tableEnd > (ulong)image.LongLength)
        {
            errors.Add("tabela de programas ELF excede o arquivo.");
            return;
        }

        bool hasLoad = false;
        bool entryIsExecutable = false;
        bool hasNonExecutableStack = false;
        for (int index = 0; index < programHeaderCount; index++)
        {
            ulong headerOffset = checked(
                programHeaderOffset
                + (ulong)index * programHeaderSize);
            int offset = checked((int)headerOffset);
            uint type = ReadUInt32(image, offset);
            uint flags = ReadUInt32(image, offset + 4);
            ulong fileOffset = ReadUInt64(image, offset + 8);
            ulong virtualAddress = ReadUInt64(image, offset + 16);
            ulong fileSize = ReadUInt64(image, offset + 32);
            ulong memorySize = ReadUInt64(image, offset + 40);
            ulong alignment = ReadUInt64(image, offset + 48);

            if (type is DynamicSegment or InterpreterSegment)
            {
                errors.Add(
                    "ELF contém carregador dinâmico; "
                    + "o backend deve gerar uma imagem estática.");
            }

            if (type == GnuStackSegment)
            {
                if ((flags & (ReadFlag | WriteFlag))
                        == (ReadFlag | WriteFlag)
                    && (flags & ExecuteFlag) == 0
                    && fileSize == 0
                    && memorySize == 0)
                {
                    hasNonExecutableStack = true;
                }
                else
                {
                    errors.Add(
                        "segmento PT_GNU_STACK deve declarar "
                        + "pilha legível, gravável e não executável.");
                }

                continue;
            }

            if (type != LoadSegment)
            {
                continue;
            }

            hasLoad = true;
            if ((flags & ReadFlag) == 0)
            {
                errors.Add($"segmento PT_LOAD {index} não é legível.");
            }

            if (fileSize > memorySize)
            {
                errors.Add(
                    $"segmento PT_LOAD {index} tem filesz maior que memsz.");
            }

            ulong fileEnd = checked(fileOffset + fileSize);
            if (fileEnd > (ulong)image.LongLength)
            {
                errors.Add(
                    $"segmento PT_LOAD {index} excede o arquivo.");
            }

            if (alignment != 0
                && (!IsPowerOfTwo(alignment)
                    || fileOffset % alignment
                    != virtualAddress % alignment))
            {
                errors.Add(
                    $"alinhamento do segmento PT_LOAD {index} é inválido.");
            }

            ulong memoryEnd = checked(virtualAddress + memorySize);
            if ((flags & ExecuteFlag) != 0
                && entryPoint >= virtualAddress
                && entryPoint < memoryEnd)
            {
                ulong entryFileOffset = checked(
                    fileOffset + entryPoint - virtualAddress);
                entryIsExecutable = entryFileOffset < fileEnd;
            }
        }

        if (!hasLoad)
        {
            errors.Add("ELF não possui segmento PT_LOAD.");
        }

        if (!entryIsExecutable)
        {
            errors.Add(
                "ponto de entrada ELF não pertence a um "
                + "segmento executável carregável.");
        }

        if (!hasNonExecutableStack)
        {
            errors.Add(
                "ELF não declara PT_GNU_STACK não executável.");
        }
    }

    private static bool IsPowerOfTwo(ulong value) =>
        value != 0 && (value & (value - 1)) == 0;

    private static ushort ReadUInt16(byte[] image, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(
            image.AsSpan(offset, sizeof(ushort)));

    private static uint ReadUInt32(byte[] image, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(
            image.AsSpan(offset, sizeof(uint)));

    private static ulong ReadUInt64(byte[] image, int offset) =>
        BinaryPrimitives.ReadUInt64LittleEndian(
            image.AsSpan(offset, sizeof(ulong)));
}
