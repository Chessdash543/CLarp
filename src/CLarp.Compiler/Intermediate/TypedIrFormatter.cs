using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace CLarp.Compiler.Intermediate;

public static class TypedIrFormatter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static string Format(IrProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var builder = new StringBuilder();
        builder.AppendLine("typed-ir 1");
        builder.Append("namespace ");
        builder.AppendLine(program.NamespaceName);

        foreach (IrFunctionReference external
                 in program.ExternalFunctions)
        {
            builder.AppendLine();
            builder.Append("extern fn @");
            builder.Append(external.Name);
            AppendSignature(
                builder,
                external.ParameterTypes,
                external.ReturnType);
        }

        foreach (IrFunction function in program.Functions)
        {
            builder.AppendLine();
            AppendFunction(builder, function);
        }

        return builder.ToString()
            .ReplaceLineEndings("\n")
            .TrimEnd();
    }

    private static void AppendFunction(
        StringBuilder builder,
        IrFunction function)
    {
        builder.Append("fn @");
        builder.Append(function.Name);
        builder.Append('(');
        for (int index = 0;
             index < function.Parameters.Count;
             index++)
        {
            if (index > 0)
            {
                builder.Append(", ");
            }

            IrVariable parameter = function.Parameters[index];
            builder.Append(FormatVariable(parameter));
            builder.Append(' ');
            builder.Append(parameter.Name);
            builder.Append(": ");
            builder.Append(parameter.Type);
        }

        builder.Append(") -> ");
        builder.Append(function.ReturnType);
        builder.AppendLine(" {");

        if (function.Locals.Count > 0)
        {
            builder.AppendLine("  locals:");
            foreach (IrVariable local in function.Locals)
            {
                builder.Append("    ");
                builder.Append(FormatVariable(local));
                builder.Append(' ');
                builder.Append(local.Name);
                builder.Append(": ");
                builder.Append(local.Type);
                if (local.Kind == IrVariableKind.Synthetic)
                {
                    builder.Append(" [synthetic]");
                }

                builder.AppendLine();
            }
        }

        foreach (IrBasicBlock block in function.Blocks)
        {
            builder.Append("  ");
            builder.Append(block.Label.Name);
            builder.AppendLine(":");
            foreach (IrInstruction instruction in block.Instructions)
            {
                builder.Append("    ");
                AppendInstruction(builder, instruction);
                builder.AppendLine();
            }

            builder.Append("    ");
            AppendTerminator(builder, block.Terminator);
            builder.AppendLine();
        }

        builder.Append('}');
    }

    private static void AppendSignature(
        StringBuilder builder,
        IReadOnlyList<Semantics.TypeSymbol> parameters,
        Semantics.TypeSymbol returnType)
    {
        builder.Append('(');
        builder.Append(string.Join(", ", parameters));
        builder.Append(") -> ");
        builder.Append(returnType);
    }

    private static void AppendInstruction(
        StringBuilder builder,
        IrInstruction instruction)
    {
        switch (instruction)
        {
            case IrConstantInstruction constant:
                AppendDefinition(builder, constant.Target);
                builder.Append(" = const ");
                builder.Append(FormatConstant(constant.Value));
                break;

            case IrLoadInstruction load:
                AppendDefinition(builder, load.Target);
                builder.Append(" = load ");
                builder.Append(FormatVariable(load.Variable));
                break;

            case IrStoreInstruction store:
                builder.Append("store ");
                builder.Append(FormatVariable(store.Variable));
                builder.Append(", ");
                builder.Append(FormatTemporary(store.Source));
                break;

            case IrUnaryInstruction unary:
                AppendDefinition(builder, unary.Target);
                builder.Append(" = unary.");
                builder.Append(FormatUnary(unary.Operator));
                builder.Append(' ');
                builder.Append(FormatTemporary(unary.Operand));
                break;

            case IrBinaryInstruction binary:
                AppendDefinition(builder, binary.Target);
                builder.Append(" = binary.");
                builder.Append(FormatBinary(binary.Operator));
                builder.Append(' ');
                builder.Append(FormatTemporary(binary.Left));
                builder.Append(", ");
                builder.Append(FormatTemporary(binary.Right));
                break;

            case IrCallInstruction call:
                if (call.Target is not null)
                {
                    AppendDefinition(builder, call.Target);
                    builder.Append(" = ");
                }

                builder.Append("call @");
                builder.Append(call.Function.Name);
                builder.Append('(');
                builder.Append(
                    string.Join(
                        ", ",
                        call.Arguments.Select(FormatTemporary)));
                builder.Append(')');
                break;

            default:
                throw new InvalidOperationException(
                    $"instrução `{instruction.GetType().Name}` "
                    + "não pode ser formatada.");
        }
    }

    private static void AppendTerminator(
        StringBuilder builder,
        IrTerminator terminator)
    {
        switch (terminator)
        {
            case IrJumpTerminator jump:
                builder.Append("jump ");
                builder.Append(jump.Target.Name);
                break;

            case IrBranchTerminator branch:
                builder.Append("branch ");
                builder.Append(FormatTemporary(branch.Condition));
                builder.Append(", ");
                builder.Append(branch.TrueTarget.Name);
                builder.Append(", ");
                builder.Append(branch.FalseTarget.Name);
                break;

            case IrReturnTerminator result:
                builder.Append("return");
                if (result.Value is not null)
                {
                    builder.Append(' ');
                    builder.Append(FormatTemporary(result.Value));
                }

                break;

            default:
                throw new InvalidOperationException(
                    $"terminador `{terminator.GetType().Name}` "
                    + "não pode ser formatado.");
        }
    }

    private static void AppendDefinition(
        StringBuilder builder,
        IrTemporary temporary)
    {
        builder.Append(FormatTemporary(temporary));
        builder.Append(": ");
        builder.Append(temporary.Type);
    }

    private static string FormatTemporary(IrTemporary temporary) =>
        $"%t{temporary.Index}";

    private static string FormatVariable(IrVariable variable) =>
        variable.Kind == IrVariableKind.Parameter
            ? $"%p{variable.Index}"
            : $"%v{variable.Index}";

    private static string FormatConstant(object value) =>
        value switch
        {
            bool boolean => boolean ? "true" : "false",
            string text => JsonSerializer.Serialize(text, JsonOptions),
            BigInteger integer => integer.ToString(
                CultureInfo.InvariantCulture),
            _ => throw new InvalidOperationException(
                $"constante `{value.GetType().Name}` não pode ser formatada."),
        };

    private static string FormatUnary(IrUnaryOperator operation) =>
        operation switch
        {
            IrUnaryOperator.Identity => "identity",
            IrUnaryOperator.Negate => "negate",
            IrUnaryOperator.LogicalNot => "not",
            _ => throw new InvalidOperationException(
                $"operação unária `{operation}` desconhecida."),
        };

    private static string FormatBinary(IrBinaryOperator operation) =>
        operation switch
        {
            IrBinaryOperator.Add => "add",
            IrBinaryOperator.Subtract => "sub",
            IrBinaryOperator.Multiply => "mul",
            IrBinaryOperator.Divide => "div",
            IrBinaryOperator.Remainder => "rem",
            IrBinaryOperator.Equal => "eq",
            IrBinaryOperator.NotEqual => "ne",
            IrBinaryOperator.Less => "lt",
            IrBinaryOperator.LessOrEqual => "le",
            IrBinaryOperator.Greater => "gt",
            IrBinaryOperator.GreaterOrEqual => "ge",
            _ => throw new InvalidOperationException(
                $"operação binária `{operation}` desconhecida."),
        };
}
