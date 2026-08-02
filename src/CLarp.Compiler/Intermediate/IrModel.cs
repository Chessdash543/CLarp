using CLarp.Compiler.Semantics;

namespace CLarp.Compiler.Intermediate;

public enum IrVariableKind
{
    Parameter,
    Local,
    Synthetic,
}

public sealed record IrVariable(
    int Index,
    string Name,
    TypeSymbol Type,
    IrVariableKind Kind);

public sealed record IrTemporary(
    int Index,
    TypeSymbol Type);

public sealed record IrLabel(string Name);

public sealed record IrFunctionReference(
    string Name,
    TypeSymbol ReturnType,
    IReadOnlyList<TypeSymbol> ParameterTypes,
    bool IsExternal);

public sealed class IrProgram
{
    public IrProgram(
        string namespaceName,
        IReadOnlyList<IrFunctionReference> externalFunctions,
        IReadOnlyList<IrFunction> functions)
    {
        NamespaceName = namespaceName;
        ExternalFunctions = externalFunctions;
        Functions = functions;
    }

    public string NamespaceName { get; }

    public IReadOnlyList<IrFunctionReference> ExternalFunctions { get; }

    public IReadOnlyList<IrFunction> Functions { get; }
}

public sealed class IrFunction
{
    public IrFunction(
        string name,
        TypeSymbol returnType,
        IReadOnlyList<IrVariable> parameters,
        IReadOnlyList<IrVariable> locals,
        IReadOnlyList<IrBasicBlock> blocks)
    {
        Name = name;
        ReturnType = returnType;
        Parameters = parameters;
        Locals = locals;
        Blocks = blocks;
    }

    public string Name { get; }

    public TypeSymbol ReturnType { get; }

    public IReadOnlyList<IrVariable> Parameters { get; }

    public IReadOnlyList<IrVariable> Locals { get; }

    public IReadOnlyList<IrBasicBlock> Blocks { get; }
}

public sealed class IrBasicBlock
{
    public IrBasicBlock(
        IrLabel label,
        IReadOnlyList<IrInstruction> instructions,
        IrTerminator terminator)
    {
        Label = label;
        Instructions = instructions;
        Terminator = terminator;
    }

    public IrLabel Label { get; }

    public IReadOnlyList<IrInstruction> Instructions { get; }

    public IrTerminator Terminator { get; }
}
