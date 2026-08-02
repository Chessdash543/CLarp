using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Lexing;
using CLarp.Compiler.Syntax;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Parsing;

public sealed class Parser
{
    private readonly SourceText _source;
    private readonly LexResult _lexResult;
    private readonly SyntaxToken[] _tokens;
    private readonly List<SourceDiagnostic> _diagnostics = [];
    private int _position;

    private Parser(LexResult lexResult)
    {
        _lexResult =
            lexResult ?? throw new ArgumentNullException(nameof(lexResult));
        _source = lexResult.Source;
        _tokens =
        [
            .. lexResult.Tokens.Where(
                token => token.Kind != TokenKind.BadToken),
        ];
    }

    public static ParseResult Parse(SourceText source) =>
        Parse(Lexer.Lex(source));

    public static ParseResult Parse(LexResult lexResult) =>
        new Parser(lexResult).Run();

    private SyntaxToken Current => Peek(0);

    private SyntaxToken Previous =>
        _tokens[Math.Max(0, Math.Min(_position - 1, _tokens.Length - 1))];

    private ParseResult Run()
    {
        CompilationUnitSyntax root = ParseCompilationUnit();
        return new ParseResult(
            _source,
            _lexResult,
            root,
            _diagnostics.ToArray());
    }

    private CompilationUnitSyntax ParseCompilationUnit()
    {
        NamespaceDeclarationSyntax namespaceDeclaration =
            ParseNamespaceDeclaration();
        var uses = new List<UseDeclarationSyntax>();
        var members = new List<MemberSyntax>();

        while (Current.Kind == TokenKind.UseKeyword)
        {
            uses.Add(ParseUseDeclaration());
        }

        while (Current.Kind != TokenKind.EndOfFileToken)
        {
            int start = _position;
            switch (Current.Kind)
            {
                case TokenKind.Bi0Keyword:
                    members.Add(ParseMainDeclaration());
                    break;
                case TokenKind.FnKeyword:
                    members.Add(ParseFunctionDeclaration());
                    break;
                case TokenKind.UseKeyword:
                    Report(
                        "P1003",
                        "declarações `use` precisam aparecer antes das "
                        + "funções.",
                        Current.Span);
                    uses.Add(ParseUseDeclaration());
                    break;
                default:
                    ReportUnexpected(
                        Current,
                        "esperava uma declaração `fn` ou `bi0 main`");
                    NextToken();
                    break;
            }

            EnsureProgress(start);
        }

        SyntaxToken endOfFile = MatchToken(
            TokenKind.EndOfFileToken,
            "esperava o fim do arquivo");
        return new CompilationUnitSyntax(
            namespaceDeclaration,
            uses.ToArray(),
            members.ToArray(),
            endOfFile);
    }

    private NamespaceDeclarationSyntax ParseNamespaceDeclaration()
    {
        if (Current.Kind != TokenKind.NamespaceKeyword)
        {
            Report(
                "P1001",
                "todo arquivo C Larp precisa começar com `namespace`.",
                Current.Span);
            int position = Current.Span.Start;
            return new NamespaceDeclarationSyntax(
                MissingToken(TokenKind.NamespaceKeyword, position),
                new QualifiedNameSyntax(
                    [MissingToken(TokenKind.IdentifierToken, position)],
                    []),
                MissingToken(TokenKind.SemicolonToken, position));
        }

        SyntaxToken keyword = NextToken();
        QualifiedNameSyntax name = ParseQualifiedName();
        SyntaxToken semicolon;
        if (Current.Kind == TokenKind.SemicolonToken)
        {
            semicolon = NextToken();
        }
        else
        {
            ISyntaxElement[] nameChildren = [.. name.GetChildren()];
            TextSpan location = nameChildren.Length > 0
                ? nameChildren[^1].Span
                : keyword.Span;
            Report(
                "P1002",
                "a declaração `namespace` precisa terminar com `;`.",
                location);
            semicolon = MissingToken(
                TokenKind.SemicolonToken,
                Current.Span.Start);
        }

        return new NamespaceDeclarationSyntax(keyword, name, semicolon);
    }

