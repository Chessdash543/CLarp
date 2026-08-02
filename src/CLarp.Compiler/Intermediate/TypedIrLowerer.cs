using System.Numerics;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Semantics;
using CLarp.Compiler.Syntax;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Intermediate;

public static class TypedIrLowerer
{
    public static TypedIrResult Lower(SourceText source) =>
        Lower(SemanticAnalyzer.Analyze(source));

    public static TypedIrResult Lower(
        SemanticAnalysisResult semanticResult)
    {
        ArgumentNullException.ThrowIfNull(semanticResult);
        if (!semanticResult.Success)
        {
            return new TypedIrResult(semanticResult, null, []);
        }

        var lowerer = new ProgramLowerer(semanticResult);
        IrProgram program = lowerer.Lower();
        IReadOnlyList<string> errors = TypedIrVerifier.Verify(program);
        return new TypedIrResult(semanticResult, program, errors);
    }

    private sealed class ProgramLowerer
    {
        private readonly SemanticAnalysisResult _semanticResult;
        private readonly Dictionary<string, IrFunctionReference> _externals =
            new(StringComparer.Ordinal);

        public ProgramLowerer(SemanticAnalysisResult semanticResult)
        {
            _semanticResult = semanticResult;
        }

        public IrProgram Lower()
        {
            CompilationUnitSyntax root =
                _semanticResult.ParseResult.Root;
            string namespaceName = string.Join(
                ".",
                root.Namespace.Name.Parts.Select(part => part.Text));
            var functions = new List<IrFunction>();

            foreach (MemberSyntax member in root.Members)
            {
                if (_semanticResult.Model.GetSymbol(member)
                    is not FunctionSymbol symbol)
                {
                    throw new InvalidOperationException(
                        $"membro `{member.Kind}` não possui símbolo.");
                }

                functions.Add(
                    new FunctionLowerer(
                        _semanticResult.Model,
                        symbol,
                        member,
                        GetFunctionReference).Lower());
            }

            return new IrProgram(
                namespaceName,
                _externals.Values
                    .OrderBy(item => item.Name, StringComparer.Ordinal)
                    .ToArray(),
                functions.ToArray());
        }

        private IrFunctionReference GetFunctionReference(
            FunctionSymbol function)
        {
            string name = function.IsBuiltin
                ? $"std.io::{function.Name}"
                : function.Name;
            var reference = new IrFunctionReference(
                name,
                function.ReturnType,
                function.Parameters.Select(parameter => parameter.Type)
                    .ToArray(),
                function.IsBuiltin);

            if (reference.IsExternal)
            {
                if (_externals.TryGetValue(
                        reference.Name,
                        out IrFunctionReference? existing))
                {
                    return existing;
                }

                _externals.Add(reference.Name, reference);
            }

            return reference;
        }
    }

    private sealed class FunctionLowerer
    {
        private readonly SemanticModel _model;
        private readonly FunctionSymbol _function;
        private readonly MemberSyntax _member;
        private readonly Func<FunctionSymbol, IrFunctionReference>
            _getFunctionReference;
        private readonly Dictionary<VariableSymbol, IrVariable> _variables =
            new(ReferenceEqualityComparer.Instance);
        private readonly List<IrVariable> _parameters = [];
        private readonly List<IrVariable> _locals = [];
        private readonly List<BasicBlockBuilder> _blocks = [];
        private BasicBlockBuilder _current = null!;
        private int _nextTemporary;
        private int _nextLabel;
        private int _nextSynthetic;

        public FunctionLowerer(
            SemanticModel model,
            FunctionSymbol function,
            MemberSyntax member,
            Func<FunctionSymbol, IrFunctionReference> getFunctionReference)
        {
            _model = model;
            _function = function;
            _member = member;
            _getFunctionReference = getFunctionReference;

            for (int index = 0;
                 index < function.Parameters.Count;
                 index++)
            {
                ParameterSymbol parameter = function.Parameters[index];
                var variable = new IrVariable(
                    index,
                    parameter.Name,
                    parameter.Type,
                    IrVariableKind.Parameter);
                _parameters.Add(variable);
                _variables.Add(parameter, variable);
            }
        }

