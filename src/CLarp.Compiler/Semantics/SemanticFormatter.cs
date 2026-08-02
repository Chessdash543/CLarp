using System.Text;

namespace CLarp.Compiler.Semantics;

public static class SemanticFormatter
{
    public static string Format(SemanticAnalysisResult result)
    {
        var builder = new StringBuilder();
        builder.AppendLine("C Larp Check");
        builder.AppendLine("============");
        builder.Append("Arquivo: ");
        builder.AppendLine(result.Source.Path);
        builder.Append("Módulos resolvidos: ");
        builder.AppendLine(result.Model.Modules.Count.ToString());
        builder.Append("Funções declaradas: ");
        builder.AppendLine(result.Model.Functions.Count.ToString());
        builder.Append("Expressões tipadas: ");
        builder.AppendLine(result.Model.TypedExpressionCount.ToString());
        builder.Append("Diagnósticos: ");
        builder.AppendLine(result.Diagnostics.Count.ToString());
        builder.AppendLine();
        builder.Append(
            result.Success
                ? "Arquivo semanticamente válido."
                : "Arquivo rejeitado.");
        return builder.ToString();
    }
}
