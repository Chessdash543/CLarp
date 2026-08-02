using CLarp.Compiler.Syntax;

namespace CLarp.Compiler.Semantics;

public sealed class SemanticModel
{
    private readonly Dictionary<ISyntaxElement, Symbol> _symbols =
        new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<ExpressionSyntax, TypeSymbol>
        _expressionTypes = new(ReferenceEqualityComparer.Instance);
    private readonly List<FunctionSymbol> _functions = [];
    private readonly List<ModuleSymbol> _modules = [];

    public IReadOnlyList<FunctionSymbol> Functions => _functions;

    public IReadOnlyList<ModuleSymbol> Modules => _modules;

    public int TypedExpressionCount => _expressionTypes.Count;

    public Symbol? GetSymbol(ISyntaxElement syntax) =>
        _symbols.TryGetValue(syntax, out Symbol? symbol)
            ? symbol
            : null;

    public TypeSymbol GetType(ExpressionSyntax expression) =>
        _expressionTypes.TryGetValue(expression, out TypeSymbol? type)
            ? type
            : TypeSymbol.Error;

    internal void BindSymbol(ISyntaxElement syntax, Symbol symbol) =>
        _symbols[syntax] = symbol;

    internal void SetType(
        ExpressionSyntax expression,
        TypeSymbol type) =>
        _expressionTypes[expression] = type;

    internal void AddFunction(FunctionSymbol function) =>
        _functions.Add(function);

    internal void AddModule(ModuleSymbol module) =>
        _modules.Add(module);
}