        public IrFunction Lower()
        {
            StartBlock(new IrLabel("entry"));
            BlockStatementSyntax body = _member switch
            {
                MainDeclarationSyntax main => main.Body,
                FunctionDeclarationSyntax function => function.Body,
                _ => throw new InvalidOperationException(
                    $"membro `{_member.Kind}` não possui corpo."),
            };
            LowerBlock(body, breakTarget: null, continueTarget: null);

            if (IsCurrentBlockOpen)
            {
                if (_function.ReturnType != TypeSymbol.Void)
                {
                    throw new InvalidOperationException(
                        $"função `{_function.Name}` terminou sem retorno "
                        + "durante o lowering.");
                }

                Terminate(new IrReturnTerminator(null, body.Span));
            }

            IrBasicBlock[] blocks =
            [
                .. _blocks.Select(block => block.Build()),
            ];
            return new IrFunction(
                _function.Name,
                _function.ReturnType,
                _parameters.ToArray(),
                _locals.ToArray(),
                blocks);
        }

        private bool IsCurrentBlockOpen =>
            _current.Terminator is null;

        private void LowerBlock(
            BlockStatementSyntax block,
            IrLabel? breakTarget,
            IrLabel? continueTarget)
        {
            foreach (StatementSyntax statement in block.Statements)
            {
                if (!IsCurrentBlockOpen)
                {
                    break;
                }

                LowerStatement(statement, breakTarget, continueTarget);
            }
        }

        private void LowerStatement(
            StatementSyntax statement,
            IrLabel? breakTarget,
            IrLabel? continueTarget)
        {
            switch (statement)
            {
                case BlockStatementSyntax block:
                    LowerBlock(block, breakTarget, continueTarget);
                    break;

                case VariableDeclarationStatementSyntax declaration:
                    LowerVariableDeclaration(declaration);
                    break;

                case AssignmentStatementSyntax assignment:
                    LowerAssignment(assignment);
                    break;

                case ExpressionStatementSyntax expression:
                    LowerExpression(expression.Expression);
                    break;

                case IfStatementSyntax ifStatement:
                    LowerIf(ifStatement, breakTarget, continueTarget);
                    break;

                case WhileStatementSyntax whileStatement:
                    LowerWhile(whileStatement);
                    break;

                case ForStatementSyntax forStatement:
                    LowerFor(forStatement);
                    break;

                case BreakStatementSyntax breakStatement:
                    Terminate(
                        new IrJumpTerminator(
                            breakTarget ?? throw new InvalidOperationException(
                                "`break` sem destino durante o lowering."),
                            breakStatement.Span));
                    break;

                case ContinueStatementSyntax continueStatement:
                    Terminate(
                        new IrJumpTerminator(
                            continueTarget
                            ?? throw new InvalidOperationException(
                                "`continue` sem destino durante o lowering."),
                            continueStatement.Span));
                    break;

                case FinishStatementSyntax finish:
                    IrTemporary? value = finish.Expression is null
                        ? null
                        : RequireValue(
                            LowerExpression(finish.Expression),
                            finish.Expression);
                    Terminate(new IrReturnTerminator(value, finish.Span));
                    break;

                default:
                    throw new InvalidOperationException(
                        $"instrução `{statement.Kind}` não pode ser abaixada.");
            }
        }

        private void LowerVariableDeclaration(
            VariableDeclarationStatementSyntax declaration)
        {
            if (_model.GetSymbol(declaration)
                is not LocalVariableSymbol symbol)
            {
                throw new InvalidOperationException(
                    $"local `{declaration.Identifier.Text}` sem símbolo.");
            }

            IrVariable variable = RegisterLocal(symbol);
            if (declaration.Initializer is null)
            {
                return;
            }

            IrTemporary value = RequireValue(
                LowerExpression(declaration.Initializer),
                declaration.Initializer);
            Emit(new IrStoreInstruction(variable, value, declaration.Span));
        }

