using System.Numerics;
using CLarp.Compiler.Semantics;

namespace CLarp.Compiler.Intermediate;

public static class TypedIrVerifier
{
    public static IReadOnlyList<string> Verify(IrProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        var verifier = new Verifier(program);
        verifier.Run();
        return verifier.Errors.ToArray();
    }

    private sealed class Verifier
    {
        private readonly IrProgram _program;
        private readonly Dictionary<string, IrFunctionReference> _externals =
            new(StringComparer.Ordinal);
        private readonly Dictionary<string, IrFunction> _functions =
            new(StringComparer.Ordinal);

        public Verifier(IrProgram program)
        {
            _program = program;
        }

        public List<string> Errors { get; } = [];

        public void Run()
        {
            if (string.IsNullOrWhiteSpace(_program.NamespaceName))
            {
                Errors.Add("programa: namespace vazio.");
            }

            foreach (IrFunctionReference external
                     in _program.ExternalFunctions)
            {
                if (!external.IsExternal)
                {
                    Errors.Add(
                        $"externa `@{external.Name}` não está marcada "
                        + "como externa.");
                }

                if (!_externals.TryAdd(external.Name, external))
                {
                    Errors.Add(
                        $"externa `@{external.Name}` está duplicada.");
                }

                ValidateSignature(
                    external.Name,
                    external.ReturnType,
                    external.ParameterTypes);
            }

            foreach (IrFunction function in _program.Functions)
            {
                if (!_functions.TryAdd(function.Name, function))
                {
                    Errors.Add(
                        $"função `@{function.Name}` está duplicada.");
                }

                ValidateSignature(
                    function.Name,
                    function.ReturnType,
                    function.Parameters.Select(item => item.Type));
            }

            foreach (IrFunction function in _program.Functions)
            {
                VerifyFunction(function);
            }
        }

        private void VerifyFunction(IrFunction function)
        {
            string context = $"@{function.Name}";
            if (function.Blocks.Count == 0)
            {
                Add(context, "não possui blocos básicos.");
                return;
            }

            if (function.Blocks[0].Label.Name != "entry")
            {
                Add(context, "o primeiro bloco precisa se chamar `entry`.");
            }

            var variables = new HashSet<string>(StringComparer.Ordinal);
            foreach (IrVariable parameter in function.Parameters)
            {
                if (parameter.Kind != IrVariableKind.Parameter)
                {
                    Add(
                        context,
                        $"parâmetro `{parameter.Name}` possui categoria "
                        + $"`{parameter.Kind}`.");
                }

                AddVariable(context, parameter, variables);
            }

            foreach (IrVariable local in function.Locals)
            {
                if (local.Kind == IrVariableKind.Parameter)
                {
                    Add(
                        context,
                        $"local `{local.Name}` foi marcado como parâmetro.");
                }

                AddVariable(context, local, variables);
            }

            var labels = new HashSet<string>(StringComparer.Ordinal);
            foreach (IrBasicBlock block in function.Blocks)
            {
                if (string.IsNullOrWhiteSpace(block.Label.Name))
                {
                    Add(context, "há um bloco com rótulo vazio.");
                }
                else if (!labels.Add(block.Label.Name))
                {
                    Add(
                        context,
                        $"rótulo `{block.Label.Name}` está duplicado.");
                }
            }

            var allTemporaryTypes = new Dictionary<int, TypeSymbol>();
            foreach (IrBasicBlock block in function.Blocks)
            {
                VerifyBlock(
                    function,
                    block,
                    labels,
                    variables,
                    allTemporaryTypes);
            }
        }

