namespace CLarp.Compiler.Backend.LinuxX64;

internal sealed class LinuxNativeCodeEmission
{
    public LinuxNativeCodeEmission(
        LinuxX64CodeBuffer code,
        LinuxNativeDataBuilder readOnlyData,
        string entryPointLabel)
    {
        Code = code;
        ReadOnlyData = readOnlyData;
        EntryPointLabel = entryPointLabel;
    }

    public LinuxX64CodeBuffer Code { get; }

    public LinuxNativeDataBuilder ReadOnlyData { get; }

    public string EntryPointLabel { get; }
}
