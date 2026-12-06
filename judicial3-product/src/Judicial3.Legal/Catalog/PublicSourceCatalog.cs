using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Judicial3.Legal.Catalog;

public sealed record PublicSource(
    string Id,
    string Kind,
    string Name,
    string Url,
    string Text,
    string Provenance,
    string TextSha256,
    string EventDateApplicability,
    string? VerificationStatus = null,
    string? OfficialPageCrosscheck = null,
    string? RetrievedAt = null,
    string? SourceType = null,
    string? AuthorityLevel = null,
    string? IssuingAuthority = null,
    string? PublishedDate = null,
    string? EffectiveDate = null,
    string? ValidUntil = null,
    JsonElement? RelatedWorkflows = null,
    JsonElement? RelatedLegalElements = null,
    JsonElement? Supersedes = null);

/// <summary>
/// Loads the public official-source snapshot. Integrity is fail-closed: any text whose
/// SHA256 does not match its declared value rejects the whole file.
/// </summary>
public sealed class PublicSourceCatalog
{
    public const string ExpectedSchema = CatalogIntegrity.ExpectedSchema;

    private readonly Dictionary<string, PublicSource> sources;

    private PublicSourceCatalog(Dictionary<string, PublicSource> sources) => this.sources = sources;

    public int Count => sources.Count;

    public IReadOnlyDictionary<string, PublicSource> Sources => sources;

    public bool TryGet(string id, out PublicSource source) => sources.TryGetValue(id, out source!);

    public static PublicSourceCatalog LoadDirectory(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException($"Public knowledge directory not found: {directory}");

        var merged = new Dictionary<string, PublicSource>(StringComparer.Ordinal);
        var origins = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string path in Directory.EnumerateFiles(directory, "*.json", SearchOption.TopDirectoryOnly)
                     .OrderBy(path => path, StringComparer.Ordinal))
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
            if (!HasSchema(document.RootElement, ExpectedSchema))
                continue;

            try
            {
                CatalogIntegrity.Verify(document.RootElement, path);
            }
            catch (CatalogIntegrityException error)
            {
                throw new InvalidDataException($"{error.Code} in '{path}'.", error);
            }

            foreach (PublicSource source in ReadSources(document.RootElement, path))
            {
                if (merged.TryGetValue(source.Id, out PublicSource? existing))
                {
                    if (!WhitespaceEquivalent(existing, source))
                        throw new InvalidDataException(
                            $"Conflicting public source id '{source.Id}' between '{origins[source.Id]}' and '{path}'.");
                    continue;
                }

                merged.Add(source.Id, source);
                origins.Add(source.Id, path);
            }
        }

        return new PublicSourceCatalog(merged);
    }

    public static PublicSourceCatalog Parse(string json, string origin = "inline")
    {
        using JsonDocument document = JsonDocument.Parse(json);
        if (!HasSchema(document.RootElement, ExpectedSchema))
            throw new InvalidDataException($"'{origin}' is not a {ExpectedSchema} file.");

        try
        {
            CatalogIntegrity.Verify(document.RootElement, origin);
        }
        catch (CatalogIntegrityException error)
        {
            throw new InvalidDataException($"{error.Code} in '{origin}'.", error);
        }

        var parsed = new Dictionary<string, PublicSource>(StringComparer.Ordinal);
        foreach (PublicSource source in ReadSources(document.RootElement, origin))
        {
            if (!parsed.TryAdd(source.Id, source))
                throw new InvalidDataException($"Duplicate public source id '{source.Id}' in '{origin}'.");
        }

        return new PublicSourceCatalog(parsed);
    }

    public static string ComputeTextSha256(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();

    /// <summary>
    /// Cross-catalog duplicates are allowed only when they differ solely in whitespace;
    /// the canonical text is the same official article.
    /// </summary>
    private static bool WhitespaceEquivalent(PublicSource left, PublicSource right) =>
        string.Equals(left.Url, right.Url, StringComparison.Ordinal) &&
        string.Equals(NormalizeWhitespace(left.Text), NormalizeWhitespace(right.Text), StringComparison.Ordinal);

    private static string NormalizeWhitespace(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (char character in text)
        {
            if (!char.IsWhiteSpace(character))
                builder.Append(character);
        }

        return builder.ToString();
    }

    private static bool HasSchema(JsonElement root, string expected) =>
        root.ValueKind == JsonValueKind.Object &&
        root.TryGetProperty("schema", out JsonElement schema) &&
        schema.ValueKind == JsonValueKind.String &&
        string.Equals(schema.GetString(), expected, StringComparison.Ordinal);

    private static IEnumerable<PublicSource> ReadSources(JsonElement root, string origin)
    {
        if (!root.TryGetProperty("sources", out JsonElement array) || array.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"'{origin}' has no sources array.");

        foreach (JsonElement element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException($"'{origin}' contains a non-object source.");

            string id = RequiredString(element, "id", origin);
            string text = RequiredString(element, "text", origin);
            string declaredHash = RequiredString(element, "text_sha256", origin);
            string actualHash = ComputeTextSha256(text);
            if (!string.Equals(declaredHash, actualHash, StringComparison.Ordinal))
                throw new InvalidDataException($"SHA256 mismatch for public source '{id}' in '{origin}'.");

            yield return new PublicSource(
                id,
                RequiredString(element, "kind", origin),
                RequiredString(element, "name", origin),
                RequiredString(element, "url", origin),
                text,
                RequiredString(element, "provenance", origin),
                declaredHash,
                OptionalString(element, "event_date_applicability", origin) ?? "NOT_VERIFIED",
                OptionalString(element, "verification_status", origin),
                OptionalString(element, "official_page_crosscheck", origin),
                OptionalString(element, "retrieved_at", origin),
                OptionalString(element, "source_type", origin),
                OptionalString(element, "authority_level", origin),
                OptionalString(element, "issuing_authority", origin),
                OptionalString(element, "published_date", origin),
                OptionalString(element, "effective_date", origin),
                OptionalString(element, "valid_until", origin),
                OptionalStringArray(element, "related_workflows", origin),
                OptionalStringArray(element, "related_legal_elements", origin),
                OptionalStringArray(element, "supersedes", origin));
        }
    }

    private static string? OptionalString(JsonElement element, string name, string origin)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.String)
            throw new InvalidDataException($"'{origin}' field '{name}' is not a string.");
        return string.IsNullOrWhiteSpace(value.GetString()) ? null : value.GetString();
    }

    private static JsonElement? OptionalStringArray(JsonElement element, string name, string origin)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException($"'{origin}' field '{name}' is not an array.");
        return value.Clone();
    }

    private static string RequiredString(JsonElement element, string name, string origin)
    {
        if (!element.TryGetProperty(name, out JsonElement value) ||
            value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
        {
            throw new InvalidDataException($"'{origin}' is missing string field '{name}'.");
        }

        return value.GetString()!;
    }
}