    private QualifiedNameSyntax ParseQualifiedName()
    {
        var parts = new List<SyntaxToken>();
        var dots = new List<SyntaxToken>();
        parts.Add(
            MatchToken(
                TokenKind.IdentifierToken,
                "esperava um identificador no nome qualificado"));

        while (Current.Kind == TokenKind.DotToken)
        {
            dots.Add(NextToken());
            parts.Add(
                MatchToken(
                    TokenKind.IdentifierToken,
                    "esperava um identificador após `.`"));
        }

        return new QualifiedNameSyntax(parts.ToArray(), dots.ToArray());
    }

    private UseDeclarationSyntax ParseUseDeclaration()
    {
        SyntaxToken use = MatchToken(
            TokenKind.UseKeyword,
            "esperava `use`");
        SyntaxToken less = MatchToken(
            TokenKind.LessToken,
            "esperava `<` após `use`");
        QualifiedNameSyntax name = ParseQualifiedName();
        SyntaxToken greater = MatchToken(
            TokenKind.GreaterToken,
            "esperava `>` após o nome do módulo");
        SyntaxToken asKeyword = MatchToken(
            TokenKind.AsKeyword,
            "esperava `as` no alias do módulo");
        SyntaxToken alias = MatchToken(
            TokenKind.IdentifierToken,
            "esperava o alias do módulo");
        SyntaxToken semicolon = MatchSemicolon();
        return new UseDeclarationSyntax(
            use,
            less,
            name,
            greater,
            asKeyword,
            alias,
            semicolon);
    }

    private MainDeclarationSyntax ParseMainDeclaration()
    {
        SyntaxToken bi0 = NextToken();
        SyntaxToken identifier = MatchToken(
            TokenKind.IdentifierToken,
            "esperava o nome `main`");
        SyntaxToken open = MatchToken(
            TokenKind.OpenParenthesisToken,
            "esperava `(` após o nome da entrada");
        SyntaxToken close = MatchToken(
            TokenKind.CloseParenthesisToken,
            "a entrada `main` não recebe parâmetros");
        BlockStatementSyntax body = ParseBlockStatement();
        return new MainDeclarationSyntax(
            bi0,
            identifier,
            open,
            close,
            body);
    }

    private FunctionDeclarationSyntax ParseFunctionDeclaration()
    {
        SyntaxToken fn = NextToken();
        SyntaxToken returnType = MatchTypeToken(
            "esperava o tipo de retorno da função");
        SyntaxToken identifier = MatchToken(
            TokenKind.IdentifierToken,
            "esperava o nome da função");
        SyntaxToken open = MatchToken(
            TokenKind.OpenParenthesisToken,
            "esperava `(` após o nome da função");
        var parameters = new List<ParameterSyntax>();
        var commas = new List<SyntaxToken>();

        while (Current.Kind is not TokenKind.CloseParenthesisToken
               and not TokenKind.EndOfFileToken)
        {
            int start = _position;
            parameters.Add(ParseParameter());
            if (Current.Kind != TokenKind.CommaToken)
            {
                break;
            }

            commas.Add(NextToken());
            EnsureProgress(start);
        }

        SyntaxToken close = MatchToken(
            TokenKind.CloseParenthesisToken,
            "esperava `)` após os parâmetros");
        BlockStatementSyntax body = ParseBlockStatement();
        return new FunctionDeclarationSyntax(
            fn,
            returnType,
            identifier,
            open,
            parameters.ToArray(),
            commas.ToArray(),
            close,
            body);
    }

    private ParameterSyntax ParseParameter()
    {
        SyntaxToken get = MatchToken(
            TokenKind.GetKeyword,
            "parâmetro precisa começar com `get`");
        SyntaxToken type = MatchTypeToken(
            "esperava o tipo do parâmetro");
        SyntaxToken asKeyword = MatchToken(
            TokenKind.AsKeyword,
            "esperava `as` no parâmetro");
        SyntaxToken identifier = MatchToken(
            TokenKind.IdentifierToken,
            "esperava o nome do parâmetro");
        return new ParameterSyntax(get, type, asKeyword, identifier);
    }

