using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Parsing;
using CLarp.Compiler.Syntax;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Semantics;

public sealed class SemanticAnalyzer
{
    private static readonly IReadOnlyDictionary<string, FunctionSymbol>
        StdIoFunctions = CreateStdIoFunctions();

    private readonly ParseResult _parseResult;
    private readonly SourceText _source;
    private readonly SemanticModel _model = new();
    private readonly List<SourceDiagnostic> _diagnostics = [];
    private readonly Dictionary<string, ModuleSymbol> _modules =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, FunctionSymbol> _functions =
        new(StringComparer.Ordinal);
    private readonly Dictionary<MemberSyntax, FunctionSymbol>
        _memberFunctions = new(ReferenceEqualityComparer.Instance);

    private SemanticAnalyzer(ParseResult parseResult)
    {
        _parseResult =
            parseResult ?? throw new ArgumentNullException(nameof(parseResult));
        _source = parseResult.Source;
    }

    public static SemanticAnalysisResult Analyze(SourceText source) =>
        Analyze(Parser.Parse(source));

    public static SemanticAnalysisResult Analyze(ParseResult parseResult)
    {
        if (!parseResult.Success)
        {
            return new SemanticAnalysisResult(
                parseResult.Source,
                parseResult,
                new SemanticModel(),
                []);
        }

        return new SemanticAnalyzer(parseResult).Run();
    }

    private SemanticAnalysisResult Run()
    {
        RegisterModules();
        RegisterFunctions();

        foreach (MemberSyntax member in _parseResult.Root.Members)
        {
            AnalyzeFunction(member, _memberFunctions[member]);
        }

        return new SemanticAnalysisResult(
            _source,
            _parseResult,
            _model,
            _diagnostics.ToArray());
    }

    private void RegisterModules()
    {
        foreach (UseDeclarationSyntax declaration in _parseResult.Root.Uses)
        {
            string qualifiedName = string.Join(
                ".",
                declaration.Name.Parts.Select(part => part.Text));
            if (qualifiedName != "std.io")
            {
                Report(
                    "R2004",
                    $"módulo `{qualifiedName}` não é conhecido.",
                    declaration.Name.Span);
                continue;
            }

            var module = new ModuleSymbol(
                declaration.Alias.Text,
                qualifiedName,
                declaration);
            if (!_modules.TryAdd(module.Name, module))
            {
                Report(
                    "R2004",
                    $"alias de módulo `{module.Name}` já foi declarado.",
                    declaration.Alias.Span);
                continue;
            }

            _model.AddModule(module);
            _model.BindSymbol(declaration, module);
            _model.BindSymbol(declaration.Alias, module);
        }
    }

    private void RegisterFunctions()
    {
        int entryCount = 0;

        foreach (MemberSyntax member in _parseResult.Root.Members)
        {
            FunctionSymbol function;
            SyntaxToken identifier;

            if (member is MainDeclarationSyntax main)
            {
                entryCount++;
                identifier = main.Identifier;
                if (identifier.Text != "main")
                {
                    Report(
                        "R2005",
                        "a entrada hospedada precisa se chamar `main`.",
                        main.Span);
                }

                function = new FunctionSymbol(
                    identifier.Text,
                    TypeSymbol.I32,
                    [],
                    main);

                if (entryCount > 1)
                {
                    Report(
                        "R2003",
                        "somente uma entrada `bi0 main()` é permitida.",
                        main.Span);
                }
            }
            else
            {
                var declaration = (FunctionDeclarationSyntax)member;
                identifier = declaration.Identifier;
                var parameters = new List<ParameterSymbol>();
                var parameterNames = new HashSet<string>(
                    StringComparer.Ordinal);

                foreach (ParameterSyntax parameter in declaration.Parameters)
                {
                    TypeSymbol parameterType =
                        GetTypeFromToken(parameter.TypeToken);
                    if (parameterType == TypeSymbol.Void)
                    {
                        Report(
                            "T3007",
                            "parâmetro não pode possuir tipo `void`.",
                            parameter.TypeToken.Span);
                    }

                    var parameterSymbol = new ParameterSymbol(
                        parameter.Identifier.Text,
                        parameterType,
                        parameter);
                    parameters.Add(parameterSymbol);
                    _model.BindSymbol(parameter, parameterSymbol);
                    _model.BindSymbol(
                        parameter.Identifier,
                        parameterSymbol);

                    if (!parameterNames.Add(parameterSymbol.Name))
                    {
                        Report(
                            "R2001",
                            $"parâmetro `{parameterSymbol.Name}` duplicado.",
                            parameter.Identifier.Span);
                    }
                }

                function = new FunctionSymbol(
                    identifier.Text,
                    GetTypeFromToken(declaration.ReturnType),
                    parameters.ToArray(),
                    declaration);
            }

            _memberFunctions.Add(member, function);
            _model.AddFunction(function);
            _model.BindSymbol(member, function);
            _model.BindSymbol(identifier, function);

            if (!_functions.TryAdd(function.Name, function))
            {
                Report(
                    "R2003",
                    $"função `{function.Name}` já foi declarada.",
                    identifier.Span);
            }
        }

        if (entryCount == 0)
        {
            Report(
                "R2005",
                "o arquivo precisa declarar uma entrada `bi0 main()`.",
                _parseResult.Root.Namespace.Span);
        }
    }