        private void LowerAssignment(
            AssignmentStatementSyntax assignment)
        {
            if (_model.GetSymbol(assignment) is not VariableSymbol symbol)
            {
                throw new InvalidOperationException(
                    $"atribuição a `{assignment.Identifier.Text}` sem símbolo.");
            }

            IrVariable variable = GetVariable(symbol);
            IrTemporary right = RequireValue(
                LowerExpression(assignment.Expression),
                assignment.Expression);
            if (assignment.OperatorToken.Kind == TokenKind.EqualToken)
            {
                Emit(
                    new IrStoreInstruction(
                        variable,
                        right,
                        assignment.Span));
                return;
            }

            IrTemporary left = EmitLoad(
                variable,
                assignment.Identifier.Span);
            IrTemporary result = NewTemporary(variable.Type);
            Emit(
                new IrBinaryInstruction(
                    result,
                    GetCompoundOperator(assignment.OperatorToken.Kind),
                    left,
                    right,
                    assignment.Span));
            Emit(
                new IrStoreInstruction(
                    variable,
                    result,
                    assignment.Span));
        }

        private void LowerIf(
            IfStatementSyntax statement,
            IrLabel? breakTarget,
            IrLabel? continueTarget)
        {
            IrTemporary condition = RequireValue(
                LowerExpression(statement.Condition),
                statement.Condition);
            IrLabel thenLabel = NewLabel("if.then");

            if (statement.ElseClause is null)
            {
                IrLabel endLabel = NewLabel("if.end");
                Terminate(
                    new IrBranchTerminator(
                        condition,
                        thenLabel,
                        endLabel,
                        statement.Condition.Span));

                StartBlock(thenLabel);
                LowerStatement(
                    statement.ThenStatement,
                    breakTarget,
                    continueTarget);
                if (IsCurrentBlockOpen)
                {
                    Terminate(
                        new IrJumpTerminator(
                            endLabel,
                            statement.ThenStatement.Span));
                }

                StartBlock(endLabel);
                return;
            }

            IrLabel elseLabel = NewLabel("if.else");
            IrLabel joinLabel = NewLabel("if.end");
            Terminate(
                new IrBranchTerminator(
                    condition,
                    thenLabel,
                    elseLabel,
                    statement.Condition.Span));

            StartBlock(thenLabel);
            LowerStatement(
                statement.ThenStatement,
                breakTarget,
                continueTarget);
            bool thenContinues = IsCurrentBlockOpen;
            if (thenContinues)
            {
                Terminate(
                    new IrJumpTerminator(
                        joinLabel,
                        statement.ThenStatement.Span));
            }

            StartBlock(elseLabel);
            LowerStatement(
                statement.ElseClause.Statement,
                breakTarget,
                continueTarget);
            bool elseContinues = IsCurrentBlockOpen;
            if (elseContinues)
            {
                Terminate(
                    new IrJumpTerminator(
                        joinLabel,
                        statement.ElseClause.Statement.Span));
            }

            if (thenContinues || elseContinues)
            {
                StartBlock(joinLabel);
            }
        }

        private void LowerWhile(WhileStatementSyntax statement)
        {
            IrLabel conditionLabel = NewLabel("while.condition");
            IrLabel bodyLabel = NewLabel("while.body");
            IrLabel endLabel = NewLabel("while.end");

            Terminate(
                new IrJumpTerminator(
                    conditionLabel,
                    statement.WhileKeyword.Span));

            StartBlock(conditionLabel);
            IrTemporary condition = RequireValue(
                LowerExpression(statement.Condition),
                statement.Condition);
            Terminate(
                new IrBranchTerminator(
                    condition,
                    bodyLabel,
                    endLabel,
                    statement.Condition.Span));

            StartBlock(bodyLabel);
            LowerStatement(statement.Body, endLabel, conditionLabel);
            if (IsCurrentBlockOpen)
            {
                Terminate(
                    new IrJumpTerminator(
                        conditionLabel,
                        statement.Body.Span));
            }

            StartBlock(endLabel);
        }

