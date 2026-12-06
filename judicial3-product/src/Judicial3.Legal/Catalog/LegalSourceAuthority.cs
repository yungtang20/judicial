using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Judicial3.Legal.Catalog;

public static class LegalRawSnapshotStatus
{
    public const string Verified = "VERIFIED";
    public const string Absent = "RAW_SNAPSHOT_ABSENT";
    public const string Mismatch = "RAW_SNAPSHOT_MISMATCH";
}

public sealed record LegalManifestSnapshot(
    string SnapshotId,
    string Path,
    string ExpectedSha256,
    string Status);

public sealed record LegalManifestArticle(
    string ArticleKey,
    string LawName,
    string ArticleNumber,
    int? Paragraph,
    int ParagraphCount,
    string? CitedAs,
    string VersionDateIso,
    string TextSha256,
    string SnapshotId,
    string RawSnapshotStatus);

/// <summary>Single manifest parser for Legal and Ai adapters, including deployed raw snapshot verification.</summary>
public sealed class LegalSourceAuthority
{
    private LegalSourceAuthority(
        IReadOnlyDictionary<string, LegalManifestArticle> articles,
        IReadOnlyDictionary<string, LegalManifestSnapshot> snapshots)
    {
        Articles = articles;
        Snapshots = snapshots;
    }

    public IReadOnlyDictionary<string, LegalManifestArticle> Articles { get; }
    public IReadOnlyDictionary<string, LegalManifestSnapshot> Snapshots { get; }
    public int VerifiedArticleCount => Articles.Count;

    public static LegalSourceAuthority LoadFromFile(string path, string? manifestDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string fullPath = Path.GetFullPath(path);
        return Parse(File.ReadAllText(fullPath), manifestDirectory ?? Path.GetDirectoryName(fullPath)!);
    }

    public static LegalSourceAuthority Parse(string json, string? manifestDirectory = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        using var document = JsonDocument.Parse(json);
        if (!document.RootElement.TryGetProperty("articles", out JsonElement articlesElement) ||
            articlesElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Legal source manifest has no articles array.");

        var snapshots = ReadSnapshots(document.RootElement, manifestDirectory);
        var articles = new Dictionary<string, LegalManifestArticle>(StringComparer.Ordinal);
        foreach (JsonElement article in articlesElement.EnumerateArray())
        {
            if (article.ValueKind != JsonValueKind.Object) continue;
            if (!article.TryGetProperty("status", out JsonElement status) || status.GetString() != "VERIFIED") continue;
            string articleKey = RequiredString(article, "articleKey");
            string lawName = RequiredString(article, "lawName");
            string articleNumber = RequiredString(article, "articleNumber");
            string? citedAs = OptionalString(article, "citedAs");
            string version = RequiredString(article, "lawVersionDateISO");
            string textSha256 = RequiredString(article, "textSha256");
            string snapshotId = RequiredString(article, "snapshotId");
            string text = RequiredString(article, "text");
            string computedHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
            if (!string.Equals(computedHash, textSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Legal article '{articleKey}' has an invalid textSha256.");
            int? paragraph = article.TryGetProperty("paragraph", out JsonElement paragraphElement) &&
                paragraphElement.ValueKind == JsonValueKind.Number && paragraphElement.TryGetInt32(out int value) ? value : null;
            int paragraphCount = article.TryGetProperty("paragraphCount", out JsonElement countElement) &&
                countElement.ValueKind == JsonValueKind.Number && countElement.TryGetInt32(out int count) ? count : 0;
            string rawStatus = snapshots.TryGetValue(snapshotId, out LegalManifestSnapshot? snapshot)
                ? snapshot.Status : LegalRawSnapshotStatus.Absent;
            if (!articles.TryAdd(articleKey, new LegalManifestArticle(
                articleKey, lawName, articleNumber, paragraph, paragraphCount, citedAs,
                version, textSha256, snapshotId, rawStatus)))
                throw new InvalidDataException($"Duplicate legal article key '{articleKey}'.");
        }

        return new LegalSourceAuthority(articles, snapshots);
    }

    private static IReadOnlyDictionary<string, LegalManifestSnapshot> ReadSnapshots(
        JsonElement root, string? manifestDirectory)
    {
        var snapshots = new Dictionary<string, LegalManifestSnapshot>(StringComparer.Ordinal);
        if (!root.TryGetProperty("snapshots", out JsonElement array) || array.ValueKind != JsonValueKind.Array)
            return snapshots;
        foreach (JsonElement element in array.EnumerateArray())
        {
            if (element.ValueKind != JsonValueKind.Object) continue;
            string id = RequiredString(element, "id");
            string relativePath = RequiredString(element, "path");
            string expectedHash = RequiredString(element, "sha256");
            string status = LegalRawSnapshotStatus.Absent;
            if (manifestDirectory is not null)
            {
                string relativeToManifest = relativePath.StartsWith("evaluation/legal-sources/", StringComparison.Ordinal)
                    ? relativePath["evaluation/legal-sources/".Length..] : relativePath;
                string fullPath = Path.GetFullPath(Path.Combine(manifestDirectory, relativeToManifest));
                if (File.Exists(fullPath))
                {
                    string actualHash = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fullPath))).ToLowerInvariant();
                    status = string.Equals(actualHash, expectedHash, StringComparison.OrdinalIgnoreCase)
                        ? LegalRawSnapshotStatus.Verified : LegalRawSnapshotStatus.Mismatch;
                }
            }
            if (!snapshots.TryAdd(id, new LegalManifestSnapshot(id, relativePath, expectedHash, status)))
                throw new InvalidDataException($"Duplicate legal snapshot id '{id}'.");
        }
        return snapshots;
    }

    private static string RequiredString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out JsonElement value) || value.ValueKind != JsonValueKind.String ||
            string.IsNullOrWhiteSpace(value.GetString()))
            throw new InvalidDataException($"Legal source manifest is missing '{name}'.");
        return value.GetString()!;
    }

    private static string? OptionalString(JsonElement element, string name) =>
        element.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String &&
        !string.IsNullOrWhiteSpace(value.GetString()) ? value.GetString() : null;
}