    private void AnalyzeFunction(
        MemberSyntax member,
        FunctionSymbol function)
    {
        var parameterScope = new BoundScope(parent: null);
        var initialized = NewState();

        foreach (ParameterSymbol parameter in function.Parameters)
        {
            if (!parameterScope.TryDeclare(parameter))
            {
                if (parameter.Declaration is ParameterSyntax declaration)
                {
                    Report(
                        "R2001",
                        $"parâmetro `{parameter.Name}` duplicado.",
                        declaration.Identifier.Span);
                }

                continue;
            }

            initialized.Add(parameter);
        }

        BlockStatementSyntax body = member switch
        {
            MainDeclarationSyntax main => main.Body,
            FunctionDeclarationSyntax declaration => declaration.Body,
            _ => throw new InvalidOperationException(
                $"membro sem corpo: {member.Kind}"),
        };

        FlowResult flow = AnalyzeBlock(
            body,
            parameterScope,
            initialized,
            function,
            loopDepth: 0);
        if (function.ReturnType != TypeSymbol.Void
            && !flow.AlwaysReturns)
        {
            Report(
                "V4004",
                $"função `{function.Name}` pode terminar sem "
                + $"retornar `{function.ReturnType}`.",
                member.Span);
        }
    }

    private FlowResult AnalyzeBlock(
        BlockStatementSyntax block,
        BoundScope parentScope,
        HashSet<VariableSymbol> initialized,
        FunctionSymbol function,
        int loopDepth)
    {
        var scope = new BoundScope(parentScope);
        bool alwaysReturns = false;

        foreach (StatementSyntax statement in block.Statements)
        {
            FlowResult flow = AnalyzeStatement(
                statement,
                scope,
                initialized,
                function,
                loopDepth);
            if (flow.AlwaysReturns)
            {
                alwaysReturns = true;
            }
        }

        return new FlowResult(alwaysReturns);
    }

