using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Judicial3.Legal;
using Judicial3.Legal.Catalog;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class CatalogIntegrityTests
{
    [Fact]
    public void All_public_catalogs_pass_integrity_rules()
    {
        LegalSkillLayout layout = LegalSkillLayout.Resolve();
        string[] files = Directory
            .EnumerateFiles(layout.PublicKnowledgeRoot, "*_public_sources.json", SearchOption.TopDirectoryOnly)
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(8, files.Length);
        int rows = files.Sum(CatalogIntegrity.VerifyFile);
        Assert.True(rows > 0);
    }

    [Fact]
    public void Cross_catalog_ids_have_consistent_kind_and_text()
    {
        LegalSkillLayout layout = LegalSkillLayout.Resolve();
        var seen = new Dictionary<string, (string Kind, string Text)>(StringComparer.Ordinal);
        int rows = 0;

        foreach (string path in Directory.EnumerateFiles(
                     layout.PublicKnowledgeRoot, "*_public_sources.json", SearchOption.TopDirectoryOnly))
        {
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(path));
            foreach (JsonElement source in document.RootElement.GetProperty("sources").EnumerateArray())
            {
                string id = source.GetProperty("id").GetString()!;
                var identity = (
                    Kind: source.GetProperty("kind").GetString()!,
                    Text: Regex.Replace(source.GetProperty("text").GetString()!, @"\s+", string.Empty));

                if (seen.TryGetValue(id, out (string Kind, string Text) previous))
                    Assert.Equal(previous, identity);
                else
                    seen.Add(id, identity);
                rows++;
            }
        }

        Assert.True(seen.Count > 0);
        Assert.True(seen.Count <= rows);
    }

    [Theory]
    [InlineData("tampered-text", "SOURCE_TEXT_HASH_MISMATCH")]
    [InlineData("zero-hash", "SOURCE_TEXT_HASH_MISMATCH")]
    [InlineData("mismatched-pcode", "SOURCE_URL_PCODE_MISMATCH")]
    [InlineData("invalid-id", "INVALID_SOURCE_ID")]
    [InlineData("duplicate", "DUPLICATE_SOURCE_ID")]
    [InlineData("missing-provenance", "INVALID_SOURCE_ENTRY")]
    [InlineData("invalid-applicability", "INVALID_EVENT_DATE_APPLICABILITY")]
    [InlineData("invalid-kind", "INVALID_SOURCE_KIND")]
    [InlineData("insecure-url", "INVALID_SOURCE_URL")]
    [InlineData("invalid-header", "INVALID_CATALOG_HEADER")]
    [InlineData("empty-sources", "EMPTY_CATALOG")]
    [InlineData("missing-sources", "INVALID_CATALOG_TOP_LEVEL")]
    public void Malformed_catalogs_are_rejected(string mutation, string expectedCode)
    {
        JsonObject root = BaseDocument();
        Mutate(root, mutation);

        using JsonDocument document = JsonDocument.Parse(root.ToJsonString());
        CatalogIntegrityException error = Assert.Throws<CatalogIntegrityException>(
            () => CatalogIntegrity.Verify(document.RootElement, mutation));

        Assert.Equal(expectedCode, error.Code);
    }

    private static JsonObject BaseDocument()
    {
        const string text = "扣押，應制作收據。";
        return new JsonObject
        {
            ["schema"] = CatalogIntegrity.ExpectedSchema,
            ["scope"] = CatalogIntegrity.ExpectedScope,
            ["observed_at_local_date"] = "2026-11-28",
            ["catalog_updated_on"] = "2026-11-28",
            ["history_and_effective_dates"] = "PARTIAL_NOT_SUFFICIENT_FOR_EVENT_TIME_APPLICABILITY",
            ["sources"] = new JsonArray
            {
                new JsonObject
                {
                    ["id"] = "C0010001:242",
                    ["kind"] = "STATUTE",
                    ["name"] = "刑事訴訟法第242條",
                    ["url"] = "https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=242",
                    ["text"] = text,
                    ["provenance"] = "SYNTHETIC_TEST",
                    ["event_date_applicability"] = "NOT_VERIFIED",
                    ["text_sha256"] = PublicSourceCatalog.ComputeTextSha256(text)
                }
            }
        };
    }

    private static void Mutate(JsonObject root, string mutation)
    {
        JsonArray sources = root["sources"]!.AsArray();
        JsonObject source = sources[0]!.AsObject();
        switch (mutation)
        {
            case "tampered-text":
                source["text"] = "改寫後文字";
                break;
            case "zero-hash":
                source["text_sha256"] = new string('0', 64);
                break;
            case "mismatched-pcode":
                source["id"] = "D0080226:242";
                break;
            case "invalid-id":
                source["id"] = "not-an-article";
                break;
            case "duplicate":
                sources.Add(source.DeepClone());
                break;
            case "missing-provenance":
                source.Remove("provenance");
                break;
            case "invalid-applicability":
                source["event_date_applicability"] = "VERIFIED";
                break;
            case "invalid-kind":
                source["kind"] = "OPINION";
                break;
            case "insecure-url":
                source["url"] = "http://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=242";
                break;
            case "invalid-header":
                root["schema"] = "other";
                break;
            case "empty-sources":
                root["sources"] = new JsonArray();
                break;
            case "missing-sources":
                root.Remove("sources");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mutation), mutation, "Unknown mutation.");
        }
    }
}