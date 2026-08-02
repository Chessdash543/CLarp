using System.Text.Json.Serialization;

namespace CLarp.Compiler.Corpus;

public sealed class DiagnosticCatalog
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; }

    [JsonPropertyName("languageVersion")]
    public string LanguageVersion { get; init; } = "";

    [JsonPropertyName("diagnostics")]
    public List<DiagnosticDefinition> Diagnostics { get; init; } = [];
}

public sealed class DiagnosticDefinition
{
    [JsonPropertyName("code")]
    public string Code { get; init; } = "";

    [JsonPropertyName("phase")]
    public string Phase { get; init; } = "";

    [JsonPropertyName("title")]
    public string Title { get; init; } = "";
}