    private FlowResult AnalyzeStatement(
        StatementSyntax statement,
        BoundScope scope,
        HashSet<VariableSymbol> initialized,
        FunctionSymbol function,
        int loopDepth)
    {
        switch (statement)
        {
            case BlockStatementSyntax block:
                return AnalyzeBlock(
                    block,
                    scope,
                    initialized,
                    function,
                    loopDepth);

            case VariableDeclarationStatementSyntax variable:
                AnalyzeVariableDeclaration(variable, scope, initialized);
                return FlowResult.Continues;

            case AssignmentStatementSyntax assignment:
                AnalyzeAssignment(assignment, scope, initialized);
                return FlowResult.Continues;

            case ExpressionStatementSyntax expression:
                BindExpression(expression.Expression, scope, initialized);
                return FlowResult.Continues;

            case IfStatementSyntax ifStatement:
                return AnalyzeIf(
                    ifStatement,
                    scope,
                    initialized,
                    function,
                    loopDepth);

            case WhileStatementSyntax whileStatement:
                AnalyzeCondition(
                    whileStatement.Condition,
                    scope,
                    initialized);
                AnalyzeStatement(
                    whileStatement.Body,
                    scope,
                    CloneState(initialized),
                    function,
                    loopDepth + 1);
                return FlowResult.Continues;

            case ForStatementSyntax forStatement:
                AnalyzeFor(
                    forStatement,
                    scope,
                    initialized,
                    function,
                    loopDepth);
                return FlowResult.Continues;

            case BreakStatementSyntax breakStatement:
                if (loopDepth == 0)
                {
                    Report(
                        "V4002",
                        "`break` somente é válido dentro de um laço.",
                        breakStatement.BreakKeyword.Span);
                }

                return FlowResult.Continues;

            case ContinueStatementSyntax continueStatement:
                if (loopDepth == 0)
                {
                    Report(
                        "V4003",
                        "`continue` somente é válido dentro de um laço.",
                        continueStatement.ContinueKeyword.Span);
                }

                return FlowResult.Continues;

            case FinishStatementSyntax finish:
                AnalyzeFinish(finish, scope, initialized, function);
                return FlowResult.Returns;

            default:
                return FlowResult.Continues;
        }
    }

    private void AnalyzeVariableDeclaration(
        VariableDeclarationStatementSyntax declaration,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        TypeSymbol type = GetTypeFromToken(declaration.TypeToken);
        var variable = new LocalVariableSymbol(
            declaration.Identifier.Text,
            type,
            declaration);
        bool declared = scope.TryDeclare(variable);
        _model.BindSymbol(declaration, variable);
        _model.BindSymbol(declaration.Identifier, variable);

        if (!declared)
        {
            Report(
                "R2001",
                $"variável `{variable.Name}` já foi declarada neste escopo.",
                declaration.Span);
        }

        if (type == TypeSymbol.Void)
        {
            Report(
                "T3007",
                "variável local não pode possuir tipo `void`.",
                declaration.Span);
        }

        if (declaration.Initializer is null)
        {
            return;
        }

        TypeSymbol initializerType = BindExpression(
            declaration.Initializer,
            scope,
            initialized);
        if (!type.IsError
            && !initializerType.IsError
            && type != TypeSymbol.Void
            && type != initializerType)
        {
            Report(
                "T3001",
                $"não é possível inicializar `{type}` com "
                + $"`{initializerType}`.",
                declaration.Initializer.Span);
        }

        if (declared)
        {
            initialized.Add(variable);
        }
    }

    private void AnalyzeAssignment(
        AssignmentStatementSyntax assignment,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        VariableSymbol? variable = scope.Lookup(assignment.Identifier.Text);
        if (variable is null)
        {
            Report(
                "R2002",
                $"nome `{assignment.Identifier.Text}` não foi encontrado.",
                assignment.Identifier.Span);
        }
        else
        {
            _model.BindSymbol(assignment.Identifier, variable);
            _model.BindSymbol(assignment, variable);
            if (assignment.OperatorToken.Kind != TokenKind.EqualToken
                && !initialized.Contains(variable))
            {
                Report(
                    "V4001",
                    $"variável `{variable.Name}` é lida antes de ser "
                    + "inicializada.",
                    assignment.Identifier.Span);
            }
        }

        TypeSymbol expressionType = BindExpression(
            assignment.Expression,
            scope,
            initialized);
        if (variable is null || expressionType.IsError)
        {
            return;
        }

        if (assignment.OperatorToken.Kind == TokenKind.EqualToken)
        {
            if (variable.Type != expressionType)
            {
                Report(
                    "T3001",
                    $"não é possível atribuir `{expressionType}` a "
                    + $"`{variable.Type}`.",
                    assignment.Expression.Span);
            }
        }
        else if (!variable.Type.IsNumeric
                 || expressionType != variable.Type)
        {
            Report(
                "T3005",
                $"operador `{assignment.OperatorToken.Text}` exige "
                + "operandos numéricos do mesmo tipo.",
                assignment.Span);
        }

        initialized.Add(variable);
    }

