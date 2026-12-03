using System.Text.Json;
using System.Text.RegularExpressions;

namespace Judicial3.Legal.Catalog;

/// <summary>Raised when a public-source catalog violates the research snapshot contract.</summary>
public sealed class CatalogIntegrityException : Exception
{
    public CatalogIntegrityException(string code) : base(code) => Code = code;

    public string Code { get; }
}

/// <summary>
/// Parity port of datasys <c>knowledge/catalog_integrity.py</c>. A catalog is accepted
/// only when identity, kind, URL host, pcode and text hash are mutually consistent.
/// </summary>
public static partial class CatalogIntegrity
{
    public const string ExpectedSchema = "lst-public-research-sources/v1";
    public const string ExpectedScope = "RESEARCH_ONLY_NOT_LEGAL_REVIEWED";

    private static readonly string[] RequiredTopLevelKeys =
    [
        "schema",
        "scope",
        "observed_at_local_date",
        "catalog_updated_on",
        "history_and_effective_dates",
        "sources"
    ];

    private static readonly string[] RequiredEntryKeys =
    [
        "id",
        "kind",
        "name",
        "url",
        "text",
        "provenance",
        "text_sha256"
    ];

    private static readonly Dictionary<string, string> KindHosts = new(StringComparer.Ordinal)
    {
        ["STATUTE"] = "law.moj.gov.tw",
        ["JUDGMENT_EXCERPT"] = "judgment.judicial.gov.tw",
        ["AGENCY_INTERPRETATION"] = "mojlaw.moj.gov.tw"
    };

    [GeneratedRegex(@"\A([A-Z][0-9]{7})(?::[0-9]{4}-[0-9]{2}-[0-9]{2})?:[0-9]+(?:-[0-9]+)?\z", RegexOptions.CultureInvariant)]
    private static partial Regex PcodeSourceId();

    public static int VerifyFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        return Verify(document.RootElement, path);
    }

    /// <summary>Returns the number of verified source rows.</summary>
    public static int Verify(JsonElement document, string origin = "inline")
    {
        if (document.ValueKind != JsonValueKind.Object)
            throw new CatalogIntegrityException("INVALID_CATALOG_TOP_LEVEL");

        foreach (string key in RequiredTopLevelKeys)
        {
            if (!document.TryGetProperty(key, out _))
                throw new CatalogIntegrityException("INVALID_CATALOG_TOP_LEVEL");
        }

        if (!string.Equals(GetString(document, "schema"), ExpectedSchema, StringComparison.Ordinal) ||
            !string.Equals(GetString(document, "scope"), ExpectedScope, StringComparison.Ordinal))
        {
            throw new CatalogIntegrityException("INVALID_CATALOG_HEADER");
        }

        if (!document.TryGetProperty("sources", out JsonElement sources) ||
            sources.ValueKind != JsonValueKind.Array ||
            sources.GetArrayLength() == 0)
        {
            throw new CatalogIntegrityException("EMPTY_CATALOG");
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int count = 0;
        foreach (JsonElement entry in sources.EnumerateArray())
        {
            VerifyEntry(entry, seen);
            count++;
        }

        return count;
    }

    private static void VerifyEntry(JsonElement entry, HashSet<string> seen)
    {
        if (entry.ValueKind != JsonValueKind.Object)
            throw new CatalogIntegrityException("INVALID_SOURCE_ENTRY");

        foreach (string key in RequiredEntryKeys)
        {
            if (!entry.TryGetProperty(key, out _))
                throw new CatalogIntegrityException("INVALID_SOURCE_ENTRY");
        }

        string? id = GetString(entry, "id");
        if (string.IsNullOrEmpty(id) || id.Any(char.IsWhiteSpace))
            throw new CatalogIntegrityException("INVALID_SOURCE_ID");
        if (!seen.Add(id))
            throw new CatalogIntegrityException("DUPLICATE_SOURCE_ID");

        string? kind = GetString(entry, "kind");
        if (kind is null || !KindHosts.TryGetValue(kind, out string? expectedHost))
            throw new CatalogIntegrityException("INVALID_SOURCE_KIND");

        string? text = GetString(entry, "text");
        if (string.IsNullOrWhiteSpace(text))
            throw new CatalogIntegrityException("EMPTY_SOURCE_TEXT");

        string? declaredHash = GetString(entry, "text_sha256");
        if (declaredHash is null ||
            !string.Equals(PublicSourceCatalog.ComputeTextSha256(text), declaredHash, StringComparison.Ordinal))
        {
            throw new CatalogIntegrityException("SOURCE_TEXT_HASH_MISMATCH");
        }

        foreach (string field in new[] { "name", "provenance" })
        {
            if (string.IsNullOrWhiteSpace(GetString(entry, field)))
                throw new CatalogIntegrityException("INVALID_SOURCE_ENTRY");
        }

        string? url = GetString(entry, "url");
        if (url is null ||
            !Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ||
            !string.Equals(uri.Scheme, "https", StringComparison.Ordinal) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.Equals(uri.Authority, expectedHost, StringComparison.OrdinalIgnoreCase))
        {
            throw new CatalogIntegrityException("INVALID_SOURCE_URL");
        }

        if (kind == "STATUTE")
        {
            Match match = PcodeSourceId().Match(id);
            if (!match.Success)
                throw new CatalogIntegrityException("INVALID_SOURCE_ID");

            IReadOnlyList<string> pcodes = QueryValues(uri, "pcode");
            if (pcodes.Count != 1 || !string.Equals(pcodes[0], match.Groups[1].Value, StringComparison.Ordinal))
                throw new CatalogIntegrityException("SOURCE_URL_PCODE_MISMATCH");
        }

        if (entry.TryGetProperty("event_date_applicability", out JsonElement applicability))
        {
            bool accepted = applicability.ValueKind == JsonValueKind.Null ||
                            (applicability.ValueKind == JsonValueKind.String &&
                             string.Equals(applicability.GetString(), "NOT_VERIFIED", StringComparison.Ordinal));
            if (!accepted)
                throw new CatalogIntegrityException("INVALID_EVENT_DATE_APPLICABILITY");
        }
    }

    private static IReadOnlyList<string> QueryValues(Uri uri, string key)
    {
        var values = new List<string>();
        string query = uri.Query;
        if (query.StartsWith('?'))
            query = query[1..];
        if (query.Length == 0)
            return values;

        foreach (string pair in query.Split('&'))
        {
            if (pair.Length == 0)
                continue;

            int separator = pair.IndexOf('=');
            string name = DecodeQueryComponent(separator < 0 ? pair : pair[..separator]);
            string value = separator < 0 ? string.Empty : DecodeQueryComponent(pair[(separator + 1)..]);
            if (value.Length == 0)
                continue;
            if (string.Equals(name, key, StringComparison.Ordinal))
                values.Add(value);
        }

        return values;
    }

    private static string DecodeQueryComponent(string value) =>
        Uri.UnescapeDataString(value.Replace('+', ' '));

    private static string? GetString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}