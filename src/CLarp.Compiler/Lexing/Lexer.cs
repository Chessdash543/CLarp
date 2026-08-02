using System.Numerics;
using System.Text;
using CLarp.Compiler.Diagnostics;
using CLarp.Compiler.Text;

namespace CLarp.Compiler.Lexing;

public sealed class Lexer
{
    private readonly SourceText _source;
    private readonly List<SyntaxToken> _tokens = [];
    private readonly List<SourceDiagnostic> _diagnostics = [];
    private int _position;

    private Lexer(SourceText source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
    }

    public static LexResult Lex(SourceText source) => new Lexer(source).Run();

    private bool IsAtEnd => _position >= _source.Length;

    private char Current => Peek(0);

    private LexResult Run()
    {
        while (true)
        {
            SkipTrivia();

            if (IsAtEnd)
            {
                _tokens.Add(
                    new SyntaxToken(
                        TokenKind.EndOfFileToken,
                        new TextSpan(_position, 0),
                        ""));
                break;
            }

            _tokens.Add(LexToken());
        }

        return new LexResult(
            _source,
            _tokens.ToArray(),
            _diagnostics.ToArray());
    }

    private SyntaxToken LexToken()
    {
        int start = _position;

        if (SyntaxFacts.IsAsciiIdentifierStart(Current))
        {
            return LexIdentifierOrKeyword();
        }

        if (IsAsciiDigit(Current))
        {
            return LexNumber();
        }

        if (Current == '"')
        {
            return LexString();
        }

        TokenKind kind = Current switch
        {
            '(' => TokenKind.OpenParenthesisToken,
            ')' => TokenKind.CloseParenthesisToken,
            '{' => TokenKind.OpenBraceToken,
            '}' => TokenKind.CloseBraceToken,
            ';' => TokenKind.SemicolonToken,
            ',' => TokenKind.CommaToken,
            '.' => TokenKind.DotToken,
            ':' when Peek(1) == ':' => TokenKind.DoubleColonToken,
            '+' when Peek(1) == '=' => TokenKind.PlusEqualToken,
            '-' when Peek(1) == '=' => TokenKind.MinusEqualToken,
            '*' when Peek(1) == '=' => TokenKind.StarEqualToken,
            '/' when Peek(1) == '=' => TokenKind.SlashEqualToken,
            '%' when Peek(1) == '=' => TokenKind.PercentEqualToken,
            '=' when Peek(1) == '=' => TokenKind.EqualEqualToken,
            '!' when Peek(1) == '=' => TokenKind.BangEqualToken,
            '<' when Peek(1) == '=' => TokenKind.LessEqualToken,
            '>' when Peek(1) == '=' => TokenKind.GreaterEqualToken,
            '&' when Peek(1) == '&' => TokenKind.AmpersandAmpersandToken,
            '|' when Peek(1) == '|' => TokenKind.PipePipeToken,
            '+' => TokenKind.PlusToken,
            '-' => TokenKind.MinusToken,
            '*' => TokenKind.StarToken,
            '/' => TokenKind.SlashToken,
            '%' => TokenKind.PercentToken,
            '!' => TokenKind.BangToken,
            '=' => TokenKind.EqualToken,
            '<' => TokenKind.LessToken,
            '>' => TokenKind.GreaterToken,
            _ => TokenKind.BadToken,
        };

        int width = IsDoubleCharacterToken(kind) ? 2 : 1;
        Advance(width);
        TextSpan span = TextSpan.FromBounds(start, _position);
        string text = _source.Slice(span);

        if (kind == TokenKind.BadToken)
        {
            if (text.Length == 1
                && char.IsHighSurrogate(text[0])
                && char.IsLowSurrogate(Current))
            {
                Advance();
                span = TextSpan.FromBounds(start, _position);
                text = _source.Slice(span);
            }

            Report(
                "L0005",
                $"caractere não reconhecido `{EscapeForMessage(text)}`.",
                span);
        }

        return new SyntaxToken(kind, span, text);
    }

    private SyntaxToken LexIdentifierOrKeyword()
    {
        int start = _position;
        Advance();

        while (SyntaxFacts.IsAsciiIdentifierPart(Current))
        {
            Advance();
        }

        TextSpan span = TextSpan.FromBounds(start, _position);
        string text = _source.Slice(span);
        return new SyntaxToken(
            SyntaxFacts.GetKeywordKind(text),
            span,
            text);
    }

    private SyntaxToken LexNumber()
    {
        int start = _position;

        if (Current == '0' && Peek(1) is 'b' or 'B')
        {
            Advance(2);
            int bodyStart = _position;

            while (SyntaxFacts.IsAsciiIdentifierPart(Current))
            {
                Advance();
            }

            int bodyEnd = _position;
            NumericSuffix suffix = ExtractBinarySuffix(bodyStart, ref bodyEnd);
            TextSpan span = TextSpan.FromBounds(start, _position);
            string text = _source.Slice(span);
            string digits = _source.Content.Substring(
                bodyStart,
                bodyEnd - bodyStart);

            if (digits.Length == 0 || digits.Any(value => value is not '0' and not '1'))
            {
                Report(
                    "L0004",
                    "literal binário aceita somente os dígitos 0 e 1.",
                    span);
                return new SyntaxToken(
                    TokenKind.IntegerLiteralToken,
                    span,
                    text);
            }

            BigInteger value = BigInteger.Zero;
            foreach (char digit in digits)
            {
                value = (value << 1) + (digit - '0');
            }

            return new SyntaxToken(
                TokenKind.IntegerLiteralToken,
                span,
                text,
                new IntegerLiteralValue(value, 2, suffix));
        }

        while (IsAsciiDigit(Current))
        {
            Advance();
        }

        int digitsEnd = _position;
        NumericSuffix decimalSuffix = LexDecimalSuffix();
        TextSpan decimalSpan = TextSpan.FromBounds(start, _position);
        string decimalText = _source.Slice(decimalSpan);
        string decimalDigits = _source.Content.Substring(
            start,
            digitsEnd - start);
        BigInteger decimalValue = BigInteger.Parse(decimalDigits);

        return new SyntaxToken(
            TokenKind.IntegerLiteralToken,
            decimalSpan,
            decimalText,
            new IntegerLiteralValue(decimalValue, 10, decimalSuffix));
    }

