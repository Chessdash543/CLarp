namespace CLarp.Compiler.Semantics;

internal readonly record struct FlowResult(bool AlwaysReturns)
{
    public static readonly FlowResult Continues = new(false);
    public static readonly FlowResult Returns = new(true);
}
