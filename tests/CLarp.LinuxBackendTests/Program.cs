using System.Buffers.Binary;
using System.Text.Json;
using CLarp.Compiler.Backend;
using CLarp.Compiler.Corpus;
using CLarp.Compiler.Text;

namespace CLarp.LinuxBackendTests;

public static class Program
{
    private const uint LoadSegment = 1;
    private const uint DynamicSegment = 2;
    private const uint InterpreterSegment = 3;
    private const uint GnuStackSegment = 0x6474E551;
    private static int _passed;
    private static int _failed;

    public static int Main()
    {
        Run("linux_backend_emits_valid_elf64", EmitsValidElf64);
        Run("linux_elf_is_static_and_nonexec_stack", IsStaticAndNonExecStack);
        Run("linux_backend_is_deterministic", IsDeterministic);
        Run("linux_backend_preserves_semantic_errors", PreservesSemanticErrors);
        Run("linux_backend_rejects_corrupted_elf", RejectsCorruptedElf);
        Run("linux_backend_supports_system_v_arguments", SupportsSystemVArguments);
        Run("linux_backend_supports_std_io_and_types", SupportsStdIoAndTypes);
        Run("linux_backend_compiles_input_runtime", CompilesInputRuntime);
        Run(
            "linux_runtime_write_stops_on_zero_progress",
            RuntimeWriteStopsOnZeroProgress);
        Run("linux_backend_matches_entire_corpus", MatchesEntireCorpus);
        Run("linux_backend_compiles_all_examples", CompilesAllExamples);

        Console.WriteLine();
        Console.WriteLine(
            $"Linux backend tests: {_passed} aprovados, "
            + $"{_failed} reprovados.");
        return _failed == 0 ? 0 : 1;
    }

    private static void EmitsValidElf64()
    {
        byte[] image = RequireImage(
            Compile("bi0 main() { finish to 42; }"));
        Equal((byte)0x7F, image[0]);
        Equal((byte)'E', image[1]);
        Equal((byte)'L', image[2]);
        Equal((byte)'F', image[3]);
        Equal((byte)2, image[4]);
        Equal((byte)1, image[5]);
        Equal((ushort)2, ReadUInt16(image, 16));
        Equal((ushort)0x3E, ReadUInt16(image, 18));
        Equal(0, ElfImageVerifier.Verify(image).Count);
    }

    private static void IsStaticAndNonExecStack()
    {
        byte[] image = RequireImage(
            Compile("bi0 main() { finish to 0; }"));
        IReadOnlyList<(uint Type, uint Flags)> headers =
            ReadProgramHeaders(image);
        Equal(2, headers.Count(item => item.Type == LoadSegment));
        Equal(0, headers.Count(
            item => item.Type is DynamicSegment or InterpreterSegment));
        Equal(1, headers.Count(
            item => item.Type == GnuStackSegment
                && item.Flags == 0x6));
        Equal(1, headers.Count(
            item => item.Type == LoadSegment
                && item.Flags == 0x5));
        Equal(1, headers.Count(
            item => item.Type == LoadSegment
                && item.Flags == 0x4));
    }

    private static void IsDeterministic()
    {
        const string program =
            """
            fn i32 add(get i32 as left, get i32 as right) {
                finish to left + right;
            }

            bi0 main() {
                finish to add(20, 22);
            }
            """;
        byte[] first = RequireImage(Compile(program));
        byte[] second = RequireImage(Compile(program));
        if (!first.AsSpan().SequenceEqual(second))
        {
            throw new InvalidOperationException(
                "duas compilações Linux idênticas divergiram");
        }
    }

    private static void PreservesSemanticErrors()
    {
        NativeCompilationResult result = Compile(
            """
            bi0 main() {
                get i32 as value = true;
                finish to value;
            }
            """);
        if (result.Success || result.Image is not null)
        {
            throw new InvalidOperationException(
                "fonte inválida produziu imagem Linux");
        }

        Contains(
            "T3001",
            string.Join(
                ",",
                result.IrResult.SemanticResult.Diagnostics.Select(
                    item => item.Code)));
    }

