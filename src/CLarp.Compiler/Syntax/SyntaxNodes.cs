using CLarp.Compiler.Lexing;

namespace CLarp.Compiler.Syntax;

public sealed record CompilationUnitSyntax(
    NamespaceDeclarationSyntax Namespace,
    IReadOnlyList<UseDeclarationSyntax> Uses,
    IReadOnlyList<MemberSyntax> Members,
    SyntaxToken EndOfFileToken) : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.CompilationUnit;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Namespace;
        foreach (UseDeclarationSyntax use in Uses)
        {
            yield return use;
        }

        foreach (MemberSyntax member in Members)
        {
            yield return member;
        }

        yield return EndOfFileToken;
    }
}

public sealed record NamespaceDeclarationSyntax(
    SyntaxToken NamespaceKeyword,
    QualifiedNameSyntax Name,
    SyntaxToken SemicolonToken) : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.NamespaceDeclaration;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return NamespaceKeyword;
        yield return Name;
        yield return SemicolonToken;
    }
}

public sealed record QualifiedNameSyntax(
    IReadOnlyList<SyntaxToken> Parts,
    IReadOnlyList<SyntaxToken> DotTokens) : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.QualifiedName;

    public override IEnumerable<ISyntaxElement> GetChildren() =>
        Interleave(Parts, DotTokens);
}

public sealed record UseDeclarationSyntax(
    SyntaxToken UseKeyword,
    SyntaxToken LessToken,
    QualifiedNameSyntax Name,
    SyntaxToken GreaterToken,
    SyntaxToken AsKeyword,
    SyntaxToken Alias,
    SyntaxToken SemicolonToken) : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.UseDeclaration;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return UseKeyword;
        yield return LessToken;
        yield return Name;
        yield return GreaterToken;
        yield return AsKeyword;
        yield return Alias;
        yield return SemicolonToken;
    }
}

public sealed record MainDeclarationSyntax(
    SyntaxToken Bi0Keyword,
    SyntaxToken Identifier,
    SyntaxToken OpenParenthesisToken,
    SyntaxToken CloseParenthesisToken,
    BlockStatementSyntax Body) : MemberSyntax
{
    public override SyntaxKind Kind => SyntaxKind.MainDeclaration;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Bi0Keyword;
        yield return Identifier;
        yield return OpenParenthesisToken;
        yield return CloseParenthesisToken;
        yield return Body;
    }
}

public sealed record FunctionDeclarationSyntax(
    SyntaxToken FnKeyword,
    SyntaxToken ReturnType,
    SyntaxToken Identifier,
    SyntaxToken OpenParenthesisToken,
    IReadOnlyList<ParameterSyntax> Parameters,
    IReadOnlyList<SyntaxToken> CommaTokens,
    SyntaxToken CloseParenthesisToken,
    BlockStatementSyntax Body) : MemberSyntax
{
    public override SyntaxKind Kind => SyntaxKind.FunctionDeclaration;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return FnKeyword;
        yield return ReturnType;
        yield return Identifier;
        yield return OpenParenthesisToken;
        foreach (ISyntaxElement child in Interleave(Parameters, CommaTokens))
        {
            yield return child;
        }

        yield return CloseParenthesisToken;
        yield return Body;
    }
}

public sealed record ParameterSyntax(
    SyntaxToken GetKeyword,
    SyntaxToken TypeToken,
    SyntaxToken AsKeyword,
    SyntaxToken Identifier) : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.Parameter;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return GetKeyword;
        yield return TypeToken;
        yield return AsKeyword;
        yield return Identifier;
    }
}

public sealed record BlockStatementSyntax(
    SyntaxToken OpenBraceToken,
    IReadOnlyList<StatementSyntax> Statements,
    SyntaxToken CloseBraceToken) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.BlockStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return OpenBraceToken;
        foreach (StatementSyntax statement in Statements)
        {
            yield return statement;
        }

        yield return CloseBraceToken;
    }
}

public sealed record VariableDeclarationStatementSyntax(
    SyntaxToken GetKeyword,
    SyntaxToken TypeToken,
    SyntaxToken AsKeyword,
    SyntaxToken Identifier,
    SyntaxToken? EqualToken,
    ExpressionSyntax? Initializer,
    SyntaxToken? SemicolonToken) : StatementSyntax
{
    public override SyntaxKind Kind =>
        SyntaxKind.VariableDeclarationStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return GetKeyword;
        yield return TypeToken;
        yield return AsKeyword;
        yield return Identifier;
        if (EqualToken is not null)
        {
            yield return EqualToken;
        }

        if (Initializer is not null)
        {
            yield return Initializer;
        }

        if (SemicolonToken is not null)
        {
            yield return SemicolonToken;
        }
    }
}

public sealed record ExpressionStatementSyntax(
    ExpressionSyntax Expression,
    SyntaxToken SemicolonToken) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ExpressionStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Expression;
        yield return SemicolonToken;
    }
}

public sealed record AssignmentStatementSyntax(
    SyntaxToken Identifier,
    SyntaxToken OperatorToken,
    ExpressionSyntax Expression,
    SyntaxToken? SemicolonToken) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.AssignmentStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Identifier;
        yield return OperatorToken;
        yield return Expression;
        if (SemicolonToken is not null)
        {
            yield return SemicolonToken;
        }
    }
}