    private BlockStatementSyntax ParseBlockStatement()
    {
        SyntaxToken open = MatchToken(
            TokenKind.OpenBraceToken,
            "esperava `{` para iniciar o bloco");
        var statements = new List<StatementSyntax>();

        while (Current.Kind is not TokenKind.CloseBraceToken
               and not TokenKind.EndOfFileToken)
        {
            int start = _position;
            statements.Add(ParseStatement());
            EnsureProgress(start);
        }

        SyntaxToken close;
        if (Current.Kind == TokenKind.CloseBraceToken)
        {
            close = NextToken();
        }
        else
        {
            Report(
                "P1004",
                "bloco iniciado aqui não possui chave `}` de fechamento.",
                open.Span);
            close = MissingToken(
                TokenKind.CloseBraceToken,
                Current.Span.Start);
        }

        return new BlockStatementSyntax(
            open,
            statements.ToArray(),
            close);
    }

    private StatementSyntax ParseStatement() =>
        Current.Kind switch
        {
            TokenKind.OpenBraceToken => ParseBlockStatement(),
            TokenKind.GetKeyword => ParseVariableDeclaration(
                includeSemicolon: true),
            TokenKind.IfKeyword => ParseIfStatement(),
            TokenKind.WhileKeyword => ParseWhileStatement(),
            TokenKind.ForKeyword => ParseForStatement(),
            TokenKind.BreakKeyword => ParseBreakStatement(),
            TokenKind.ContinueKeyword => ParseContinueStatement(),
            TokenKind.FinishKeyword => ParseFinishStatement(),
            _ when IsAssignmentStart() => ParseAssignmentStatement(
                includeSemicolon: true),
            TokenKind.IdentifierToken
                or TokenKind.IntegerLiteralToken
                or TokenKind.StringLiteralToken
                or TokenKind.TrueKeyword
                or TokenKind.FalseKeyword
                or TokenKind.OpenParenthesisToken
                or TokenKind.PlusToken
                or TokenKind.MinusToken
                or TokenKind.BangToken => ParseExpressionStatement(),
            _ => ParseUnexpectedStatement(),
        };

    private VariableDeclarationStatementSyntax ParseVariableDeclaration(
        bool includeSemicolon)
    {
        SyntaxToken get = NextToken();
        SyntaxToken type = MatchVariableToken(
            SyntaxFacts.IsTypeKeyword,
            TokenKind.I32Keyword,
            "declaração `get` precisa informar um tipo");
        SyntaxToken asKeyword = MatchVariableToken(
            kind => kind == TokenKind.AsKeyword,
            TokenKind.AsKeyword,
            "declaração `get` exige a palavra `as`");
        SyntaxToken identifier = MatchVariableToken(
            kind => kind == TokenKind.IdentifierToken,
            TokenKind.IdentifierToken,
            "declaração `get` exige um nome de variável");

        SyntaxToken? equal = null;
        ExpressionSyntax? initializer = null;
        if (Current.Kind == TokenKind.EqualToken)
        {
            equal = NextToken();
            initializer = ParseExpression();
        }

        SyntaxToken? semicolon = includeSemicolon
            ? MatchSemicolon()
            : null;
        return new VariableDeclarationStatementSyntax(
            get,
            type,
            asKeyword,
            identifier,
            equal,
            initializer,
            semicolon);
    }

    private AssignmentStatementSyntax ParseAssignmentStatement(
        bool includeSemicolon)
    {
        SyntaxToken identifier = MatchToken(
            TokenKind.IdentifierToken,
            "esperava uma variável no lado esquerdo");
        SyntaxToken operation = Current.Kind is var kind
                                && SyntaxFacts.IsAssignmentOperator(kind)
            ? NextToken()
            : MatchToken(
                TokenKind.EqualToken,
                "esperava um operador de atribuição");
        ExpressionSyntax expression = ParseExpression();
        SyntaxToken? semicolon = includeSemicolon
            ? MatchSemicolon()
            : null;
        return new AssignmentStatementSyntax(
            identifier,
            operation,
            expression,
            semicolon);
    }