    private static void RejectsCorruptedElf()
    {
        byte[] image = RequireImage(
            Compile("bi0 main() { finish to 0; }"));
        image[0] = 0;
        IReadOnlyList<string> errors = ElfImageVerifier.Verify(image);
        if (errors.Count == 0)
        {
            throw new InvalidOperationException(
                "verificador aceitou ELF corrompido");
        }

        Contains("ELF", string.Join(";", errors));
    }

    private static void SupportsSystemVArguments()
    {
        byte[] image = RequireImage(
            Compile(
                """
                fn i32 sum8(
                    get i32 as a,
                    get i32 as b,
                    get i32 as c,
                    get i32 as d,
                    get i32 as e,
                    get i32 as f,
                    get i32 as g,
                    get i32 as h) {
                    finish to a + b + c + d + e + f + g + h;
                }

                bi0 main() {
                    finish to sum8(1, 2, 3, 4, 5, 6, 7, 8);
                }
                """));
        Equal(0, ElfImageVerifier.Verify(image).Count);
    }

    private static void SupportsStdIoAndTypes()
    {
        byte[] image = RequireImage(
            Compile(
                """
                use<std.io> as io;

                fn bool same(get str as left, get str as right) {
                    finish to left == right;
                }

                bi0 main() {
                    get i32 as signed = -2147483648;
                    get u32 as unsigned = 42u32;
                    get bool as ok =
                        same("Linux", "Linux")
                        && unsigned == 42u32;
                    io::write_i32(signed);
                    io::write_bool(ok);
                    io::write_line(" Linux");
                    io::write_error("stderr");
                    finish to 0;
                }
                """));
        Equal(0, ElfImageVerifier.Verify(image).Count);
    }

    private static void RuntimeWriteStopsOnZeroProgress()
    {
        byte[] image = RequireImage(
            Compile(
                """
                use<std.io> as io;

                bi0 main() {
                    io::write_line("zero-progress");
                    finish to 0;
                }
                """));
        byte[] zeroCheck =
        [
            0x0F, 0x05,
            0x48, 0x85, 0xC0,
            0x0F, 0x84,
        ];
        int syscallOffset = FindSequence(image, zeroCheck);
        if (syscallOffset < 0)
        {
            throw new InvalidOperationException(
                "runtime.write não testa retorno zero após syscall");
        }

        int branchOffset = syscallOffset + 5;
        int displacement = BinaryPrimitives.ReadInt32LittleEndian(
            image.AsSpan(branchOffset + 2, sizeof(int)));
        int targetOffset = checked(branchOffset + 6 + displacement);
        byte[] expectedDone = [0x31, 0xC0, 0xC3];
        if (targetOffset < 0
            || targetOffset + expectedDone.Length > image.Length
            || !image.AsSpan(targetOffset, expectedDone.Length)
                .SequenceEqual(expectedDone))
        {
            throw new InvalidOperationException(
                "retorno zero de write não aponta para encerramento");
        }
    }

    private static void CompilesInputRuntime()
    {
        byte[] image = RequireImage(
            Compile(
                """
                use<std.io> as io;

                bi0 main() {
                    get str as first = io::read_line();
                    get str as second = io::read_line();
                    get i32 as number = io::read_i32();
                    get bool as answer = io::read_bool();
                    io::write_line(first);
                    io::write_line(second);
                    io::write_i32(number);
                    io::write_bool(answer);
                    finish to 0;
                }
                """));
        Equal(0, ElfImageVerifier.Verify(image).Count);

        // mmap(2), read(2), and the input limit must be embedded in the
        // generated static runtime. Behavioral coverage is performed by
        // work/tools/validate_linux_input.py under Unicorn.
        Equal(
            true,
            FindSequence(
                image,
                [
                    0xB8, 0x09, 0x00, 0x00, 0x00,
                    0x31, 0xFF,
                    0xBE, 0x00, 0x20, 0x00, 0x00,
                ]) >= 0);
        Equal(
            true,
            FindSequence(
                image,
                [0x48, 0x81, 0xF9, 0x00, 0x10, 0x00, 0x00]) >= 0);
    }

