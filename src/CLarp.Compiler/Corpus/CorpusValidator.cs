using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace CLarp.Compiler.Corpus;

public static partial class CorpusValidator
{
    private static readonly HashSet<string> AllowedExpectations =
        new(StringComparer.Ordinal)
        {
            "accept",
            "reject",
        };

    private static readonly HashSet<string> AllowedPhases =
        new(StringComparer.Ordinal)
        {
            "lexer",
            "parser",
            "resolution",
            "type",
            "verifier",
            "runtime",
        };

    private static readonly HashSet<string> AllowedModes =
        new(StringComparer.Ordinal)
        {
            "check",
            "run",
        };

    private static readonly UTF8Encoding StrictUtf8 = new(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: true);

    public static CorpusValidationReport Validate(string corpusRoot)
    {
        var issues = new List<CorpusValidationIssue>();
        string root = Path.GetFullPath(corpusRoot);
        string manifestPath = Path.Combine(root, "manifest.json");

        if (!File.Exists(manifestPath))
        {
            issues.Add(new(
                "C0001",
                $"manifesto não encontrado: {manifestPath}"));
            return new CorpusValidationReport(0, 0, 0, issues);
        }

        CorpusManifest? manifest;
        try
        {
            string json = StrictUtf8.GetString(File.ReadAllBytes(manifestPath));
            manifest = JsonSerializer.Deserialize<CorpusManifest>(
                json,
                JsonOptions);
        }
        catch (DecoderFallbackException exception)
        {
            issues.Add(new(
                "C0002",
                $"manifesto não é UTF-8 válido: {exception.Message}"));
            return new CorpusValidationReport(0, 0, 0, issues);
        }
        catch (JsonException exception)
        {
            issues.Add(new(
                "C0003",
                $"JSON inválido no manifesto: {exception.Message}"));
            return new CorpusValidationReport(0, 0, 0, issues);
        }

        if (manifest is null)
        {
            issues.Add(new("C0003", "manifesto vazio ou incompatível."));
            return new CorpusValidationReport(0, 0, 0, issues);
        }

        ValidateHeader(manifest, issues);
        Dictionary<string, DiagnosticDefinition> diagnosticDefinitions =
            LoadAndValidateDiagnosticCatalog(root, issues);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var listedSourcePaths = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);

        foreach (CorpusCase testCase in manifest.Cases)
        {
            ValidateCase(
                root,
                testCase,
                ids,
                paths,
                listedSourcePaths,
                issues);
        }

        int accepted = manifest.Cases.Count(
            testCase => testCase.Expect == "accept");
        int rejected = manifest.Cases.Count(
            testCase => testCase.Expect == "reject");

        if (accepted < manifest.MinimumAccepted)
        {
            issues.Add(new(
                "C0004",
                $"esperados ao menos {manifest.MinimumAccepted} casos aceitos; "
                + $"encontrados {accepted}."));
        }

        if (rejected < manifest.MinimumRejected)
        {
            issues.Add(new(
                "C0004",
                $"esperados ao menos {manifest.MinimumRejected} casos "
                + $"rejeitados; encontrados {rejected}."));
        }

        ValidateNoUnlistedSources(root, listedSourcePaths, issues);
        ValidateDiagnosticCoverage(
            manifest,
            diagnosticDefinitions,
            issues);

