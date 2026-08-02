namespace CLarp.Compiler.Backend;

public sealed record NativeBackendDiagnostic(
    string Code,
    string Message)
{
    public override string ToString() =>
        $"erro[{Code}]: {Message}";
}
