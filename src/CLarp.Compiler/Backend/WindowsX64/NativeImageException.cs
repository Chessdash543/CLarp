namespace CLarp.Compiler.Backend.WindowsX64;

internal sealed class NativeImageException : Exception
{
    public NativeImageException(string code, string message)
        : base(message)
    {
        Code = code;
    }

    public string Code { get; }
}
