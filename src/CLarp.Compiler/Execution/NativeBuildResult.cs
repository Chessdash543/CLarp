using CLarp.Compiler.Backend;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Execution;

public sealed record NativeBuildResult(
    NativeBuildFailure Failure,
    string InputPath,
    string OutputPath,
    SourceText? Source = null,
    NativeCompilationResult? Compilation = null,
    string ErrorMessage = "")
{
    public bool Success =>
        Failure == NativeBuildFailure.None
        && Source is not null
        && Compilation?.Success == true
        && Compilation.Image is not null;

    public int ImageSize => Compilation?.Image?.Length ?? 0;
}

