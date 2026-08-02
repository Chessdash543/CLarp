namespace CLarp.Compiler.Backend.LinuxX64;

internal sealed class LinuxNativeImageException : Exception
{
    public LinuxNativeImageException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