    private IfStatementSyntax ParseIfStatement()
    {
        SyntaxToken keyword = NextToken();
        SyntaxToken open = MatchToken(
            TokenKind.OpenParenthesisToken,
            "esperava `(` após `if`");
        ExpressionSyntax condition = ParseExpression();
        SyntaxToken close = MatchToken(
            TokenKind.CloseParenthesisToken,
            "esperava `)` após a condição");
        StatementSyntax thenStatement = ParseStatement();
        ElseClauseSyntax? elseClause = null;

        if (Current.Kind == TokenKind.ElseKeyword)
        {
            SyntaxToken elseKeyword = NextToken();
            StatementSyntax elseStatement = Current.Kind == TokenKind.IfKeyword
                ? ParseIfStatement()
                : ParseStatement();
            elseClause = new ElseClauseSyntax(
                elseKeyword,
                elseStatement);
        }

        return new IfStatementSyntax(
            keyword,
            open,
            condition,
            close,
            thenStatement,
            elseClause);
    }

    private WhileStatementSyntax ParseWhileStatement()
    {
        SyntaxToken keyword = NextToken();
        SyntaxToken open = MatchToken(
            TokenKind.OpenParenthesisToken,
            "esperava `(` após `while`");
        ExpressionSyntax condition = ParseExpression();
        SyntaxToken close = MatchToken(
            TokenKind.CloseParenthesisToken,
            "esperava `)` após a condição");
        StatementSyntax body = ParseStatement();
        return new WhileStatementSyntax(
            keyword,
            open,
            condition,
            close,
            body);
    }

    private ForStatementSyntax ParseForStatement()
    {
        SyntaxToken keyword = NextToken();
        SyntaxToken open = MatchToken(
            TokenKind.OpenParenthesisToken,
            "esperava `(` após `for`");
        StatementSyntax? initializer = null;

        if (Current.Kind != TokenKind.SemicolonToken)
        {
            if (Current.Kind == TokenKind.GetKeyword)
            {
                initializer = ParseVariableDeclaration(
                    includeSemicolon: false);
            }
            else if (IsAssignmentStart())
            {
                initializer = ParseAssignmentStatement(
                    includeSemicolon: false);
            }
            else
            {
                ReportUnexpected(
                    Current,
                    "esperava declaração ou atribuição no início do `for`");
                initializer = new ExpressionStatementSyntax(
                    ParseExpression(),
                    MissingToken(
                        TokenKind.SemicolonToken,
                        Current.Span.Start));
            }
        }

        SyntaxToken firstSemicolon = MatchSemicolon();
        ExpressionSyntax? condition = Current.Kind == TokenKind.SemicolonToken
            ? null
            : ParseExpression();
        SyntaxToken secondSemicolon = MatchSemicolon();
        StatementSyntax? increment = null;

        if (Current.Kind != TokenKind.CloseParenthesisToken)
        {
            if (IsAssignmentStart())
            {
                increment = ParseAssignmentStatement(
                    includeSemicolon: false);
            }
            else
            {
                ReportUnexpected(
                    Current,
                    "esperava uma atribuição na atualização do `for`");
                increment = new ExpressionStatementSyntax(
                    ParseExpression(),
                    MissingToken(
                        TokenKind.SemicolonToken,
                        Current.Span.Start));
            }
        }

        SyntaxToken close = MatchToken(
            TokenKind.CloseParenthesisToken,
            "esperava `)` após as cláusulas do `for`");
        StatementSyntax body = ParseStatement();
        return new ForStatementSyntax(
            keyword,
            open,
            initializer,
            firstSemicolon,
            condition,
            secondSemicolon,
            increment,
            close,
            body);
    }

    private BreakStatementSyntax ParseBreakStatement()
    {
        SyntaxToken keyword = NextToken();
        return new BreakStatementSyntax(keyword, MatchSemicolon());
    }

    private ContinueStatementSyntax ParseContinueStatement()
    {
        SyntaxToken keyword = NextToken();
        return new ContinueStatementSyntax(keyword, MatchSemicolon());
    }