public sealed record IfStatementSyntax(
    SyntaxToken IfKeyword,
    SyntaxToken OpenParenthesisToken,
    ExpressionSyntax Condition,
    SyntaxToken CloseParenthesisToken,
    StatementSyntax ThenStatement,
    ElseClauseSyntax? ElseClause) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.IfStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return IfKeyword;
        yield return OpenParenthesisToken;
        yield return Condition;
        yield return CloseParenthesisToken;
        yield return ThenStatement;
        if (ElseClause is not null)
        {
            yield return ElseClause;
        }
    }
}

public sealed record ElseClauseSyntax(
    SyntaxToken ElseKeyword,
    StatementSyntax Statement) : SyntaxNode
{
    public override SyntaxKind Kind => SyntaxKind.ElseClause;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return ElseKeyword;
        yield return Statement;
    }
}

public sealed record WhileStatementSyntax(
    SyntaxToken WhileKeyword,
    SyntaxToken OpenParenthesisToken,
    ExpressionSyntax Condition,
    SyntaxToken CloseParenthesisToken,
    StatementSyntax Body) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.WhileStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return WhileKeyword;
        yield return OpenParenthesisToken;
        yield return Condition;
        yield return CloseParenthesisToken;
        yield return Body;
    }
}

public sealed record ForStatementSyntax(
    SyntaxToken ForKeyword,
    SyntaxToken OpenParenthesisToken,
    StatementSyntax? Initializer,
    SyntaxToken FirstSemicolonToken,
    ExpressionSyntax? Condition,
    SyntaxToken SecondSemicolonToken,
    StatementSyntax? Increment,
    SyntaxToken CloseParenthesisToken,
    StatementSyntax Body) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ForStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return ForKeyword;
        yield return OpenParenthesisToken;
        if (Initializer is not null)
        {
            yield return Initializer;
        }

        yield return FirstSemicolonToken;
        if (Condition is not null)
        {
            yield return Condition;
        }

        yield return SecondSemicolonToken;
        if (Increment is not null)
        {
            yield return Increment;
        }

        yield return CloseParenthesisToken;
        yield return Body;
    }
}

public sealed record BreakStatementSyntax(
    SyntaxToken BreakKeyword,
    SyntaxToken SemicolonToken) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.BreakStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return BreakKeyword;
        yield return SemicolonToken;
    }
}

public sealed record ContinueStatementSyntax(
    SyntaxToken ContinueKeyword,
    SyntaxToken SemicolonToken) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ContinueStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return ContinueKeyword;
        yield return SemicolonToken;
    }
}

public sealed record FinishStatementSyntax(
    SyntaxToken FinishKeyword,
    SyntaxToken? ToKeyword,
    ExpressionSyntax? Expression,
    SyntaxToken SemicolonToken) : StatementSyntax
{
    public override SyntaxKind Kind => SyntaxKind.FinishStatement;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return FinishKeyword;
        if (ToKeyword is not null)
        {
            yield return ToKeyword;
        }

        if (Expression is not null)
        {
            yield return Expression;
        }

        yield return SemicolonToken;
    }
}

public sealed record LiteralExpressionSyntax(
    SyntaxToken LiteralToken) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.LiteralExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return LiteralToken;
    }
}

public sealed record NameExpressionSyntax(
    SyntaxToken IdentifierToken) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.NameExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return IdentifierToken;
    }
}

public sealed record UnaryExpressionSyntax(
    SyntaxToken OperatorToken,
    ExpressionSyntax Operand) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.UnaryExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return OperatorToken;
        yield return Operand;
    }
}

public sealed record BinaryExpressionSyntax(
    ExpressionSyntax Left,
    SyntaxToken OperatorToken,
    ExpressionSyntax Right) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.BinaryExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Left;
        yield return OperatorToken;
        yield return Right;
    }
}

public sealed record ParenthesizedExpressionSyntax(
    SyntaxToken OpenParenthesisToken,
    ExpressionSyntax Expression,
    SyntaxToken CloseParenthesisToken) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ParenthesizedExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return OpenParenthesisToken;
        yield return Expression;
        yield return CloseParenthesisToken;
    }
}

public sealed record CallExpressionSyntax(
    ExpressionSyntax Callee,
    SyntaxToken OpenParenthesisToken,
    IReadOnlyList<ExpressionSyntax> Arguments,
    IReadOnlyList<SyntaxToken> CommaTokens,
    SyntaxToken CloseParenthesisToken) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.CallExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Callee;
        yield return OpenParenthesisToken;
        foreach (ISyntaxElement child in Interleave(Arguments, CommaTokens))
        {
            yield return child;
        }

        yield return CloseParenthesisToken;
    }
}

public sealed record MemberAccessExpressionSyntax(
    ExpressionSyntax Receiver,
    SyntaxToken DoubleColonToken,
    SyntaxToken Name) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.MemberAccessExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Receiver;
        yield return DoubleColonToken;
        yield return Name;
    }
}

public sealed record AssignmentExpressionSyntax(
    ExpressionSyntax Target,
    SyntaxToken OperatorToken,
    ExpressionSyntax Expression) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.AssignmentExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Target;
        yield return OperatorToken;
        yield return Expression;
    }
}

public sealed record ErrorExpressionSyntax(
    SyntaxToken Token) : ExpressionSyntax
{
    public override SyntaxKind Kind => SyntaxKind.ErrorExpression;

    public override IEnumerable<ISyntaxElement> GetChildren()
    {
        yield return Token;
    }
}