        private void VerifyBlock(
            IrFunction function,
            IrBasicBlock block,
            HashSet<string> labels,
            HashSet<string> variables,
            Dictionary<int, TypeSymbol> allTemporaryTypes)
        {
            string context = $"@{function.Name}/{block.Label.Name}";
            var available = new Dictionary<int, TypeSymbol>();

            foreach (IrInstruction instruction in block.Instructions)
            {
                ValidateSpan(context, instruction.SourceSpan);
                switch (instruction)
                {
                    case IrConstantInstruction constant:
                        ValidateConstant(context, constant);
                        Define(
                            context,
                            constant.Target,
                            available,
                            allTemporaryTypes);
                        break;

                    case IrLoadInstruction load:
                        ValidateVariable(
                            context,
                            load.Variable,
                            variables);
                        if (load.Target.Type != load.Variable.Type)
                        {
                            Add(
                                context,
                                "load produz tipo diferente do local.");
                        }

                        Define(
                            context,
                            load.Target,
                            available,
                            allTemporaryTypes);
                        break;

                    case IrStoreInstruction store:
                        ValidateVariable(
                            context,
                            store.Variable,
                            variables);
                        Use(context, store.Source, available);
                        if (store.Variable.Type != store.Source.Type)
                        {
                            Add(
                                context,
                                "store combina tipos incompatíveis.");
                        }

                        break;

                    case IrUnaryInstruction unary:
                        Use(context, unary.Operand, available);
                        ValidateUnary(context, unary);
                        Define(
                            context,
                            unary.Target,
                            available,
                            allTemporaryTypes);
                        break;

                    case IrBinaryInstruction binary:
                        Use(context, binary.Left, available);
                        Use(context, binary.Right, available);
                        ValidateBinary(context, binary);
                        Define(
                            context,
                            binary.Target,
                            available,
                            allTemporaryTypes);
                        break;

                    case IrCallInstruction call:
                        foreach (IrTemporary argument in call.Arguments)
                        {
                            Use(context, argument, available);
                        }

                        ValidateCall(context, call);
                        if (call.Target is not null)
                        {
                            Define(
                                context,
                                call.Target,
                                available,
                                allTemporaryTypes);
                        }

                        break;

                    default:
                        Add(
                            context,
                            $"instrução `{instruction.GetType().Name}` "
                            + "não reconhecida.");
                        break;
                }
            }

            ValidateSpan(context, block.Terminator.SourceSpan);
            switch (block.Terminator)
            {
                case IrJumpTerminator jump:
                    ValidateTarget(context, jump.Target, labels);
                    break;

                case IrBranchTerminator branch:
                    Use(context, branch.Condition, available);
                    if (branch.Condition.Type != TypeSymbol.Bool)
                    {
                        Add(context, "branch exige condição `bool`.");
                    }

                    ValidateTarget(context, branch.TrueTarget, labels);
                    ValidateTarget(context, branch.FalseTarget, labels);
                    break;

                case IrReturnTerminator result:
                    if (result.Value is not null)
                    {
                        Use(context, result.Value, available);
                    }

                    ValidateReturn(context, function, result);
                    break;

                default:
                    Add(
                        context,
                        $"terminador `{block.Terminator.GetType().Name}` "
                        + "não reconhecido.");
                    break;
            }
        }

