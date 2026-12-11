using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Judicial3.Legal;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Police;
using Judicial3.Legal.Sources;
using Xunit;

namespace Judicial3.Legal.Tests;

/// <summary>
/// 警權與警政程序的條文引註必須能回指公開快照。引註文字只接受目錄內的原文子字串，
/// 未納入目錄的條號必須落在明列的已知缺口內，避免畫面上出現自創或拼貼的條文。
/// </summary>
public sealed class PoliceCatalogCrossCheckTests
{
    private static string FixturePublicDir() =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "public-catalog");
    private static Dictionary<string, string> LoadTexts(string fileName)
    {
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(FixturePublicDir(), fileName)));
        return document.RootElement.GetProperty("sources").EnumerateArray()
            .ToDictionary(
                source => source.GetProperty("id").GetString()!,
                source => source.GetProperty("text").GetString()!,
                StringComparer.Ordinal);
    }

    private static string Compact(string text) => Regex.Replace(text, @"\s+", string.Empty);

    [Fact]
    public void Powers_screen_hashes_quotes_and_anchors_come_from_the_public_catalog()
    {
        Dictionary<string, string> texts = LoadTexts("police_powers_public_sources.json");
        Assert.Equal(
            new[] { PolicePowersScreen.Article6, PolicePowersScreen.Article7, PolicePowersScreen.Article29 }
                .OrderBy(key => key, StringComparer.Ordinal),
            texts.Keys.OrderBy(key => key, StringComparer.Ordinal));

        var checks = new JsonObject
        {
            ["location_is_public_or_lawfully_entered"] = true,
            ["article_6_grounds"] = new JsonArray("designated_place_or_checkpoint"),
            ["designated_site_by_competent_supervisor"] = true,
            ["article_7_measures"] = new JsonArray("inspect_body_or_belongings"),
            ["obvious_fact_of_carrying_harmful_object"] = true,
            ["brought_to_duty_post"] = true,
            ["identity_unverifiable_by_questioning_or_document"] = true,
            ["resisted"] = true,
            ["used_coercion"] = true,
            ["elapsed_minutes_from_stop"] = 180,
            ["command_center_notified"] = true,
            ["designated_person_notified"] = true,
            ["objection_raised"] = true
        };
        JsonObject report = PolicePowersScreen.Review(
            new JsonObject { ["published_version"] = PolicePowersScreen.Version, ["checks"] = checks });

        JsonObject hashes = report["article_text_sha256"]!.AsObject();
        Assert.Equal(3, hashes.Count);
        foreach ((string id, JsonNode? declared) in hashes)
        {
            Assert.True(texts.ContainsKey(id), $"未目錄化的條文：{id}");
            Assert.Equal(PublicSourceCatalog.ComputeTextSha256(texts[id]), declared!.GetValue<string>());
        }

        foreach (JsonNode? row in report["checks"]!.AsArray())
        {
            string sourceId = row!["source_id"]!.GetValue<string>();
            string quote = row["quote"]!.GetValue<string>();
            Assert.True(texts.ContainsKey(sourceId), $"引註來源未目錄化：{sourceId}");
            Assert.Contains(Compact(quote), Compact(texts[sourceId]));
        }

        foreach (JsonNode? row in report["ground_screen"]!["grounds"]!.AsArray())
        {
            Assert.Contains(Compact(row!["quote"]!.GetValue<string>()), Compact(texts[PolicePowersScreen.Article6]));
        }
        foreach (JsonNode? row in report["measure_screen"]!["measures"]!.AsArray())
        {
            Assert.Contains(Compact(row!["quote"]!.GetValue<string>()), Compact(texts[PolicePowersScreen.Article7]));
        }

        var quoted = new List<(string SourceId, string Quote)>();
        CollectQuotes(report, quoted);
        Assert.True(quoted.Count >= 13, $"引註數量異常：{quoted.Count}");
        foreach ((string sourceId, string quote) in quoted)
        {
            Assert.True(texts.ContainsKey(sourceId), $"引註來源未目錄化：{sourceId}");
            Assert.Contains(Compact(quote), Compact(texts[sourceId]));
        }
    }

    private static void CollectQuotes(JsonNode? node, List<(string SourceId, string Quote)> sink)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["source_id"] is JsonValue source && source.TryGetValue(out string? sourceId))
                {
                    foreach ((string key, JsonNode? value) in obj)
                    {
                        if (key is "quote" or "scope_quote" && value is JsonValue text &&
                            text.TryGetValue(out string? quote) && quote is not null)
                        {
                            sink.Add((sourceId, quote));
                        }
                    }
                }
                foreach ((string _, JsonNode? child) in obj)
                    CollectQuotes(child, sink);
                break;
            case JsonArray array:
                foreach (JsonNode? child in array)
                    CollectQuotes(child, sink);
                break;
        }
    }

    [Fact]
    public void Powers_checkpoints_are_registered_as_law_impact_targets()
    {
        var checks = new JsonObject
        {
            ["location_is_public_or_lawfully_entered"] = true,
            ["article_6_grounds"] = new JsonArray("reasonable_suspicion_of_crime"),
            ["article_7_measures"] = new JsonArray("inspect_body_or_belongings"),
            ["obvious_fact_of_carrying_harmful_object"] = false,
            ["brought_to_duty_post"] = true,
            ["identity_unverifiable_by_questioning_or_document"] = false,
            ["command_center_notified"] = false,
            ["designated_person_notified"] = false,
            ["objection_raised"] = true
        };
        JsonObject report = PolicePowersScreen.Review(
            new JsonObject { ["published_version"] = PolicePowersScreen.Version, ["checks"] = checks });

        foreach (JsonNode? checkpoint in report["checkpoints"]!.AsArray())
        {
            string id = checkpoint!["id"]!.GetValue<string>();
            string[] sourceIds = checkpoint["source_ids"]!.AsArray()
                .Select(node => node!.GetValue<string>()).ToArray();
            Assert.True(ImpactTargetRegistry.Default.TryGetValue("police_powers:" + id, out IReadOnlyList<string>? sources),
                $"警權檢查點未登錄影響目標：{id}");
            Assert.Equal(sourceIds, sources);
        }
    }

    [Fact]
    public void Procedure_review_only_cites_cataloged_sources()
    {
        Dictionary<string, string> texts = LoadTexts("police_procedure_public_sources.json");
        var states = new[]
        {
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["intake"] = "COMPLAINT", ["intake_form"] = "ORAL", ["complaint_required"] = "YES",
                ["criminal_suspicion"] = "YES", ["role"] = "SUSPECT", ["role_change_pending"] = "NO",
                ["rights_expression"] = "YES", ["voluntary_material_received"] = "YES"
            },
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                ["intake"] = "REPORT", ["intake_form"] = "WRITTEN", ["role"] = "VICTIM",
                ["role_change_pending"] = "NO", ["rights_expression"] = "NO"
            }
        };

        var cited = new HashSet<string>(StringComparer.Ordinal);
        foreach (Dictionary<string, string?> state in states)
        {
            foreach (ProcedureCheckpoint checkpoint in ProcedureReview.Review(state).Checkpoints)
                cited.UnionWith(checkpoint.SourceIds);
        }

        string[] missing = cited.Where(id => !texts.ContainsKey(id)).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Assert.Empty(missing);
        Assert.All(cited.Except(missing), id => Assert.False(string.IsNullOrWhiteSpace(texts[id])));
    }
}