    private FlowResult AnalyzeIf(
        IfStatementSyntax statement,
        BoundScope scope,
        HashSet<VariableSymbol> initialized,
        FunctionSymbol function,
        int loopDepth)
    {
        AnalyzeCondition(statement.Condition, scope, initialized);
        HashSet<VariableSymbol> thenState = CloneState(initialized);
        FlowResult thenFlow = AnalyzeStatement(
            statement.ThenStatement,
            scope,
            thenState,
            function,
            loopDepth);
        HashSet<VariableSymbol> elseState = CloneState(initialized);
        FlowResult elseFlow = FlowResult.Continues;

        if (statement.ElseClause is not null)
        {
            elseFlow = AnalyzeStatement(
                statement.ElseClause.Statement,
                scope,
                elseState,
                function,
                loopDepth);
        }

        if (thenFlow.AlwaysReturns && !elseFlow.AlwaysReturns)
        {
            ReplaceState(initialized, elseState);
        }
        else if (elseFlow.AlwaysReturns && !thenFlow.AlwaysReturns)
        {
            ReplaceState(initialized, thenState);
        }
        else
        {
            ReplaceWithIntersection(initialized, thenState, elseState);
        }

        return new FlowResult(
            statement.ElseClause is not null
            && thenFlow.AlwaysReturns
            && elseFlow.AlwaysReturns);
    }

    private void AnalyzeFor(
        ForStatementSyntax statement,
        BoundScope parentScope,
        HashSet<VariableSymbol> initialized,
        FunctionSymbol function,
        int loopDepth)
    {
        var scope = new BoundScope(parentScope);
        if (statement.Initializer is not null)
        {
            AnalyzeStatement(
                statement.Initializer,
                scope,
                initialized,
                function,
                loopDepth);
        }

        if (statement.Condition is not null)
        {
            AnalyzeCondition(statement.Condition, scope, initialized);
        }

        HashSet<VariableSymbol> afterInitializer = CloneState(initialized);
        HashSet<VariableSymbol> loopState = CloneState(initialized);
        AnalyzeStatement(
            statement.Body,
            scope,
            loopState,
            function,
            loopDepth + 1);

        if (statement.Increment is not null)
        {
            AnalyzeStatement(
                statement.Increment,
                scope,
                loopState,
                function,
                loopDepth + 1);
        }

        ReplaceState(initialized, afterInitializer);
    }

    private void AnalyzeCondition(
        ExpressionSyntax condition,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        TypeSymbol type = BindExpression(condition, scope, initialized);
        if (!type.IsError && type != TypeSymbol.Bool)
        {
            Report(
                "T3002",
                $"condição precisa ser `bool`, não `{type}`.",
                condition.Span);
        }
    }

    private void AnalyzeFinish(
        FinishStatementSyntax statement,
        BoundScope scope,
        HashSet<VariableSymbol> initialized,
        FunctionSymbol function)
    {
        if (statement.Expression is null)
        {
            if (function.ReturnType != TypeSymbol.Void)
            {
                Report(
                    "T3003",
                    $"função `{function.Name}` precisa retornar "
                    + $"`{function.ReturnType}`.",
                    statement.Span);
            }

            return;
        }

        TypeSymbol expressionType = BindExpression(
            statement.Expression,
            scope,
            initialized);
        if (function.ReturnType == TypeSymbol.Void)
        {
            Report(
                "T3003",
                $"função `void` não pode retornar `{expressionType}`.",
                statement.Span);
        }
        else if (!expressionType.IsError
                 && expressionType != function.ReturnType)
        {
            Report(
                "T3003",
                $"função `{function.Name}` retorna `{function.ReturnType}`, "
                + $"mas recebeu `{expressionType}`.",
                statement.Span);
        }
    }