        return new CorpusValidationReport(
            manifest.Cases.Count,
            accepted,
            rejected,
            issues);
    }

    private static Dictionary<string, DiagnosticDefinition>
        LoadAndValidateDiagnosticCatalog(
            string root,
            ICollection<CorpusValidationIssue> issues)
    {
        string path = Path.Combine(root, "diagnostics.json");
        var definitions = new Dictionary<string, DiagnosticDefinition>(
            StringComparer.Ordinal);

        if (!File.Exists(path))
        {
            issues.Add(new(
                "C0008",
                $"catálogo de diagnósticos não encontrado: {path}"));
            return definitions;
        }

        DiagnosticCatalog? catalog;
        try
        {
            string json = StrictUtf8.GetString(File.ReadAllBytes(path));
            catalog = JsonSerializer.Deserialize<DiagnosticCatalog>(
                json,
                JsonOptions);
        }
        catch (DecoderFallbackException exception)
        {
            issues.Add(new(
                "C0008",
                $"catálogo não é UTF-8 válido: {exception.Message}"));
            return definitions;
        }
        catch (JsonException exception)
        {
            issues.Add(new(
                "C0008",
                $"JSON inválido no catálogo: {exception.Message}"));
            return definitions;
        }

        if (catalog is null)
        {
            issues.Add(new("C0008", "catálogo de diagnósticos vazio."));
            return definitions;
        }

        if (catalog.SchemaVersion != 1
            || catalog.LanguageVersion != ProductInfo.LanguageVersion)
        {
            issues.Add(new(
                "C0009",
                "versão do catálogo de diagnósticos incompatível."));
        }

        foreach (DiagnosticDefinition definition in catalog.Diagnostics)
        {
            if (!DiagnosticCodeRegex().IsMatch(definition.Code))
            {
                issues.Add(new(
                    "C0041",
                    $"código de diagnóstico inválido: `{definition.Code}`."));
                continue;
            }

            if (!AllowedPhases.Contains(definition.Phase)
                || definition.Phase == "runtime")
            {
                issues.Add(new(
                    "C0042",
                    $"fase inválida para {definition.Code}: "
                    + $"`{definition.Phase}`."));
            }

            if (string.IsNullOrWhiteSpace(definition.Title))
            {
                issues.Add(new(
                    "C0043",
                    $"título ausente para {definition.Code}."));
            }

            if (!definitions.TryAdd(definition.Code, definition))
            {
                issues.Add(new(
                    "C0044",
                    $"diagnóstico duplicado: {definition.Code}."));
            }
        }

        return definitions;
    }

    private static void ValidateHeader(
        CorpusManifest manifest,
        ICollection<CorpusValidationIssue> issues)
    {
        if (manifest.SchemaVersion != 1)
        {
            issues.Add(new(
                "C0005",
                $"schemaVersion precisa ser 1; encontrado "
                + $"{manifest.SchemaVersion}."));
        }

        if (manifest.LanguageVersion != ProductInfo.LanguageVersion)
        {
            issues.Add(new(
                "C0006",
                $"languageVersion precisa ser {ProductInfo.LanguageVersion}; "
                + $"encontrado `{manifest.LanguageVersion}`."));
        }

        if (manifest.MinimumAccepted < 20 || manifest.MinimumRejected < 20)
        {
            issues.Add(new(
                "C0007",
                "os mínimos do corpus não podem ser inferiores a 20/20."));
        }
    }

    private static void ValidateCase(
        string root,
        CorpusCase testCase,
        ISet<string> ids,
        ISet<string> paths,
        ISet<string> listedSourcePaths,
        ICollection<CorpusValidationIssue> issues)
    {
        string? caseId = testCase.Id.Length == 0 ? null : testCase.Id;

        if (!CaseIdRegex().IsMatch(testCase.Id))
        {
            issues.Add(new(
                "C0010",
                "id deve seguir `accept-001` ou `reject-001`.",
                caseId));
        }

        if (!ids.Add(testCase.Id))
        {
            issues.Add(new("C0011", "id duplicado.", caseId));
        }

        if (string.IsNullOrWhiteSpace(testCase.Name)
            || !NameRegex().IsMatch(testCase.Name))
        {
            issues.Add(new(
                "C0012",
                "name deve usar snake_case ASCII.",
                caseId));
        }

        if (string.IsNullOrWhiteSpace(testCase.Description))
        {
            issues.Add(new("C0013", "description é obrigatória.", caseId));
        }

        if (!AllowedExpectations.Contains(testCase.Expect))
        {
            issues.Add(new(
                "C0014",
                $"expect inválido: `{testCase.Expect}`.",
                caseId));
        }

        if (!AllowedPhases.Contains(testCase.Phase))
        {
            issues.Add(new(
                "C0015",
                $"phase inválida: `{testCase.Phase}`.",
                caseId));
        }

        if (!AllowedModes.Contains(testCase.Mode))
        {
            issues.Add(new(
                "C0016",
                $"mode inválido: `{testCase.Mode}`.",
                caseId));
        }

        string expectedPrefix = testCase.Expect == "accept"
            ? "accept-"
            : "reject-";
        if (!testCase.Id.StartsWith(expectedPrefix, StringComparison.Ordinal))
        {
            issues.Add(new(
                "C0017",
                "id não corresponde à expectativa do caso.",
                caseId));
        }

        string expectedDirectory = testCase.Expect == "accept"
            ? "accepted/"
            : "rejected/";
        string normalizedRelative = testCase.Path.Replace('\\', '/');
        if (!normalizedRelative.StartsWith(
                expectedDirectory,
                StringComparison.Ordinal))
        {
            issues.Add(new(
                "C0018",
                $"path deve começar por `{expectedDirectory}`.",
                caseId));
        }

        if (!paths.Add(normalizedRelative))
        {
            issues.Add(new("C0019", "path duplicado.", caseId));
        }

        if (!TryResolveSource(
                root,
                normalizedRelative,
                out string? fullPath,
                out string? pathError))
        {
            issues.Add(new("C0020", pathError!, caseId));
            return;
        }

        listedSourcePaths.Add(fullPath!);
        ValidateSourceFile(fullPath!, testCase, issues);
        ValidateOracle(testCase, issues);
    }

    private static bool TryResolveSource(
        string root,
        string relativePath,
        out string? fullPath,
        out string? error)
    {
        fullPath = null;
        error = null;

        if (Path.IsPathRooted(relativePath)
            || !relativePath.EndsWith(".clarp", StringComparison.Ordinal))
        {
            error = "path precisa ser relativo e terminar em `.clarp`.";
            return false;
        }

        string rootWithSeparator = root.TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string candidate = Path.GetFullPath(
            Path.Combine(
                root,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));

        if (!candidate.StartsWith(
                rootWithSeparator,
                StringComparison.OrdinalIgnoreCase))
        {
            error = "path tenta sair da raiz do corpus.";
            return false;
        }

        if (!File.Exists(candidate))
        {
            error = $"fonte não encontrada: {relativePath}";
            return false;
        }

        fullPath = candidate;
        return true;
    }

    private static void ValidateSourceFile(
        string fullPath,
        CorpusCase testCase,
        ICollection<CorpusValidationIssue> issues)
    {
        byte[] bytes = File.ReadAllBytes(fullPath);
        if (bytes.Length >= 3
            && bytes[0] == 0xEF
            && bytes[1] == 0xBB
            && bytes[2] == 0xBF)
        {
            issues.Add(new(
                "C0021",
                "fixture canônica não deve conter BOM UTF-8.",
                testCase.Id));
        }

        string source;
        try
        {
            source = StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            issues.Add(new(
                "C0022",
                "fonte não é UTF-8 válida.",
                testCase.Id));
            return;
        }

        if (!source.EndsWith('\n'))
        {
            issues.Add(new(
                "C0023",
                "fonte precisa terminar com newline.",
                testCase.Id));
        }

        if (source.Contains('\r'))
        {
            issues.Add(new(
                "C0024",
                "fixtures canônicas devem usar LF, não CRLF.",
                testCase.Id));
        }

        if (source.Length == 0)
        {
            issues.Add(new("C0025", "fonte vazia.", testCase.Id));
        }

        if (testCase.Needle is { Length: > 0 }
            && !source.Contains(testCase.Needle, StringComparison.Ordinal))
        {
            issues.Add(new(
                "C0026",
                $"needle não aparece na fonte: `{testCase.Needle}`.",
                testCase.Id));
        }
    }

    private static void ValidateOracle(
        CorpusCase testCase,
        ICollection<CorpusValidationIssue> issues)
    {
        if (testCase.Features.Count == 0
            || testCase.Features.Any(string.IsNullOrWhiteSpace))
        {
            issues.Add(new(
                "C0030",
                "features precisa conter ao menos uma entrada válida.",
                testCase.Id));
        }

        if (testCase.Expect == "accept")
        {
            if (testCase.ExpectedDiagnostic is not null
                || testCase.Needle is not null)
            {
                issues.Add(new(
                    "C0031",
                    "caso aceito não pode declarar diagnóstico ou needle.",
                    testCase.Id));
            }

            if (testCase.Mode == "run" && testCase.ExpectedExit is null)
            {
                issues.Add(new(
                    "C0032",
                    "caso executável precisa de expectedExit.",
                    testCase.Id));
            }

            if (testCase.ExpectedExit is < 0 or > 255)
            {
                issues.Add(new(
                    "C0033",
                    "expectedExit precisa estar entre 0 e 255.",
                    testCase.Id));
            }

            return;
        }

        if (testCase.Mode != "check")
        {
            issues.Add(new(
                "C0034",
                "caso rejeitado precisa usar mode `check`.",
                testCase.Id));
        }

        if (testCase.ExpectedExit is not null
            || testCase.ExpectedStdout is not null
            || testCase.ExpectedStderr is not null)
        {
            issues.Add(new(
                "C0035",
                "caso rejeitado não pode possuir saída de execução.",
                testCase.Id));
        }

        if (testCase.ExpectedDiagnostic is null
            || !DiagnosticCodeRegex().IsMatch(testCase.ExpectedDiagnostic))
        {
            issues.Add(new(
                "C0036",
                "expectedDiagnostic ausente ou inválido.",
                testCase.Id));
        }

        if (string.IsNullOrEmpty(testCase.Needle))
        {
            issues.Add(new(
                "C0037",
                "caso rejeitado precisa de needle.",
                testCase.Id));
        }
    }

    private static void ValidateNoUnlistedSources(
        string root,
        ISet<string> listedSourcePaths,
        ICollection<CorpusValidationIssue> issues)
    {
        foreach (string sourcePath in Directory.EnumerateFiles(
                     root,
                     "*.clarp",
                     SearchOption.AllDirectories))
        {
            string fullPath = Path.GetFullPath(sourcePath);
            if (!listedSourcePaths.Contains(fullPath))
            {
                string relative = Path.GetRelativePath(root, fullPath)
                    .Replace('\\', '/');
                issues.Add(new(
                    "C0040",
                    $"fonte não listada no manifesto: {relative}"));
            }
        }
    }

    private static void ValidateDiagnosticCoverage(
        CorpusManifest manifest,
        IReadOnlyDictionary<string, DiagnosticDefinition> definitions,
        ICollection<CorpusValidationIssue> issues)
    {
        var used = new HashSet<string>(StringComparer.Ordinal);

        foreach (CorpusCase testCase in manifest.Cases.Where(
                     testCase => testCase.Expect == "reject"))
        {
            if (testCase.ExpectedDiagnostic is not { } code)
            {
                continue;
            }

            used.Add(code);
            if (!definitions.TryGetValue(code, out DiagnosticDefinition? item))
            {
                issues.Add(new(
                    "C0045",
                    $"diagnóstico `{code}` não existe no catálogo.",
                    testCase.Id));
                continue;
            }

            if (item.Phase != testCase.Phase)
            {
                issues.Add(new(
                    "C0046",
                    $"diagnóstico `{code}` pertence à fase `{item.Phase}`, "
                    + $"não `{testCase.Phase}`.",
                    testCase.Id));
            }
        }

        foreach (string code in definitions.Keys.Order(StringComparer.Ordinal))
        {
            if (!used.Contains(code))
            {
                issues.Add(new(
                    "C0047",
                    $"diagnóstico oficial sem caso de cobertura: {code}."));
            }
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = false,
        ReadCommentHandling = JsonCommentHandling.Disallow,
        AllowTrailingCommas = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    [GeneratedRegex(@"^(accept|reject)-\d{3}$", RegexOptions.CultureInvariant)]
    private static partial Regex CaseIdRegex();

    [GeneratedRegex(
        @"^[a-z][a-z0-9_]*$",
        RegexOptions.CultureInvariant)]
    private static partial Regex NameRegex();

    [GeneratedRegex(
        @"^[LPRTV]\d{4}$",
        RegexOptions.CultureInvariant)]
    private static partial Regex DiagnosticCodeRegex();
}
