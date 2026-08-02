namespace CLarp.Compiler.Backend.WindowsX64;

internal sealed record NativeFunctionRange(
    string Name,
    int BeginOffset,
    int EndOffset,
    int FrameSize);

internal sealed class NativeCodeEmission
{
    public NativeCodeEmission(
        X64CodeBuffer code,
        NativeDataBuilder readOnlyData,
        NativeDataBuilder writableData,
        IReadOnlyList<NativeFunctionRange> functions,
        string entryPointLabel)
    {
        Code = code;
        ReadOnlyData = readOnlyData;
        WritableData = writableData;
        Functions = functions;
        EntryPointLabel = entryPointLabel;
    }

    public X64CodeBuffer Code { get; }

    public NativeDataBuilder ReadOnlyData { get; }

    public NativeDataBuilder WritableData { get; }

    public IReadOnlyList<NativeFunctionRange> Functions { get; }

    public string EntryPointLabel { get; }
}
