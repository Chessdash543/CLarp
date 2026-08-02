using CLarp.Compiler.Backend.WindowsX64;
using CLarp.Compiler.Intermediate;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Backend;

public static class WindowsX64Backend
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
                            "B5001",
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
            NativeCodeEmission emission =
                new NativeCodeEmitter(irResult.Program).Emit();
            byte[] image = Pe32PlusWriter.Write(emission);
            IReadOnlyList<string> imageErrors =
                PeImageVerifier.Verify(image);
            if (imageErrors.Count > 0)
            {
                return new NativeCompilationResult(
                    irResult,
                    null,
                    [
                        new NativeBackendDiagnostic(
                            "B5004",
                            "a imagem PE32+ falhou na verificação: "
                            + string.Join("; ", imageErrors)),
                    ]);
            }

            return new NativeCompilationResult(
                irResult,
                image,
                []);
        }
        catch (NativeImageException exception)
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
                        "B5004",
                        "a imagem nativa excedeu um limite PE32+: "
                        + exception.Message),
                ]);
        }
    }
}