        private void LowerFor(ForStatementSyntax statement)
        {
            if (statement.Initializer is not null)
            {
                LowerStatement(
                    statement.Initializer,
                    breakTarget: null,
                    continueTarget: null);
            }

            IrLabel conditionLabel = NewLabel("for.condition");
            IrLabel bodyLabel = NewLabel("for.body");
            IrLabel incrementLabel = NewLabel("for.increment");
            IrLabel endLabel = NewLabel("for.end");
            Terminate(
                new IrJumpTerminator(
                    conditionLabel,
                    statement.ForKeyword.Span));

            StartBlock(conditionLabel);
            if (statement.Condition is null)
            {
                Terminate(
                    new IrJumpTerminator(
                        bodyLabel,
                        statement.ForKeyword.Span));
            }
            else
            {
                IrTemporary condition = RequireValue(
                    LowerExpression(statement.Condition),
                    statement.Condition);
                Terminate(
                    new IrBranchTerminator(
                        condition,
                        bodyLabel,
                        endLabel,
                        statement.Condition.Span));
            }

            StartBlock(bodyLabel);
            LowerStatement(statement.Body, endLabel, incrementLabel);
            if (IsCurrentBlockOpen)
            {
                Terminate(
                    new IrJumpTerminator(
                        incrementLabel,
                        statement.Body.Span));
            }

            StartBlock(incrementLabel);
            if (statement.Increment is not null)
            {
                LowerStatement(
                    statement.Increment,
                    endLabel,
                    incrementLabel);
            }

            if (IsCurrentBlockOpen)
            {
                Terminate(
                    new IrJumpTerminator(
                        conditionLabel,
                        statement.Span));
            }

            StartBlock(endLabel);
        }

        private IrTemporary? LowerExpression(ExpressionSyntax expression)
        {
            return expression switch
            {
                LiteralExpressionSyntax literal =>
                    LowerLiteral(literal),
                NameExpressionSyntax name =>
                    LowerName(name),
                UnaryExpressionSyntax unary =>
                    LowerUnary(unary),
                BinaryExpressionSyntax binary =>
                    LowerBinary(binary),
                ParenthesizedExpressionSyntax parenthesized =>
                    LowerExpression(parenthesized.Expression),
                CallExpressionSyntax call =>
                    LowerCall(call),
                AssignmentExpressionSyntax assignment =>
                    LowerAssignmentExpression(assignment),
                _ => throw new InvalidOperationException(
                    $"expressão `{expression.Kind}` não pode ser abaixada."),
            };
        }

        private IrTemporary LowerLiteral(LiteralExpressionSyntax literal)
        {
            TypeSymbol type = _model.GetType(literal);
            object value = literal.LiteralToken.Kind switch
            {
                TokenKind.TrueKeyword => true,
                TokenKind.FalseKeyword => false,
                TokenKind.StringLiteralToken
                    when literal.LiteralToken.Value is string text => text,
                TokenKind.IntegerLiteralToken
                    when literal.LiteralToken.Value
                        is IntegerLiteralValue integer => integer.Value,
                _ => throw new InvalidOperationException(
                    $"literal `{literal.LiteralToken.Text}` sem valor."),
            };
            return EmitConstant(type, value, literal.Span);
        }

        private IrTemporary LowerName(NameExpressionSyntax expression)
        {
            if (_model.GetSymbol(expression) is not VariableSymbol symbol)
            {
                throw new InvalidOperationException(
                    $"nome `{expression.IdentifierToken.Text}` "
                    + "não representa variável.");
            }

            return EmitLoad(GetVariable(symbol), expression.Span);
        }

        private IrTemporary LowerUnary(UnaryExpressionSyntax expression)
        {
            if (expression.OperatorToken.Kind == TokenKind.MinusToken
                && expression.Operand is LiteralExpressionSyntax literal
                && literal.LiteralToken.Value
                    is IntegerLiteralValue integer)
            {
                return EmitConstant(
                    TypeSymbol.I32,
                    BigInteger.Negate(integer.Value),
                    expression.Span);
            }

            IrTemporary operand = RequireValue(
                LowerExpression(expression.Operand),
                expression.Operand);
            IrTemporary target = NewTemporary(
                _model.GetType(expression));
            IrUnaryOperator operation =
                expression.OperatorToken.Kind switch
                {
                    TokenKind.PlusToken => IrUnaryOperator.Identity,
                    TokenKind.MinusToken => IrUnaryOperator.Negate,
                    TokenKind.BangToken => IrUnaryOperator.LogicalNot,
                    _ => throw new InvalidOperationException(
                        $"operador unário "
                        + $"`{expression.OperatorToken.Text}` inesperado."),
                };
            Emit(
                new IrUnaryInstruction(
                    target,
                    operation,
                    operand,
                    expression.Span));
            return target;
        }

