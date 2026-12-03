using System.Security.Cryptography;
using System.Text.Json;
using Judicial3.Legal.Coverage;

namespace Judicial3.Legal.Catalog;

public sealed record ProvenanceMismatch(string Path, string Detail);

public sealed class ProvenanceReport
{
    public ProvenanceReport(
        int catalogCount,
        int sourceRows,
        IReadOnlyList<string> sourceIds,
        IReadOnlyList<ProvenanceMismatch> mismatches)
    {
        CatalogCount = catalogCount;
        SourceRows = sourceRows;
        SourceIds = sourceIds;
        Mismatches = mismatches;
    }

    public int CatalogCount { get; }

    public int SourceRows { get; }

    public IReadOnlyList<string> SourceIds { get; }

    public IReadOnlyList<ProvenanceMismatch> Mismatches { get; }

    public bool IsConsistent => Mismatches.Count == 0;
}

/// <summary>
/// Parity port of the PROVENANCE check in LEGAL_AGENT_PLAN §9.1: published file hashes,
/// declared source counts, coverage-map hash and every cited basis must resolve.
/// </summary>
public static class ProvenanceIntegrity
{
    public const string ExpectedSchema = "lsk-public-knowledge-provenance/v1";

    public static string ComputeFileSha256(string path) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

    public static ProvenanceReport Verify(string skillRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(skillRoot);

        string publicRoot = Path.Combine(skillRoot, "knowledge", "public");
        var mismatches = new List<ProvenanceMismatch>();
        var sourceIds = new HashSet<string>(StringComparer.Ordinal);
        int catalogCount = 0;
        int sourceRows = 0;

        string provenancePath = Path.Combine(publicRoot, "PROVENANCE.json");
        if (!File.Exists(provenancePath))
        {
            mismatches.Add(new ProvenanceMismatch("PROVENANCE.json", "missing"));
            return new ProvenanceReport(0, 0, Array.Empty<string>(), mismatches);
        }

        JsonDocument provenance = JsonDocument.Parse(File.ReadAllText(provenancePath));
        using (provenance)
        {
            JsonElement root = provenance.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schema", out JsonElement schema) ||
                schema.ValueKind != JsonValueKind.String ||
                !string.Equals(schema.GetString(), ExpectedSchema, StringComparison.Ordinal))
            {
                mismatches.Add(new ProvenanceMismatch("PROVENANCE.json", $"schema is not {ExpectedSchema}"));
            }

            if (!root.TryGetProperty("files", out JsonElement files) || files.ValueKind != JsonValueKind.Object)
            {
                mismatches.Add(new ProvenanceMismatch("PROVENANCE.json", "missing files object"));
                files = default;
            }

            foreach (string path in Directory
                         .EnumerateFiles(publicRoot, "*_public_sources.json", SearchOption.TopDirectoryOnly)
                         .OrderBy(path => path, StringComparer.Ordinal))
            {
                catalogCount++;
                string name = Path.GetFileName(path);
                try
                {
                    int rows = CatalogIntegrity.VerifyFile(path);
                    sourceRows += rows;
                    foreach (string id in ReadSourceIds(path))
                        sourceIds.Add(id);
                    CheckDeclaredFile(files, name, path, rows, "sources", mismatches);
                }
                catch (Exception error) when (error is InvalidDataException or JsonException)
                {
                    mismatches.Add(new ProvenanceMismatch(name, error.Message));
                }
            }

            string coveragePath = Path.Combine(publicRoot, "police_coverage_map.json");
            if (!File.Exists(coveragePath))
            {
                mismatches.Add(new ProvenanceMismatch("police_coverage_map.json", "missing"));
            }
            else
            {
                try
                {
                    PoliceCoverageMap map = PoliceCoverageMap.LoadFromFile(coveragePath);
                    if (TryGetFileMeta(files, "police_coverage_map.json", mismatches, out JsonElement coverageMeta))
                    {
                        CheckDeclaredHash(coverageMeta, "police_coverage_map.json", coveragePath, mismatches);

                        int provided = map.Items.Values.Count(item =>
                            item.Status == PoliceCoverageMap.ProvidedStatus);
                        int pending = map.Items.Values.Count(item =>
                            item.Status == PoliceCoverageMap.PendingStatus);
                        CheckDeclaredCount(coverageMeta, "police_coverage_map.json", "items", map.Items.Count, mismatches);
                        CheckDeclaredCount(coverageMeta, "police_coverage_map.json", "provided", provided, mismatches);
                        CheckDeclaredCount(coverageMeta, "police_coverage_map.json", "pending", pending, mismatches);
                    }

                    foreach (CoverageItem item in map.AllItems)
                    {
                        foreach (string basis in item.LegalBasis)
                        {
                            if (!sourceIds.Contains(basis))
                                mismatches.Add(new ProvenanceMismatch(item.Id, $"unknown legal_basis '{basis}'"));
                        }
                    }
                }
                catch (Exception error) when (error is InvalidDataException or JsonException)
                {
                    mismatches.Add(new ProvenanceMismatch("police_coverage_map.json", error.Message));
                }
            }
        }

        return new ProvenanceReport(
            catalogCount,
            sourceRows,
            sourceIds.OrderBy(id => id, StringComparer.Ordinal).ToArray(),
            mismatches);
    }

    private static IEnumerable<string> ReadSourceIds(string path)
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
        foreach (JsonElement source in document.RootElement.GetProperty("sources").EnumerateArray())
            yield return source.GetProperty("id").GetString()!;
    }

    private static void CheckDeclaredFile(
        JsonElement files,
        string name,
        string path,
        int actualCount,
        string countField,
        List<ProvenanceMismatch> mismatches)
    {
        if (!TryGetFileMeta(files, name, mismatches, out JsonElement meta))
            return;

        CheckDeclaredHash(meta, name, path, mismatches);
        CheckDeclaredCount(meta, name, countField, actualCount, mismatches);
    }

    private static bool TryGetFileMeta(
        JsonElement files,
        string name,
        List<ProvenanceMismatch> mismatches,
        out JsonElement meta)
    {
        meta = default;
        if (files.ValueKind != JsonValueKind.Object || !files.TryGetProperty(name, out meta))
        {
            mismatches.Add(new ProvenanceMismatch(name, "not listed in PROVENANCE files"));
            return false;
        }

        return true;
    }

    private static void CheckDeclaredHash(
        JsonElement meta,
        string name,
        string path,
        List<ProvenanceMismatch> mismatches)
    {
        string actual = ComputeFileSha256(path);
        if (!meta.TryGetProperty("sha256", out JsonElement declared) ||
            declared.ValueKind != JsonValueKind.String ||
            !string.Equals(declared.GetString(), actual, StringComparison.Ordinal))
        {
            mismatches.Add(new ProvenanceMismatch(name, "sha256 mismatch"));
        }
    }

    private static void CheckDeclaredCount(
        JsonElement meta,
        string name,
        string field,
        int actual,
        List<ProvenanceMismatch> mismatches)
    {
        if (!meta.TryGetProperty(field, out JsonElement declared) ||
            declared.ValueKind != JsonValueKind.Number ||
            !declared.TryGetInt32(out int expected))
        {
            mismatches.Add(new ProvenanceMismatch(name, $"missing {field} count"));
            return;
        }

        if (expected != actual)
            mismatches.Add(new ProvenanceMismatch(name, $"{field} declared {expected}, actual {actual}"));
    }
}