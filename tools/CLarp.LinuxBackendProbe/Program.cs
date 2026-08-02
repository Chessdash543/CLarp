using CLarp.Compiler.Backend;
using CLarp.Compiler.Backend.LinuxX64;
using CLarp.Compiler.Text;

if (args.Length != 2)
{
    Console.Error.WriteLine(
        "uso: CLarp.LinuxBackendProbe <fonte.clarp> <saida>");
    return 2;
}

SourceText source;
try
{
    source = SourceText.Load(args[0]);
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception.Message);
    return 4;
}

NativeCompilationResult result = LinuxX64Backend.Compile(source);
if (!result.Success || result.Image is null)
{
    foreach (var diagnostic
        in result.IrResult.SemanticResult.Diagnostics)
    {
        Console.Error.WriteLine(
            $"{diagnostic.Code}: {diagnostic.Message}");
    }

    foreach (NativeBackendDiagnostic diagnostic in result.Diagnostics)
    {
        Console.Error.WriteLine(
            $"{diagnostic.Code}: {diagnostic.Message}");
    }

    return 1;
}

IReadOnlyList<string> verification =
    ElfImageVerifier.Verify(result.Image);
if (verification.Count != 0)
{
    foreach (string error in verification)
    {
        Console.Error.WriteLine(error);
    }

    return 3;
}

File.WriteAllBytes(args[1], result.Image);
Console.WriteLine(
    $"ELF64 Linux x86_64: {result.Image.Length} bytes -> {args[1]}");
return 0;