        private IrTemporary LowerBinary(BinaryExpressionSyntax expression)
        {
            if (expression.OperatorToken.Kind
                is TokenKind.AmpersandAmpersandToken
                or TokenKind.PipePipeToken)
            {
                return LowerShortCircuit(expression);
            }

            IrTemporary left = RequireValue(
                LowerExpression(expression.Left),
                expression.Left);
            IrTemporary right = RequireValue(
                LowerExpression(expression.Right),
                expression.Right);
            IrTemporary target = NewTemporary(
                _model.GetType(expression));
            Emit(
                new IrBinaryInstruction(
                    target,
                    GetBinaryOperator(expression.OperatorToken.Kind),
                    left,
                    right,
                    expression.Span));
            return target;
        }

        private IrTemporary LowerShortCircuit(
            BinaryExpressionSyntax expression)
        {
            IrTemporary left = RequireValue(
                LowerExpression(expression.Left),
                expression.Left);
            IrVariable resultSlot = AddSynthetic(TypeSymbol.Bool);
            Emit(
                new IrStoreInstruction(
                    resultSlot,
                    left,
                    expression.Left.Span));

            IrLabel rightLabel = NewLabel("logic.right");
            IrLabel endLabel = NewLabel("logic.end");
            bool isAnd = expression.OperatorToken.Kind
                == TokenKind.AmpersandAmpersandToken;
            Terminate(
                new IrBranchTerminator(
                    left,
                    isAnd ? rightLabel : endLabel,
                    isAnd ? endLabel : rightLabel,
                    expression.OperatorToken.Span));

            StartBlock(rightLabel);
            IrTemporary right = RequireValue(
                LowerExpression(expression.Right),
                expression.Right);
            Emit(
                new IrStoreInstruction(
                    resultSlot,
                    right,
                    expression.Right.Span));
            Terminate(
                new IrJumpTerminator(
                    endLabel,
                    expression.Right.Span));

            StartBlock(endLabel);
            return EmitLoad(resultSlot, expression.Span);
        }

        private IrTemporary? LowerCall(CallExpressionSyntax call)
        {
            if (_model.GetSymbol(call) is not FunctionSymbol symbol)
            {
                throw new InvalidOperationException(
                    "chamada sem função resolvida.");
            }

            IrTemporary[] arguments =
            [
                .. call.Arguments.Select(
                    argument => RequireValue(
                        LowerExpression(argument),
                        argument)),
            ];
            IrFunctionReference reference =
                _getFunctionReference(symbol);
            IrTemporary? target = symbol.ReturnType == TypeSymbol.Void
                ? null
                : NewTemporary(symbol.ReturnType);
            Emit(
                new IrCallInstruction(
                    target,
                    reference,
                    arguments,
                    call.Span));
            return target;
        }

        private IrTemporary LowerAssignmentExpression(
            AssignmentExpressionSyntax expression)
        {
            if (expression.Target is not NameExpressionSyntax name
                || _model.GetSymbol(name) is not VariableSymbol symbol)
            {
                throw new InvalidOperationException(
                    "atribuição em expressão sem variável resolvida.");
            }

            IrVariable variable = GetVariable(symbol);
            IrTemporary value = RequireValue(
                LowerExpression(expression.Expression),
                expression.Expression);
            Emit(
                new IrStoreInstruction(
                    variable,
                    value,
                    expression.Span));
            return value;
        }

        private IrVariable RegisterLocal(LocalVariableSymbol symbol)
        {
            if (_variables.TryGetValue(symbol, out IrVariable? existing))
            {
                return existing;
            }

            var variable = new IrVariable(
                _locals.Count,
                symbol.Name,
                symbol.Type,
                IrVariableKind.Local);
            _locals.Add(variable);
            _variables.Add(symbol, variable);
            return variable;
        }

        private IrVariable AddSynthetic(TypeSymbol type)
        {
            var variable = new IrVariable(
                _locals.Count,
                $"$logic{_nextSynthetic++}",
                type,
                IrVariableKind.Synthetic);
            _locals.Add(variable);
            return variable;
        }