    private FinishStatementSyntax ParseFinishStatement()
    {
        SyntaxToken keyword = NextToken();
        SyntaxToken? to = null;
        ExpressionSyntax? expression = null;
        if (Current.Kind == TokenKind.ToKeyword)
        {
            to = NextToken();
            expression = ParseExpression();
        }

        return new FinishStatementSyntax(
            keyword,
            to,
            expression,
            MatchSemicolon());
    }

    private ExpressionStatementSyntax ParseExpressionStatement()
    {
        ExpressionSyntax expression = ParseExpression();
        return new ExpressionStatementSyntax(expression, MatchSemicolon());
    }

    private StatementSyntax ParseUnexpectedStatement()
    {
        SyntaxToken unexpected = NextToken();
        ReportUnexpected(unexpected, "token não inicia uma instrução");
        SyntaxToken semicolon = unexpected.Kind == TokenKind.SemicolonToken
            ? unexpected
            : Current.Kind == TokenKind.SemicolonToken
                ? NextToken()
                : MissingToken(
                    TokenKind.SemicolonToken,
                    Current.Span.Start);
        return new ExpressionStatementSyntax(
            new ErrorExpressionSyntax(unexpected),
            semicolon);
    }

    private ExpressionSyntax ParseExpression(int parentPrecedence = 0)
    {
        ExpressionSyntax left;
        int unaryPrecedence =
            SyntaxFacts.GetUnaryPrecedence(Current.Kind);
        if (unaryPrecedence != 0
            && unaryPrecedence >= parentPrecedence)
        {
            SyntaxToken operation = NextToken();
            ExpressionSyntax operand = ParseExpression(unaryPrecedence);
            left = new UnaryExpressionSyntax(operation, operand);
        }
        else
        {
            left = ParsePostfixExpression();
        }

        while (true)
        {
            int precedence =
                SyntaxFacts.GetBinaryPrecedence(Current.Kind);
            if (precedence == 0 || precedence <= parentPrecedence)
            {
                break;
            }

            SyntaxToken operation = NextToken();
            ExpressionSyntax right = ParseExpression(precedence);
            left = new BinaryExpressionSyntax(left, operation, right);
        }

        if (parentPrecedence == 0
            && SyntaxFacts.IsAssignmentOperator(Current.Kind))
        {
            SyntaxToken operation = NextToken();
            ExpressionSyntax right = ParseExpression();
            var assignment = new AssignmentExpressionSyntax(
                left,
                operation,
                right);
            Report(
                "P1006",
                "atribuição é uma instrução e não pode ser usada como "
                + "expressão.",
                assignment.Span);
            left = assignment;
        }

        return left;
    }

    private ExpressionSyntax ParsePostfixExpression()
    {
        ExpressionSyntax expression = ParsePrimaryExpression();

        while (true)
        {
            if (Current.Kind == TokenKind.DoubleColonToken)
            {
                SyntaxToken separator = NextToken();
                SyntaxToken name = MatchToken(
                    TokenKind.IdentifierToken,
                    "esperava um nome após `::`");
                expression = new MemberAccessExpressionSyntax(
                    expression,
                    separator,
                    name);
                continue;
            }

            if (Current.Kind == TokenKind.OpenParenthesisToken)
            {
                expression = ParseCallExpression(expression);
                continue;
            }

            return expression;
        }
    }

    private CallExpressionSyntax ParseCallExpression(
        ExpressionSyntax callee)
    {
        SyntaxToken open = NextToken();
        var arguments = new List<ExpressionSyntax>();
        var commas = new List<SyntaxToken>();

        while (Current.Kind is not TokenKind.CloseParenthesisToken
               and not TokenKind.EndOfFileToken)
        {
            int start = _position;
            arguments.Add(ParseExpression());
            if (Current.Kind != TokenKind.CommaToken)
            {
                break;
            }

            commas.Add(NextToken());
            EnsureProgress(start);
        }

        SyntaxToken close = MatchToken(
            TokenKind.CloseParenthesisToken,
            "esperava `)` após os argumentos");
        return new CallExpressionSyntax(
            callee,
            open,
            arguments.ToArray(),
            commas.ToArray(),
            close);
    }

