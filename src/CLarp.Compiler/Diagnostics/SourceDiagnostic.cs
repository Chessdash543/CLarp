using CLarp.Compiler.Text;

namespace CLarp.Compiler.Diagnostics;

public sealed record SourceDiagnostic(
    string Code,
    string Message,
    SourceText Source,
    TextSpan Span);
