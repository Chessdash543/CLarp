namespace CLarp.Compiler.Semantics;

public sealed record TypeSymbol(string Name)
{
    public static readonly TypeSymbol Error = new("<error>");
    public static readonly TypeSymbol I32 = new("i32");
    public static readonly TypeSymbol U32 = new("u32");
    public static readonly TypeSymbol Bool = new("bool");
    public static readonly TypeSymbol Str = new("str");
    public static readonly TypeSymbol Void = new("void");

    public bool IsNumeric => this == I32 || this == U32;

    public bool IsError => this == Error;

    public override string ToString() => Name;
}