        private IrVariable GetVariable(VariableSymbol symbol)
        {
            if (_variables.TryGetValue(symbol, out IrVariable? variable))
            {
                return variable;
            }

            throw new InvalidOperationException(
                $"variável `{symbol.Name}` não foi registrada na IR.");
        }

        private IrTemporary EmitConstant(
            TypeSymbol type,
            object value,
            TextSpan span)
        {
            IrTemporary target = NewTemporary(type);
            Emit(new IrConstantInstruction(target, value, span));
            return target;
        }

        private IrTemporary EmitLoad(
            IrVariable variable,
            TextSpan span)
        {
            IrTemporary target = NewTemporary(variable.Type);
            Emit(new IrLoadInstruction(target, variable, span));
            return target;
        }

        private IrTemporary NewTemporary(TypeSymbol type) =>
            new(_nextTemporary++, type);

        private IrLabel NewLabel(string prefix) =>
            new($"{prefix}.{_nextLabel++}");

        private void StartBlock(IrLabel label)
        {
            _current = new BasicBlockBuilder(label);
            _blocks.Add(_current);
        }

        private void Emit(IrInstruction instruction)
        {
            if (!IsCurrentBlockOpen)
            {
                throw new InvalidOperationException(
                    $"tentativa de emitir após terminador em "
                    + $"`{_current.Label.Name}`.");
            }

            _current.Instructions.Add(instruction);
        }

        private void Terminate(IrTerminator terminator)
        {
            if (!IsCurrentBlockOpen)
            {
                throw new InvalidOperationException(
                    $"bloco `{_current.Label.Name}` já foi terminado.");
            }

            _current.Terminator = terminator;
        }

        private static IrTemporary RequireValue(
            IrTemporary? value,
            ExpressionSyntax expression) =>
            value ?? throw new InvalidOperationException(
                $"expressão `{expression.Kind}` não produz valor.");

        private static IrBinaryOperator GetCompoundOperator(
            TokenKind kind) =>
            kind switch
            {
                TokenKind.PlusEqualToken => IrBinaryOperator.Add,
                TokenKind.MinusEqualToken => IrBinaryOperator.Subtract,
                TokenKind.StarEqualToken => IrBinaryOperator.Multiply,
                TokenKind.SlashEqualToken => IrBinaryOperator.Divide,
                TokenKind.PercentEqualToken => IrBinaryOperator.Remainder,
                _ => throw new InvalidOperationException(
                    $"atribuição composta `{kind}` inesperada."),
            };

        private static IrBinaryOperator GetBinaryOperator(
            TokenKind kind) =>
            kind switch
            {
                TokenKind.PlusToken => IrBinaryOperator.Add,
                TokenKind.MinusToken => IrBinaryOperator.Subtract,
                TokenKind.StarToken => IrBinaryOperator.Multiply,
                TokenKind.SlashToken => IrBinaryOperator.Divide,
                TokenKind.PercentToken => IrBinaryOperator.Remainder,
                TokenKind.EqualEqualToken => IrBinaryOperator.Equal,
                TokenKind.BangEqualToken => IrBinaryOperator.NotEqual,
                TokenKind.LessToken => IrBinaryOperator.Less,
                TokenKind.LessEqualToken => IrBinaryOperator.LessOrEqual,
                TokenKind.GreaterToken => IrBinaryOperator.Greater,
                TokenKind.GreaterEqualToken =>
                    IrBinaryOperator.GreaterOrEqual,
                _ => throw new InvalidOperationException(
                    $"operador binário `{kind}` inesperado."),
            };

        private sealed class BasicBlockBuilder
        {
            public BasicBlockBuilder(IrLabel label)
            {
                Label = label;
            }

            public IrLabel Label { get; }

            public List<IrInstruction> Instructions { get; } = [];

            public IrTerminator? Terminator { get; set; }

            public IrBasicBlock Build() =>
                new(
                    Label,
                    Instructions.ToArray(),
                    Terminator ?? throw new InvalidOperationException(
                        $"bloco `{Label.Name}` não possui terminador."));
        }
    }
}