    private TypeSymbol BindExpression(
        ExpressionSyntax expression,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        TypeSymbol type = expression switch
        {
            LiteralExpressionSyntax literal =>
                BindLiteral(literal),
            NameExpressionSyntax name =>
                BindName(name, scope, initialized),
            UnaryExpressionSyntax unary =>
                BindUnary(unary, scope, initialized),
            BinaryExpressionSyntax binary =>
                BindBinary(binary, scope, initialized),
            ParenthesizedExpressionSyntax parenthesized =>
                BindExpression(
                    parenthesized.Expression,
                    scope,
                    initialized),
            CallExpressionSyntax call =>
                BindCall(call, scope, initialized),
            MemberAccessExpressionSyntax member =>
                BindStandaloneMember(member),
            AssignmentExpressionSyntax assignment =>
                BindExpression(
                    assignment.Expression,
                    scope,
                    initialized),
            _ => TypeSymbol.Error,
        };

        _model.SetType(expression, type);
        return type;
    }

    private TypeSymbol BindLiteral(LiteralExpressionSyntax literal)
    {
        switch (literal.LiteralToken.Kind)
        {
            case TokenKind.TrueKeyword:
            case TokenKind.FalseKeyword:
                return TypeSymbol.Bool;
            case TokenKind.StringLiteralToken:
                return TypeSymbol.Str;
            case TokenKind.IntegerLiteralToken:
            {
                if (literal.LiteralToken.Value
                    is not IntegerLiteralValue integer)
                {
                    return TypeSymbol.Error;
                }

                TypeSymbol type = integer.Suffix == NumericSuffix.U32
                    ? TypeSymbol.U32
                    : TypeSymbol.I32;
                bool outOfRange = type == TypeSymbol.U32
                    ? integer.Value > uint.MaxValue
                    : integer.Value > int.MaxValue;
                if (outOfRange)
                {
                    Report(
                        "T3006",
                        $"literal `{literal.LiteralToken.Text}` não cabe "
                        + $"em `{type}`.",
                        literal.LiteralToken.Span);
                }

                return type;
            }
            default:
                return TypeSymbol.Error;
        }
    }

    private TypeSymbol BindName(
        NameExpressionSyntax expression,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        VariableSymbol? variable =
            scope.Lookup(expression.IdentifierToken.Text);
        if (variable is not null)
        {
            _model.BindSymbol(expression, variable);
            _model.BindSymbol(expression.IdentifierToken, variable);
            if (!initialized.Contains(variable))
            {
                Report(
                    "V4001",
                    $"variável `{variable.Name}` é lida antes de ser "
                    + "inicializada.",
                    expression.IdentifierToken.Span);
            }

            return variable.Type;
        }

        if (_functions.TryGetValue(
                expression.IdentifierToken.Text,
                out FunctionSymbol? function))
        {
            _model.BindSymbol(expression, function);
            Report(
                "T3005",
                $"função `{function.Name}` precisa ser chamada com `()`.",
                expression.Span);
            return TypeSymbol.Error;
        }

        Report(
            "R2002",
            $"nome `{expression.IdentifierToken.Text}` não foi encontrado.",
            expression.IdentifierToken.Span);
        return TypeSymbol.Error;
    }

    private TypeSymbol BindUnary(
        UnaryExpressionSyntax expression,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        if (expression.OperatorToken.Kind == TokenKind.MinusToken
            && expression.Operand is LiteralExpressionSyntax literal
            && literal.LiteralToken.Value is IntegerLiteralValue integer
            && integer.Suffix != NumericSuffix.U32)
        {
            _model.SetType(literal, TypeSymbol.I32);
            if (integer.Value > 2147483648L)
            {
                Report(
                    "T3006",
                    $"literal negativo `-{literal.LiteralToken.Text}` "
                    + "não cabe em `i32`.",
                    expression.Span);
            }

            return TypeSymbol.I32;
        }

        TypeSymbol operand = BindExpression(
            expression.Operand,
            scope,
            initialized);
        if (operand.IsError)
        {
            return TypeSymbol.Error;
        }

        bool valid = expression.OperatorToken.Kind switch
        {
            TokenKind.BangToken => operand == TypeSymbol.Bool,
            TokenKind.PlusToken => operand.IsNumeric,
            TokenKind.MinusToken => operand == TypeSymbol.I32,
            _ => false,
        };
        if (!valid)
        {
            Report(
                "T3005",
                $"operador `{expression.OperatorToken.Text}` não aceita "
                + $"`{operand}`.",
                expression.Span);
            return TypeSymbol.Error;
        }

        return operand;
    }

