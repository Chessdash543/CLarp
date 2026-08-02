using CLarp.Compiler.Syntax;

namespace CLarp.Compiler.Semantics;

public abstract class Symbol
{
    protected Symbol(
        string name,
        SymbolKind kind,
        ISyntaxElement? declaration)
    {
        Name = name;
        Kind = kind;
        Declaration = declaration;
    }

    public string Name { get; }

    public SymbolKind Kind { get; }

    public ISyntaxElement? Declaration { get; }
}

public sealed class ModuleSymbol : Symbol
{
    public ModuleSymbol(
        string name,
        string qualifiedName,
        UseDeclarationSyntax declaration)
        : base(name, SymbolKind.Module, declaration)
    {
        QualifiedName = qualifiedName;
    }

    public string QualifiedName { get; }
}

public abstract class VariableSymbol : Symbol
{
    protected VariableSymbol(
        string name,
        SymbolKind kind,
        TypeSymbol type,
        ISyntaxElement? declaration)
        : base(name, kind, declaration)
    {
        Type = type;
    }

    public TypeSymbol Type { get; }
}

public sealed class ParameterSymbol : VariableSymbol
{
    public ParameterSymbol(
        string name,
        TypeSymbol type,
        ParameterSyntax? declaration)
        : base(name, SymbolKind.Parameter, type, declaration)
    {
    }
}

public sealed class LocalVariableSymbol : VariableSymbol
{
    public LocalVariableSymbol(
        string name,
        TypeSymbol type,
        VariableDeclarationStatementSyntax declaration)
        : base(name, SymbolKind.LocalVariable, type, declaration)
    {
    }
}

public sealed class FunctionSymbol : Symbol
{
    public FunctionSymbol(
        string name,
        TypeSymbol returnType,
        IReadOnlyList<ParameterSymbol> parameters,
        MemberSyntax? declaration,
        bool isBuiltin = false)
        : base(name, SymbolKind.Function, declaration)
    {
        ReturnType = returnType;
        Parameters = parameters;
        IsBuiltin = isBuiltin;
    }

    public TypeSymbol ReturnType { get; }

    public IReadOnlyList<ParameterSymbol> Parameters { get; }

    public bool IsBuiltin { get; }
}