        private void ValidateCall(
            string context,
            IrCallInstruction call)
        {
            IrFunctionReference? declaration = null;
            if (call.Function.IsExternal)
            {
                _externals.TryGetValue(
                    call.Function.Name,
                    out declaration);
            }
            else if (_functions.TryGetValue(
                         call.Function.Name,
                         out IrFunction? function))
            {
                declaration = new IrFunctionReference(
                    function.Name,
                    function.ReturnType,
                    function.Parameters.Select(item => item.Type).ToArray(),
                    false);
            }

            if (declaration is null)
            {
                Add(
                    context,
                    $"chamada referencia função inexistente "
                    + $"`@{call.Function.Name}`.");
                return;
            }

            if (declaration.ReturnType != call.Function.ReturnType
                || !declaration.ParameterTypes.SequenceEqual(
                    call.Function.ParameterTypes))
            {
                Add(
                    context,
                    $"referência de `@{call.Function.Name}` possui "
                    + "assinatura divergente.");
            }

            if (call.Arguments.Count
                != call.Function.ParameterTypes.Count)
            {
                Add(
                    context,
                    $"chamada de `@{call.Function.Name}` possui "
                    + "quantidade errada de argumentos.");
            }
            else
            {
                for (int index = 0;
                     index < call.Arguments.Count;
                     index++)
                {
                    if (call.Arguments[index].Type
                        != call.Function.ParameterTypes[index])
                    {
                        Add(
                            context,
                            $"argumento {index + 1} de "
                            + $"`@{call.Function.Name}` possui tipo errado.");
                    }
                }
            }

            if (call.Function.ReturnType == TypeSymbol.Void)
            {
                if (call.Target is not null)
                {
                    Add(
                        context,
                        "chamada `void` não pode definir temporário.");
                }
            }
            else if (call.Target is null
                     || call.Target.Type != call.Function.ReturnType)
            {
                Add(
                    context,
                    $"chamada de `@{call.Function.Name}` não captura "
                    + "corretamente o retorno.");
            }
        }

        private void ValidateConstant(
            string context,
            IrConstantInstruction constant)
        {
            bool valid = constant.Target.Type switch
            {
                var type when type == TypeSymbol.I32 =>
                    constant.Value is BigInteger signed
                    && signed >= int.MinValue
                    && signed <= int.MaxValue,
                var type when type == TypeSymbol.U32 =>
                    constant.Value is BigInteger unsigned
                    && unsigned >= uint.MinValue
                    && unsigned <= uint.MaxValue,
                var type when type == TypeSymbol.Bool =>
                    constant.Value is bool,
                var type when type == TypeSymbol.Str =>
                    constant.Value is string,
                _ => false,
            };
            if (!valid)
            {
                Add(
                    context,
                    $"constante não corresponde ao tipo "
                    + $"`{constant.Target.Type}`.");
            }
        }

        private void ValidateUnary(
            string context,
            IrUnaryInstruction unary)
        {
            bool valid = unary.Operator switch
            {
                IrUnaryOperator.Identity =>
                    unary.Operand.Type.IsNumeric
                    && unary.Target.Type == unary.Operand.Type,
                IrUnaryOperator.Negate =>
                    unary.Operand.Type == TypeSymbol.I32
                    && unary.Target.Type == TypeSymbol.I32,
                IrUnaryOperator.LogicalNot =>
                    unary.Operand.Type == TypeSymbol.Bool
                    && unary.Target.Type == TypeSymbol.Bool,
                _ => false,
            };
            if (!valid)
            {
                Add(context, "operação unária possui tipos inválidos.");
            }
        }

        private void ValidateBinary(
            string context,
            IrBinaryInstruction binary)
        {
            bool arithmetic = binary.Operator
                is IrBinaryOperator.Add
                or IrBinaryOperator.Subtract
                or IrBinaryOperator.Multiply
                or IrBinaryOperator.Divide
                or IrBinaryOperator.Remainder;
            bool ordering = binary.Operator
                is IrBinaryOperator.Less
                or IrBinaryOperator.LessOrEqual
                or IrBinaryOperator.Greater
                or IrBinaryOperator.GreaterOrEqual;
            bool equality = binary.Operator
                is IrBinaryOperator.Equal
                or IrBinaryOperator.NotEqual;

            bool valid = binary.Left.Type == binary.Right.Type
                && (arithmetic
                    ? binary.Left.Type.IsNumeric
                      && binary.Target.Type == binary.Left.Type
                    : ordering
                        ? binary.Left.Type.IsNumeric
                          && binary.Target.Type == TypeSymbol.Bool
                        : equality
                          && binary.Left.Type != TypeSymbol.Void
                          && binary.Target.Type == TypeSymbol.Bool);
            if (!valid)
            {
                Add(context, "operação binária possui tipos inválidos.");
            }
        }

