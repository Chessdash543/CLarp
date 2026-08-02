using System.Numerics;

namespace CLarp.Compiler.Lexing;

public sealed record IntegerLiteralValue(
    BigInteger Value,
    int Radix,
    NumericSuffix Suffix);
