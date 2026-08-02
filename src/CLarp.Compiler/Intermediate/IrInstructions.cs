using CLarp.Compiler.Text;

namespace CLarp.Compiler.Intermediate;

public enum IrUnaryOperator
{
    Identity,
    Negate,
    LogicalNot,
}

public enum IrBinaryOperator
{
    Add,
    Subtract,
    Multiply,
    Divide,
    Remainder,
    Equal,
    NotEqual,
    Less,
    LessOrEqual,
    Greater,
    GreaterOrEqual,
}

public abstract record IrInstruction(TextSpan SourceSpan);

public sealed record IrConstantInstruction(
    IrTemporary Target,
    object Value,
    TextSpan Span) : IrInstruction(Span);

public sealed record IrLoadInstruction(
    IrTemporary Target,
    IrVariable Variable,
    TextSpan Span) : IrInstruction(Span);

public sealed record IrStoreInstruction(
    IrVariable Variable,
    IrTemporary Source,
    TextSpan Span) : IrInstruction(Span);

public sealed record IrUnaryInstruction(
    IrTemporary Target,
    IrUnaryOperator Operator,
    IrTemporary Operand,
    TextSpan Span) : IrInstruction(Span);

public sealed record IrBinaryInstruction(
    IrTemporary Target,
    IrBinaryOperator Operator,
    IrTemporary Left,
    IrTemporary Right,
    TextSpan Span) : IrInstruction(Span);

public sealed record IrCallInstruction(
    IrTemporary? Target,
    IrFunctionReference Function,
    IReadOnlyList<IrTemporary> Arguments,
    TextSpan Span) : IrInstruction(Span);

public abstract record IrTerminator(TextSpan SourceSpan);

public sealed record IrJumpTerminator(
    IrLabel Target,
    TextSpan Span) : IrTerminator(Span);

public sealed record IrBranchTerminator(
    IrTemporary Condition,
    IrLabel TrueTarget,
    IrLabel FalseTarget,
    TextSpan Span) : IrTerminator(Span);

public sealed record IrReturnTerminator(
    IrTemporary? Value,
    TextSpan Span) : IrTerminator(Span);