        private void ValidateReturn(
            string context,
            IrFunction function,
            IrReturnTerminator result)
        {
            if (function.ReturnType == TypeSymbol.Void)
            {
                if (result.Value is not null)
                {
                    Add(context, "função `void` retorna um valor.");
                }

                return;
            }

            if (result.Value is null
                || result.Value.Type != function.ReturnType)
            {
                Add(
                    context,
                    $"retorno não corresponde a `{function.ReturnType}`.");
            }
        }

        private void Define(
            string context,
            IrTemporary temporary,
            Dictionary<int, TypeSymbol> available,
            Dictionary<int, TypeSymbol> allTemporaryTypes)
        {
            if (temporary.Type.IsError
                || temporary.Type == TypeSymbol.Void)
            {
                Add(
                    context,
                    $"temporário `%t{temporary.Index}` possui tipo "
                    + $"inválido `{temporary.Type}`.");
            }

            if (!allTemporaryTypes.TryAdd(
                    temporary.Index,
                    temporary.Type))
            {
                Add(
                    context,
                    $"temporário `%t{temporary.Index}` possui mais "
                    + "de uma definição.");
            }

            available[temporary.Index] = temporary.Type;
        }

        private void Use(
            string context,
            IrTemporary temporary,
            Dictionary<int, TypeSymbol> available)
        {
            if (!available.TryGetValue(
                    temporary.Index,
                    out TypeSymbol? type))
            {
                Add(
                    context,
                    $"temporário `%t{temporary.Index}` é usado fora "
                    + "do bloco em que foi definido.");
            }
            else if (type != temporary.Type)
            {
                Add(
                    context,
                    $"temporário `%t{temporary.Index}` é usado com "
                    + "tipo divergente.");
            }
        }

        private void AddVariable(
            string context,
            IrVariable variable,
            HashSet<string> variables)
        {
            if (variable.Type.IsError
                || variable.Type == TypeSymbol.Void)
            {
                Add(
                    context,
                    $"variável `{variable.Name}` possui tipo inválido "
                    + $"`{variable.Type}`.");
            }

            string key = variable.Kind == IrVariableKind.Parameter
                ? $"p:{variable.Index}"
                : $"v:{variable.Index}";
            if (!variables.Add(key))
            {
                Add(
                    context,
                    $"slot `{key}` está duplicado.");
            }
        }

        private void ValidateVariable(
            string context,
            IrVariable variable,
            HashSet<string> variables)
        {
            string key = variable.Kind == IrVariableKind.Parameter
                ? $"p:{variable.Index}"
                : $"v:{variable.Index}";
            if (!variables.Contains(key))
            {
                Add(
                    context,
                    $"slot `{key}` não pertence à função.");
            }
        }

        private void ValidateSignature(
            string name,
            TypeSymbol returnType,
            IEnumerable<TypeSymbol> parameterTypes)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                Errors.Add("assinatura de função com nome vazio.");
            }

            if (returnType.IsError)
            {
                Errors.Add(
                    $"assinatura de `@{name}` possui retorno inválido.");
            }

            if (parameterTypes.Any(
                    type => type.IsError || type == TypeSymbol.Void))
            {
                Errors.Add(
                    $"assinatura de `@{name}` possui parâmetro inválido.");
            }
        }

        private void ValidateTarget(
            string context,
            IrLabel target,
            HashSet<string> labels)
        {
            if (!labels.Contains(target.Name))
            {
                Add(
                    context,
                    $"salto aponta para rótulo inexistente "
                    + $"`{target.Name}`.");
            }
        }

        private void ValidateSpan(
            string context,
            Text.TextSpan span)
        {
            if (span.Start < 0 || span.Length < 0)
            {
                Add(context, $"span de origem inválido `{span}`.");
            }
        }

        private void Add(string context, string message) =>
            Errors.Add($"{context}: {message}");
    }
}
