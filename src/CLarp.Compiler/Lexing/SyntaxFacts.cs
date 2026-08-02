namespace CLarp.Compiler.Lexing;

public static class SyntaxFacts
{
    private static readonly IReadOnlyDictionary<string, TokenKind> Keywords =
        new Dictionary<string, TokenKind>(StringComparer.Ordinal)
        {
            ["namespace"] = TokenKind.NamespaceKeyword,
            ["use"] = TokenKind.UseKeyword,
            ["as"] = TokenKind.AsKeyword,
            ["bi0"] = TokenKind.Bi0Keyword,
            ["fn"] = TokenKind.FnKeyword,
            ["finish"] = TokenKind.FinishKeyword,
            ["to"] = TokenKind.ToKeyword,
            ["get"] = TokenKind.GetKeyword,
            ["i32"] = TokenKind.I32Keyword,
            ["u32"] = TokenKind.U32Keyword,
            ["bool"] = TokenKind.BoolKeyword,
            ["str"] = TokenKind.StrKeyword,
            ["void"] = TokenKind.VoidKeyword,
            ["true"] = TokenKind.TrueKeyword,
            ["false"] = TokenKind.FalseKeyword,
            ["if"] = TokenKind.IfKeyword,
            ["else"] = TokenKind.ElseKeyword,
            ["while"] = TokenKind.WhileKeyword,
            ["for"] = TokenKind.ForKeyword,
            ["break"] = TokenKind.BreakKeyword,
            ["continue"] = TokenKind.ContinueKeyword,
        };

    public static TokenKind GetKeywordKind(string text) =>
        Keywords.TryGetValue(text, out TokenKind kind)
            ? kind
            : TokenKind.IdentifierToken;

    public static bool IsAsciiIdentifierStart(char value) =>
        value is >= 'a' and <= 'z'
        || value is >= 'A' and <= 'Z'
        || value == '_';

    public static bool IsAsciiIdentifierPart(char value) =>
        IsAsciiIdentifierStart(value) || value is >= '0' and <= '9';

    public static bool IsTypeKeyword(TokenKind kind) =>
        kind is TokenKind.I32Keyword
            or TokenKind.U32Keyword
            or TokenKind.BoolKeyword
            or TokenKind.StrKeyword
            or TokenKind.VoidKeyword;

    public static bool IsAssignmentOperator(TokenKind kind) =>
        kind is TokenKind.EqualToken
            or TokenKind.PlusEqualToken
            or TokenKind.MinusEqualToken
            or TokenKind.StarEqualToken
            or TokenKind.SlashEqualToken
            or TokenKind.PercentEqualToken;

    public static int GetUnaryPrecedence(TokenKind kind) =>
        kind is TokenKind.PlusToken
            or TokenKind.MinusToken
            or TokenKind.BangToken
            ? 7
            : 0;

    public static int GetBinaryPrecedence(TokenKind kind) =>
        kind switch
        {
            TokenKind.StarToken
                or TokenKind.SlashToken
                or TokenKind.PercentToken => 6,
            TokenKind.PlusToken
                or TokenKind.MinusToken => 5,
            TokenKind.LessToken
                or TokenKind.LessEqualToken
                or TokenKind.GreaterToken
                or TokenKind.GreaterEqualToken => 4,
            TokenKind.EqualEqualToken
                or TokenKind.BangEqualToken => 3,
            TokenKind.AmpersandAmpersandToken => 2,
            TokenKind.PipePipeToken => 1,
            _ => 0,
        };
}
