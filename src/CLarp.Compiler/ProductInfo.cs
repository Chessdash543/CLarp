using CLarp.Compiler.Execution;

namespace CLarp.Compiler;

public static class ProductInfo
{
    public const string ProductName = "C Larp Compiler";
    public const string Version = "0.1.0-alpha.10";
    public const string LanguageVersion = "0.1";
    public const string Bootstrap = ".NET 10";

    public static string HostTarget =>
        NativeHostSupport.TargetMoniker;

    public static string VersionLine =>
        $"{ProductName} {Version} ({HostTarget})";
}
