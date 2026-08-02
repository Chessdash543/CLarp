using System.Text.Json.Serialization;

namespace CLarp.Compiler.Corpus;

public sealed class CorpusManifest
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; }

    [JsonPropertyName("languageVersion")]
    public string LanguageVersion { get; init; } = "";

    [JsonPropertyName("minimumAccepted")]
    public int MinimumAccepted { get; init; }

    [JsonPropertyName("minimumRejected")]
    public int MinimumRejected { get; init; }

    [JsonPropertyName("cases")]
    public List<CorpusCase> Cases { get; init; } = [];
}

public sealed class CorpusCase
{
    [JsonPropertyName("id")]
    public string Id { get; init; } = "";

    [JsonPropertyName("name")]
    public string Name { get; init; } = "";

    [JsonPropertyName("description")]
    public string Description { get; init; } = "";

    [JsonPropertyName("path")]
    public string Path { get; init; } = "";

    [JsonPropertyName("expect")]
    public string Expect { get; init; } = "";

    [JsonPropertyName("phase")]
    public string Phase { get; init; } = "";

    [JsonPropertyName("mode")]
    public string Mode { get; init; } = "";

    [JsonPropertyName("features")]
    public List<string> Features { get; init; } = [];

    [JsonPropertyName("expectedExit")]
    public int? ExpectedExit { get; init; }

    [JsonPropertyName("expectedStdout")]
    public string? ExpectedStdout { get; init; }

    [JsonPropertyName("expectedStderr")]
    public string? ExpectedStderr { get; init; }

    [JsonPropertyName("expectedDiagnostic")]
    public string? ExpectedDiagnostic { get; init; }

    [JsonPropertyName("needle")]
    public string? Needle { get; init; }
}