    private static void MatchesEntireCorpus()
    {
        string root = FindRepositoryRoot();
        string corpus = Path.Combine(root, "corpus");
        CorpusManifest manifest = JsonSerializer.Deserialize<CorpusManifest>(
            File.ReadAllText(Path.Combine(corpus, "manifest.json")))
            ?? throw new InvalidDataException("manifesto vazio");
        int accepted = 0;
        int rejected = 0;
        foreach (CorpusCase item in manifest.Cases)
        {
            SourceText source = SourceText.Load(
                Path.Combine(corpus, item.Path));
            NativeCompilationResult result =
                LinuxX64Backend.Compile(source);
            if (item.Expect == "accept")
            {
                accepted++;
                byte[] image = RequireImage(result);
                Equal(0, ElfImageVerifier.Verify(image).Count);
            }
            else
            {
                rejected++;
                if (result.Success || result.Image is not null)
                {
                    throw new InvalidOperationException(
                        $"caso rejeitado gerou ELF: {item.Id}");
                }
            }
        }

        Equal(22, accepted);
        Equal(29, rejected);
    }

    private static void CompilesAllExamples()
    {
        string examples = Path.Combine(
            FindRepositoryRoot(),
            "examples");
        string[] files = Directory.GetFiles(
            examples,
            "*.clarp",
            SearchOption.TopDirectoryOnly);
        Equal(6, files.Length);
        foreach (string file in files)
        {
            byte[] image = RequireImage(
                LinuxX64Backend.Compile(SourceText.Load(file)));
            Equal(0, ElfImageVerifier.Verify(image).Count);
        }
    }

    private static NativeCompilationResult Compile(string body) =>
        LinuxX64Backend.Compile(
            new SourceText(
                "namespace tests.linux;\n\n" + body,
                "linux-test.clarp"));

    private static byte[] RequireImage(
        NativeCompilationResult result)
    {
        if (!result.Success || result.Image is null)
        {
            string diagnostics = string.Join(
                "; ",
                result.Diagnostics.Select(
                    item => $"{item.Code}: {item.Message}"));
            string semantic = string.Join(
                "; ",
                result.IrResult.SemanticResult.Diagnostics.Select(
                    item => $"{item.Code}: {item.Message}"));
            throw new InvalidOperationException(
                $"backend Linux falhou: {diagnostics}; {semantic}");
        }

        return result.Image;
    }

    private static IReadOnlyList<(uint Type, uint Flags)>
        ReadProgramHeaders(byte[] image)
    {
        ulong offset = ReadUInt64(image, 32);
        ushort size = ReadUInt16(image, 54);
        ushort count = ReadUInt16(image, 56);
        var result = new List<(uint Type, uint Flags)>();
        for (int index = 0; index < count; index++)
        {
            int position = checked(
                (int)(offset + (ulong)(index * size)));
            result.Add(
                (
                    ReadUInt32(image, position),
                    ReadUInt32(image, position + 4)
                ));
        }

        return result;
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(
                    Path.Combine(
                        current.FullName,
                        "corpus",
                        "manifest.json")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException(
            "raiz do repositório não encontrada");
    }

    private static ushort ReadUInt16(byte[] image, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(
            image.AsSpan(offset, sizeof(ushort)));

    private static uint ReadUInt32(byte[] image, int offset) =>
        BinaryPrimitives.ReadUInt32LittleEndian(
            image.AsSpan(offset, sizeof(uint)));

    private static ulong ReadUInt64(byte[] image, int offset) =>
        BinaryPrimitives.ReadUInt64LittleEndian(
            image.AsSpan(offset, sizeof(ulong)));

    private static int FindSequence(
        ReadOnlySpan<byte> image,
        ReadOnlySpan<byte> sequence)
    {
        for (int offset = 0;
             offset <= image.Length - sequence.Length;
             offset++)
        {
            if (image.Slice(offset, sequence.Length)
                .SequenceEqual(sequence))
            {
                return offset;
            }
        }

        return -1;
    }

    private static void Contains(string expected, string actual)
    {
        if (!actual.Contains(expected, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"texto esperado não encontrado: `{expected}`");
        }
    }

    private static void Equal<T>(T expected, T actual)
        where T : notnull
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
        {
            throw new InvalidOperationException(
                $"esperado `{expected}`, obtido `{actual}`");
        }
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            _passed++;
            Console.WriteLine($"[ok] {name}");
        }
        catch (Exception exception)
        {
            _failed++;
            Console.Error.WriteLine(
                $"[falha] {name}: {exception.Message}");
        }
    }
}