    private SyntaxToken LexString()
    {
        int start = _position;
        var value = new StringBuilder();
        bool terminated = false;
        Advance();

        while (!IsAtEnd && Current is not '\r' and not '\n')
        {
            if (Current == '"')
            {
                Advance();
                terminated = true;
                break;
            }

            if (Current != '\\')
            {
                value.Append(Current);
                Advance();
                continue;
            }

            int escapeStart = _position;
            if (_position + 1 >= _source.Length
                || Peek(1) is '\r' or '\n')
            {
                break;
            }

            char escaped = Peek(1);
            Advance(2);
            switch (escaped)
            {
                case '"':
                    value.Append('"');
                    break;
                case '\\':
                    value.Append('\\');
                    break;
                case 'n':
                    value.Append('\n');
                    break;
                case 'r':
                    value.Append('\r');
                    break;
                case 't':
                    value.Append('\t');
                    break;
                case '0':
                    value.Append('\0');
                    break;
                default:
                    value.Append(escaped);
                    Report(
                        "L0003",
                        $"sequência de escape `\\{escaped}` não é válida.",
                        new TextSpan(escapeStart, 2));
                    break;
            }
        }

        TextSpan span = TextSpan.FromBounds(start, _position);
        if (!terminated)
        {
            Report(
                "L0001",
                "literal de texto não foi fechado com aspas.",
                span);
        }

        return new SyntaxToken(
            TokenKind.StringLiteralToken,
            span,
            _source.Slice(span),
            value.ToString());
    }

    private void SkipTrivia()
    {
        while (!IsAtEnd)
        {
            if (char.IsWhiteSpace(Current))
            {
                Advance();
                continue;
            }

            if (Current == '/' && Peek(1) == '/')
            {
                Advance(2);
                while (!IsAtEnd && Current is not '\r' and not '\n')
                {
                    Advance();
                }

                continue;
            }

            if (Current == '/' && Peek(1) == '*')
            {
                int start = _position;
                Advance(2);

                while (!IsAtEnd
                       && !(Current == '*' && Peek(1) == '/'))
                {
                    Advance();
                }

                if (IsAtEnd)
                {
                    TextSpan span = TextSpan.FromBounds(start, _position);
                    Report(
                        "L0002",
                        "comentário de bloco não foi fechado com `*/`.",
                        span);
                    return;
                }

                Advance(2);
                continue;
            }

            return;
        }
    }

    private NumericSuffix ExtractBinarySuffix(
        int bodyStart,
        ref int bodyEnd)
    {
        int bodyLength = bodyEnd - bodyStart;
        if (bodyLength >= 3)
        {
            string tail = _source.Content.Substring(bodyEnd - 3, 3);
            if (tail == "u32")
            {
                bodyEnd -= 3;
                return NumericSuffix.U32;
            }

            if (tail == "i32")
            {
                bodyEnd -= 3;
                return NumericSuffix.I32;
            }
        }

        return NumericSuffix.None;
    }

    private NumericSuffix LexDecimalSuffix()
    {
        if (Matches("u32") && !SyntaxFacts.IsAsciiIdentifierPart(Peek(3)))
        {
            Advance(3);
            return NumericSuffix.U32;
        }

        if (Matches("i32") && !SyntaxFacts.IsAsciiIdentifierPart(Peek(3)))
        {
            Advance(3);
            return NumericSuffix.I32;
        }

        return NumericSuffix.None;
    }

    private bool Matches(string expected)
    {
        for (int index = 0; index < expected.Length; index++)
        {
            if (Peek(index) != expected[index])
            {
                return false;
            }
        }

        return true;
    }

    private char Peek(int offset)
    {
        int index = _position + offset;
        return index >= 0 && index < _source.Length
            ? _source[index]
            : '\0';
    }

    private void Advance(int count = 1) => _position += count;

    private void Report(string code, string message, TextSpan span) =>
        _diagnostics.Add(
            new SourceDiagnostic(code, message, _source, span));

    private static bool IsAsciiDigit(char value) =>
        value is >= '0' and <= '9';

    private static bool IsDoubleCharacterToken(TokenKind kind) =>
        kind is TokenKind.DoubleColonToken
            or TokenKind.PlusEqualToken
            or TokenKind.MinusEqualToken
            or TokenKind.StarEqualToken
            or TokenKind.SlashEqualToken
            or TokenKind.PercentEqualToken
            or TokenKind.EqualEqualToken
            or TokenKind.BangEqualToken
            or TokenKind.LessEqualToken
            or TokenKind.GreaterEqualToken
            or TokenKind.AmpersandAmpersandToken
            or TokenKind.PipePipeToken;

    private static string EscapeForMessage(string text) =>
        text.Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\0", "\\0", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
}
