using CLarp.Compiler.Backend.LinuxX64;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Backend;

public static class LinuxX64Backend
{
    public static NativeCompilationResult Compile(SourceText source)
    {
        ArgumentNullException.ThrowIfNull(source);
        TypedIrResult irResult = TypedIrLowerer.Lower(source);
        if (!irResult.Success || irResult.Program is null)
        {
            IReadOnlyList<NativeBackendDiagnostic> diagnostics =
                irResult.SemanticResult.Success
                && irResult.VerificationErrors.Count > 0
                    ? [
                        new NativeBackendDiagnostic(
                            "B5101",
                            "a IR falhou na verificação: "
                            + string.Join(
                                "; ",
                                irResult.VerificationErrors)),
                    ]
                    : [];
            return new NativeCompilationResult(
                irResult,
                null,
                diagnostics);
        }

        try
        {
            LinuxNativeCodeEmission emission =
                new LinuxX64NativeCodeEmitter(irResult.Program).Emit();
            byte[] image = Elf64Writer.Write(emission);
            IReadOnlyList<string> imageErrors =
                ElfImageVerifier.Verify(image);
            if (imageErrors.Count > 0)
            {
                return new NativeCompilationResult(
                    irResult,
                    null,
                    [
                        new NativeBackendDiagnostic(
                            "B5104",
                            "a imagem ELF64 falhou na verificação: "
                            + string.Join("; ", imageErrors)),
                    ]);
            }

            return new NativeCompilationResult(
                irResult,
                image,
                []);
        }
        catch (LinuxNativeImageException exception)
        {
            return new NativeCompilationResult(
                irResult,
                null,
                [
                    new NativeBackendDiagnostic(
                        exception.Code,
                        exception.Message),
                ]);
        }
        catch (OverflowException exception)
        {
            return new NativeCompilationResult(
                irResult,
                null,
                [
                    new NativeBackendDiagnostic(
                        "B5104",
                        "a imagem nativa excedeu um limite ELF64: "
                        + exception.Message),
                ]);
        }
    }
}