    private TypeSymbol BindBinary(
        BinaryExpressionSyntax expression,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        TypeSymbol left = BindExpression(
            expression.Left,
            scope,
            initialized);
        TypeSymbol right = BindExpression(
            expression.Right,
            scope,
            initialized);
        if (left.IsError || right.IsError)
        {
            return TypeSymbol.Error;
        }

        TokenKind operation = expression.OperatorToken.Kind;
        if (operation is TokenKind.PlusToken
            or TokenKind.MinusToken
            or TokenKind.StarToken
            or TokenKind.SlashToken
            or TokenKind.PercentToken)
        {
            if (left.IsNumeric && left == right)
            {
                return left;
            }
        }
        else if (operation is TokenKind.LessToken
                 or TokenKind.LessEqualToken
                 or TokenKind.GreaterToken
                 or TokenKind.GreaterEqualToken)
        {
            if (left.IsNumeric && left == right)
            {
                return TypeSymbol.Bool;
            }
        }
        else if (operation is TokenKind.EqualEqualToken
                 or TokenKind.BangEqualToken)
        {
            if (left == right && left != TypeSymbol.Void)
            {
                return TypeSymbol.Bool;
            }
        }
        else if (operation is TokenKind.AmpersandAmpersandToken
                 or TokenKind.PipePipeToken)
        {
            if (left == TypeSymbol.Bool && right == TypeSymbol.Bool)
            {
                return TypeSymbol.Bool;
            }
        }

        Report(
            "T3005",
            $"operador `{expression.OperatorToken.Text}` não aceita "
            + $"`{left}` e `{right}`.",
            expression.Span);
        return TypeSymbol.Error;
    }

    private TypeSymbol BindCall(
        CallExpressionSyntax call,
        BoundScope scope,
        HashSet<VariableSymbol> initialized)
    {
        FunctionSymbol? function = ResolveCallee(call.Callee);
        TypeSymbol[] argumentTypes =
        [
            .. call.Arguments.Select(
                argument => BindExpression(argument, scope, initialized)),
        ];
        if (function is null)
        {
            return TypeSymbol.Error;
        }

        _model.BindSymbol(call, function);
        _model.BindSymbol(call.Callee, function);
        if (call.Arguments.Count != function.Parameters.Count)
        {
            Report(
                "T3004",
                $"função `{function.Name}` espera "
                + $"{function.Parameters.Count} argumento(s), mas recebeu "
                + $"{call.Arguments.Count}.",
                call.Span);
        }

        int comparableCount = Math.Min(
            argumentTypes.Length,
            function.Parameters.Count);
        for (int index = 0; index < comparableCount; index++)
        {
            TypeSymbol actual = argumentTypes[index];
            TypeSymbol expected = function.Parameters[index].Type;
            if (!actual.IsError && actual != expected)
            {
                Report(
                    "T3008",
                    $"argumento {index + 1} de `{function.Name}` precisa "
                    + $"ser `{expected}`, não `{actual}`.",
                    call.Arguments[index].Span);
            }
        }

        return function.ReturnType;
    }

    private FunctionSymbol? ResolveCallee(ExpressionSyntax callee)
    {
        if (callee is NameExpressionSyntax name)
        {
            if (_functions.TryGetValue(
                    name.IdentifierToken.Text,
                    out FunctionSymbol? function))
            {
                _model.BindSymbol(name, function);
                _model.BindSymbol(name.IdentifierToken, function);
                _model.SetType(name, TypeSymbol.Error);
                return function;
            }

            Report(
                "R2002",
                $"função `{name.IdentifierToken.Text}` não foi encontrada.",
                name.Span);
            _model.SetType(name, TypeSymbol.Error);
            return null;
        }

        if (callee is MemberAccessExpressionSyntax member
            && member.Receiver is NameExpressionSyntax receiver)
        {
            if (!_modules.TryGetValue(
                    receiver.IdentifierToken.Text,
                    out ModuleSymbol? module))
            {
                Report(
                    "R2002",
                    $"alias de módulo `{receiver.IdentifierToken.Text}` "
                    + "não foi encontrado.",
                    receiver.Span);
                _model.SetType(receiver, TypeSymbol.Error);
                _model.SetType(member, TypeSymbol.Error);
                return null;
            }

            _model.BindSymbol(receiver, module);
            _model.BindSymbol(receiver.IdentifierToken, module);
            _model.SetType(receiver, TypeSymbol.Error);
            if (!StdIoFunctions.TryGetValue(
                    member.Name.Text,
                    out FunctionSymbol? function))
            {
                Report(
                    "R2004",
                    $"módulo `{module.QualifiedName}` não possui "
                    + $"`{member.Name.Text}`.",
                    member.Name.Span);
                _model.SetType(member, TypeSymbol.Error);
                return null;
            }

            _model.BindSymbol(member, function);
            _model.BindSymbol(member.Name, function);
            _model.SetType(member, TypeSymbol.Error);
            return function;
        }

        Report(
            "T3005",
            "expressão não pode ser chamada como função.",
            callee.Span);
        return null;
    }

