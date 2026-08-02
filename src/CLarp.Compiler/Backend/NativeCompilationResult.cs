using CLarp.Compiler.Intermediate;

namespace CLarp.Compiler.Backend;

public sealed class NativeCompilationResult
{
    public NativeCompilationResult(
        TypedIrResult irResult,
        byte[]? image,
        IReadOnlyList<NativeBackendDiagnostic> diagnostics)
    {
        IrResult = irResult;
        Image = image;
        Diagnostics = diagnostics;
    }

    public TypedIrResult IrResult { get; }

    public byte[]? Image { get; }

    public IReadOnlyList<NativeBackendDiagnostic> Diagnostics { get; }

    public bool Success =>
        IrResult.Success
        && Image is not null
        && Diagnostics.Count == 0;
}
