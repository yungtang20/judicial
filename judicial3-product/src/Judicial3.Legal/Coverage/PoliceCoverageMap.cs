using System.Text.Json;
using Judicial3.Legal.Catalog;

namespace Judicial3.Legal.Coverage;

public sealed record CoverageItem(
    string Id,
    string Status,
    IReadOnlyList<string> LegalBasis,
    string? BasisNote,
    IReadOnlyList<string> OpenQuestions);

public sealed record CoverageSummary(
    int Total,
    int Provided,
    int Pending,
    int AdditionalAreas,
    IReadOnlyList<string> PendingIds);

/// <summary>
/// Police process coverage map. A PROVIDED item must cite at least one public source;
/// anything unproven stays PENDING rather than being inferred.
/// </summary>
public sealed class PoliceCoverageMap
{
    public const string ExpectedSchema = "lst-police-coverage-map/v1";
    public const string ExpectedScope = "RESEARCH_ONLY_NOT_LEGAL_REVIEWED";
    public const string ProvidedStatus = "PROVIDED";
    public const string PendingStatus = "PENDING";
    private const int MaxFieldLength = 300;

    private static readonly HashSet<string> AllowedEntryKeys = new(StringComparer.Ordinal)
    {
        "status",
        "legal_basis",
        "basis_note",
        "open_questions"
    };

    private readonly Dictionary<string, CoverageItem> items;
    private readonly Dictionary<string, CoverageItem> additionalAreas;

    private PoliceCoverageMap(
        Dictionary<string, CoverageItem> items,
        Dictionary<string, CoverageItem> additionalAreas)
    {
        this.items = items;
        this.additionalAreas = additionalAreas;
    }

    public int Count => items.Count + additionalAreas.Count;

    public IReadOnlyDictionary<string, CoverageItem> Items => items;

    public IReadOnlyDictionary<string, CoverageItem> AdditionalAreas => additionalAreas;

    public IEnumerable<CoverageItem> AllItems => items.Values.Concat(additionalAreas.Values);