    private ExpressionSyntax ParsePrimaryExpression()
    {
        switch (Current.Kind)
        {
            case TokenKind.OpenParenthesisToken:
            {
                SyntaxToken open = NextToken();
                ExpressionSyntax expression = ParseExpression();
                SyntaxToken close = MatchToken(
                    TokenKind.CloseParenthesisToken,
                    "esperava `)` após a expressão");
                return new ParenthesizedExpressionSyntax(
                    open,
                    expression,
                    close);
            }
            case TokenKind.TrueKeyword:
            case TokenKind.FalseKeyword:
            case TokenKind.IntegerLiteralToken:
            case TokenKind.StringLiteralToken:
                return new LiteralExpressionSyntax(NextToken());
            case TokenKind.IdentifierToken:
                return new NameExpressionSyntax(NextToken());
            default:
            {
                SyntaxToken unexpected = Current;
                ReportUnexpected(
                    unexpected,
                    "esperava uma expressão");
                if (!IsExpressionDelimiter(unexpected.Kind))
                {
                    unexpected = NextToken();
                }
                else
                {
                    unexpected = MissingToken(
                        TokenKind.IdentifierToken,
                        Current.Span.Start);
                }

                return new ErrorExpressionSyntax(unexpected);
            }
        }
    }

    private SyntaxToken MatchTypeToken(string message)
    {
        if (SyntaxFacts.IsTypeKeyword(Current.Kind))
        {
            return NextToken();
        }

        ReportUnexpected(Current, message);
        return MissingToken(TokenKind.I32Keyword, Current.Span.Start);
    }

    private SyntaxToken MatchVariableToken(
        Func<TokenKind, bool> predicate,
        TokenKind expectedKind,
        string message)
    {
        if (predicate(Current.Kind))
        {
            return NextToken();
        }

        Report("P1005", message, Current.Span);
        return MissingToken(expectedKind, Current.Span.Start);
    }

    private SyntaxToken MatchSemicolon()
    {
        if (Current.Kind == TokenKind.SemicolonToken)
        {
            return NextToken();
        }

        TextSpan location = Previous.Kind == TokenKind.EndOfFileToken
            ? Current.Span
            : Previous.Span;
        Report(
            "P1002",
            "esperava `;` ao final da construção.",
            location);
        return MissingToken(
            TokenKind.SemicolonToken,
            Current.Span.Start);
    }

    private SyntaxToken MatchToken(TokenKind kind, string message)
    {
        if (Current.Kind == kind)
        {
            return NextToken();
        }

        ReportUnexpected(Current, message);
        return MissingToken(kind, Current.Span.Start);
    }

    private SyntaxToken NextToken()
    {
        SyntaxToken current = Current;
        if (_position < _tokens.Length - 1)
        {
            _position++;
        }

        return current;
    }

    private SyntaxToken Peek(int offset)
    {
        int index = _position + offset;
        if (index >= _tokens.Length)
        {
            return _tokens[^1];
        }

        return _tokens[index];
    }

    private bool IsAssignmentStart() =>
        Current.Kind == TokenKind.IdentifierToken
        && SyntaxFacts.IsAssignmentOperator(Peek(1).Kind);

    private void EnsureProgress(int start)
    {
        if (_position == start
            && Current.Kind != TokenKind.EndOfFileToken)
        {
            NextToken();
        }
    }

    private void ReportUnexpected(SyntaxToken token, string expectation) =>
        Report(
            "P1099",
            $"sintaxe inesperada: encontrado `{Display(token)}`; "
            + $"{expectation}.",
            token.Span);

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

    private static SyntaxToken MissingToken(TokenKind kind, int position) =>
        new(kind, new TextSpan(position, 0), "", IsMissing: true);

    private static bool IsExpressionDelimiter(TokenKind kind) =>
        kind is TokenKind.SemicolonToken
            or TokenKind.CommaToken
            or TokenKind.CloseParenthesisToken
            or TokenKind.CloseBraceToken
            or TokenKind.EndOfFileToken;

    private static string Display(SyntaxToken token) =>
        token.Kind == TokenKind.EndOfFileToken
            ? "fim do arquivo"
            : token.Text.Replace("\n", "\\n", StringComparison.Ordinal)
                .Replace("\r", "\\r", StringComparison.Ordinal);
}