    private TypeSymbol BindStandaloneMember(
        MemberAccessExpressionSyntax member)
    {
        FunctionSymbol? function = ResolveCallee(member);
        if (function is not null)
        {
            Report(
                "T3005",
                $"função `{function.Name}` precisa ser chamada com `()`.",
                member.Span);
        }

        return TypeSymbol.Error;
    }

    private TypeSymbol GetTypeFromToken(SyntaxToken token) =>
        token.Kind switch
        {
            TokenKind.I32Keyword => TypeSymbol.I32,
            TokenKind.U32Keyword => TypeSymbol.U32,
            TokenKind.BoolKeyword => TypeSymbol.Bool,
            TokenKind.StrKeyword => TypeSymbol.Str,
            TokenKind.VoidKeyword => TypeSymbol.Void,
            _ => TypeSymbol.Error,
        };

    private void Report(string code, string message, TextSpan span)
    {
        if (_diagnostics.Any(
                diagnostic =>
                    diagnostic.Code == code
                    && diagnostic.Span.Start == span.Start))
        {
            return;
        }

        _diagnostics.Add(
            new SourceDiagnostic(code, message, _source, span));
    }

    private static HashSet<VariableSymbol> NewState() =>
        new(ReferenceEqualityComparer.Instance);

    private static HashSet<VariableSymbol> CloneState(
        HashSet<VariableSymbol> state) =>
        new(state, ReferenceEqualityComparer.Instance);

    private static void ReplaceWithIntersection(
        HashSet<VariableSymbol> target,
        HashSet<VariableSymbol> first,
        HashSet<VariableSymbol> second)
    {
        HashSet<VariableSymbol> merged = CloneState(first);
        merged.IntersectWith(second);
        ReplaceState(target, merged);
    }

    private static void ReplaceState(
        HashSet<VariableSymbol> target,
        HashSet<VariableSymbol> source)
    {
        target.Clear();
        target.UnionWith(source);
    }

    private static IReadOnlyDictionary<string, FunctionSymbol>
        CreateStdIoFunctions()
    {
        static FunctionSymbol CreateWriter(
            string name,
            TypeSymbol parameterType) =>
            new(
                name,
                TypeSymbol.Void,
                [new ParameterSymbol("value", parameterType, null)],
                declaration: null,
                isBuiltin: true);

        static FunctionSymbol CreateReader(
            string name,
            TypeSymbol returnType) =>
            new(
                name,
                returnType,
                [],
                declaration: null,
                isBuiltin: true);

        return new Dictionary<string, FunctionSymbol>(
            StringComparer.Ordinal)
        {
            ["write_line"] = CreateWriter("write_line", TypeSymbol.Str),
            ["write_i32"] = CreateWriter("write_i32", TypeSymbol.I32),
            ["write_bool"] = CreateWriter("write_bool", TypeSymbol.Bool),
            ["write_error"] = CreateWriter("write_error", TypeSymbol.Str),
            ["read_line"] = CreateReader("read_line", TypeSymbol.Str),
            ["read_i32"] = CreateReader("read_i32", TypeSymbol.I32),
            ["read_bool"] = CreateReader("read_bool", TypeSymbol.Bool),
        };
    }
}