    public static PoliceCoverageMap LoadFromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return Parse(File.ReadAllText(path), path);
    }

    public static PoliceCoverageMap Parse(string json, string origin = "inline")
    {
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("schema", out JsonElement schema) ||
            schema.ValueKind != JsonValueKind.String ||
            !string.Equals(schema.GetString(), ExpectedSchema, StringComparison.Ordinal) ||
            !root.TryGetProperty("scope", out JsonElement scope) ||
            scope.ValueKind != JsonValueKind.String ||
            !string.Equals(scope.GetString(), ExpectedScope, StringComparison.Ordinal))
        {
            throw new InvalidDataException($"'{origin}' is not a {ExpectedSchema} file with scope '{ExpectedScope}'.");
        }

        if (!root.TryGetProperty("updated_on", out _))
            throw new InvalidDataException($"'{origin}' is missing 'updated_on'.");

        if (!root.TryGetProperty("items", out JsonElement itemsElement) || itemsElement.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"'{origin}' has no items object.");

        if (!root.TryGetProperty("additional_areas", out JsonElement areasElement) ||
            areasElement.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException($"'{origin}' has no additional_areas object.");
        }

        var seen = new Dictionary<string, CoverageItem>(StringComparer.Ordinal);
        var parsed = new Dictionary<string, CoverageItem>(StringComparer.Ordinal);
        ReadGroup(itemsElement, seen, parsed, origin);
        var areas = new Dictionary<string, CoverageItem>(StringComparer.Ordinal);
        ReadGroup(areasElement, seen, areas, origin);

        return new PoliceCoverageMap(parsed, areas);
    }

    public CoverageSummary Summarize()
    {
        string[] pending = AllItems
            .Where(item => item.Status == PendingStatus)
            .Select(item => item.Id)
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        int provided = AllItems.Count(item => item.Status == ProvidedStatus);
        return new CoverageSummary(Count, provided, pending.Length, additionalAreas.Count, pending);
    }

    public IReadOnlyList<string> FindMissingLegalBasis(PublicSourceCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return AllItems
            .SelectMany(item => item.LegalBasis.Select(id => (Item: item.Id, Source: id)))
            .Where(pair => !catalog.Sources.ContainsKey(pair.Source))
            .Select(pair => $"{pair.Item}->{pair.Source}")
            .OrderBy(value => value, StringComparer.Ordinal)
            .ToArray();
    }

    public void Validate(PublicSourceCatalog catalog)
    {
        IReadOnlyList<string> missing = FindMissingLegalBasis(catalog);
        if (missing.Count > 0)
            throw new InvalidDataException($"Coverage map cites unknown public sources: {string.Join(", ", missing)}");
    }

    private static void ReadGroup(
        JsonElement group,
        Dictionary<string, CoverageItem> seen,
        Dictionary<string, CoverageItem> target,
        string origin)
    {
        foreach (JsonProperty property in group.EnumerateObject())
        {
            CoverageItem item = ParseEntry(property.Name, property.Value, origin);
            if (!seen.TryAdd(item.Id, item))
                throw new InvalidDataException($"'{origin}' has duplicate item '{item.Id}'.");
            target.Add(item.Id, item);
        }
    }

    private static CoverageItem ParseEntry(string id, JsonElement entry, string origin)
    {
        if (entry.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException($"'{origin}' item '{id}' is not an object.");

        foreach (JsonProperty property in entry.EnumerateObject())
        {
            if (!AllowedEntryKeys.Contains(property.Name))
                throw new InvalidDataException($"'{origin}' item '{id}' has unsupported field '{property.Name}'.");
        }

        string status = RequiredString(entry, "status", id, origin);
        if (status is not (ProvidedStatus or PendingStatus))
            throw new InvalidDataException($"'{origin}' item '{id}' has unsupported status '{status}'.");

        IReadOnlyList<string> legalBasis = ReadStringArray(entry, "legal_basis", id, origin);
        if (status == PendingStatus && legalBasis.Count > 0)
            throw new InvalidDataException($"'{origin}' item '{id}' is PENDING but cites legal_basis.");
        if (status == ProvidedStatus && legalBasis.Count == 0)
            throw new InvalidDataException($"'{origin}' item '{id}' is PROVIDED without legal_basis.");
        if (legalBasis.Distinct(StringComparer.Ordinal).Count() != legalBasis.Count)
            throw new InvalidDataException($"'{origin}' item '{id}' has duplicate legal_basis entries.");

        string? basisNote = OptionalString(entry, "basis_note", id, origin);
        if (basisNote is not null && basisNote.Length > MaxFieldLength)
            throw new InvalidDataException($"'{origin}' item '{id}' has a basis_note longer than {MaxFieldLength}.");

        IReadOnlyList<string> openQuestions = ReadStringArray(entry, "open_questions", id, origin);
        foreach (string question in openQuestions)
        {
            if (question.Length > MaxFieldLength)
                throw new InvalidDataException($"'{origin}' item '{id}' has an open_questions entry longer than {MaxFieldLength}.");
        }

        return new CoverageItem(id, status, legalBasis, basisNote, openQuestions);
    }

    private static string RequiredString(JsonElement element, string name, string id, string origin)
    {
        if (!element.TryGetProperty(name, out JsonElement value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new InvalidDataException($"'{origin}' item '{id}' is missing string field '{name}'.");
        }

        return value.GetString()!;
    }

    private static string? OptionalString(JsonElement element, string name, string id, string origin)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
            return null;
        if (value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new InvalidDataException($"'{origin}' item '{id}' field '{name}' is not a string.");
        return value.GetString();
    }

    private static IReadOnlyList<string> ReadStringArray(JsonElement element, string name, string id, string origin)
    {
        if (!element.TryGetProperty(name, out JsonElement value))
            return Array.Empty<string>();
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"'{origin}' item '{id}' field '{name}' is not an array.");

        var values = new List<string>();
        foreach (JsonElement entry in value.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(entry.GetString()))
                throw new InvalidDataException($"'{origin}' item '{id}' field '{name}' has a non-string entry.");
            values.Add(entry.GetString()!);
        }

        return values;
    }
}