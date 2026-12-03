using System.IO.Compression;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Judicial3.Legal.Sources;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class LawSnapshotTests : IDisposable
{
    private readonly string dir = Path.Combine(Path.GetTempPath(), "j3-laws-" + Guid.NewGuid().ToString("N"));

    public LawSnapshotTests() => Directory.CreateDirectory(dir);

    public void Dispose() => Directory.Delete(dir, true);

    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private string Feed(
        string name,
        string kind,
        string stamp,
        (string Number, string Text)[] articles,
        string abandoned = "",
        string? pcode = null,
        string effective = "99991231",
        string category = "測試")
    {
        string code = pcode ?? (kind == "law" ? "A0000001" : "A0000002");
        var law = new Dictionary<string, object?>
        {
            ["LawLevel"] = kind == "law" ? "法律" : "命令",
            ["LawName"] = "合成法源",
            ["LawURL"] = "https://law.moj.gov.tw/LawClass/LawAll.aspx?pcode=" + code,
            ["LawCategory"] = category,
            ["LawModifiedDate"] = "20250101",
            ["LawEffectiveDate"] = effective,
            ["LawEffectiveNote"] = "日期另定",
            ["LawAbandonNote"] = abandoned,
            ["LawHistories"] = "測試沿革",
            ["LawArticles"] = new object[]
            {
                new Dictionary<string, string>
                {
                    ["ArticleType"] = "C", ["ArticleNo"] = "", ["ArticleContent"] = "  章標題"
                }
            }.Concat(articles.Select(article => new Dictionary<string, string>
            {
                ["ArticleType"] = "A", ["ArticleNo"] = article.Number, ["ArticleContent"] = article.Text
            })).ToArray()
        };
        var payload = new Dictionary<string, object?>
        {
            ["UpdateDate"] = stamp,
            ["Laws"] = new[] { law }
        };
        string path = Path.Combine(dir, name);
        using var archive = new ZipArchive(File.Create(path), ZipArchiveMode.Create);
        using var entry = archive.CreateEntry("Ch" + (kind == "law" ? "Law" : "Order") + ".json").Open();
        entry.Write(JsonSerializer.SerializeToUtf8Bytes(payload, Json));
        return path;
    }

    private (string Law, string Order) Candidate(
        string folder, string stamp, (string Number, string Text)[] articles,
        string abandoned = "", string effective = "99991231", string category = "測試")
    {
        Directory.CreateDirectory(Path.Combine(dir, folder));
        return (
            Feed(Path.Combine(folder, "law.zip"), "law", stamp, articles, abandoned, effective: effective,
                category: category),
            Feed(Path.Combine(folder, "order.zip"), "order", stamp, new[] { ("1", "合成命令") }));
    }

    [Fact]
    public void Snapshot_preserves_article_text_and_identifies_changes()
    {
        string oldPath = Path.Combine(dir, "old.sqlite");
        string newPath = Path.Combine(dir, "new.sqlite");
        var oldInputs = Candidate("old", "2025/01/01", new[] { ("第 1 條", "原文\r\n  空白"), ("第 2 條", "將移除") });
        var newInputs = Candidate("new", "2025/02/01",
            new[] { ("第 1 條", "已變動"), ("第 3 條之 1", "新增") },
            abandoned: "廢", effective: "20880101", category: "測試（條文已停止適用）");

        SnapshotImportResult oldImport = LawSnapshot.Import(oldInputs.Law, oldInputs.Order, oldPath);
        SnapshotImportResult newImport = LawSnapshot.Import(newInputs.Law, newInputs.Order, newPath);
        Assert.Equal(LawSourcesContract.ImportedStatus, oldImport.Status);
        Assert.Equal(LawSourcesContract.ImportedStatus, newImport.Status);
        Assert.Equal(Sha256(File.ReadAllBytes(oldInputs.Law)), oldImport.Feeds[0].ZipSha256);
        Assert.Equal("law", oldImport.Feeds[0].Kind);
        Assert.Equal("order", oldImport.Feeds[1].Kind);
        Assert.Equal(oldImport.ImportedUtc, oldImport.Feeds[0].ImportedUtc);

        SnapshotLookupResult lookup = LawSnapshot.Lookup(oldPath, "A0000001", "1");
        Assert.Equal("SNAPSHOT_RECORD", lookup.Status);
        Assert.Equal("原文\r\n  空白", Assert.Single(lookup.Articles).Content);
        Assert.Equal("99991231", lookup.Law!.Value.GetProperty("LawEffectiveDate").GetString());
        Assert.Equal(LawSourcesContract.EventDateApplicability, lookup.EventDateApplicability);
        Assert.Contains("UNSPECIFIED_EFFECTIVE_DATE_MARKER", lookup.EffectIndicators);
        Assert.Equal("  章標題",
            lookup.Law.Value.GetProperty("sections")[0].GetProperty("text").GetString());

        SnapshotLookupResult changed = LawSnapshot.Lookup(newPath, "a0000001", "第 3 條之 1");
        Assert.Equal("第 3 條之 1", Assert.Single(changed.Articles).Label);
        Assert.Equal("ABANDONMENT_MARKER_PRESENT", changed.EffectStatus);
        Assert.Contains("ABANDONMENT_MARKER_PRESENT", changed.EffectIndicators);
        Assert.Contains("FUTURE_LAW_LEVEL_EFFECTIVE_DATE_REPORTED", changed.EffectIndicators);
        Assert.Contains("NON_APPLICABILITY_CATEGORY_NOTE", changed.EffectIndicators);
        Assert.Equal(LawSourcesContract.EventDateApplicability, changed.EventDateApplicability);

        SnapshotDiff diff = LawSnapshot.Diff(oldPath, newPath, "a0000001");
        SnapshotLawChange law = Assert.Single(diff.Laws);
        Assert.Equal(("A0000001", "CHANGED"), (law.Pcode, law.Status));
        Assert.Equal(new[] { "LawAbandonNote", "LawCategory", "LawEffectiveDate" },
            law.MetadataChangedFields);
        Assert.Equal(new MetadataValueChange("99991231", "20880101"),
            law.EffectMetadataChanges!["LawEffectiveDate"]);
        Assert.Equal(new[]
        {
            ("1", "CHANGED"), ("2", "REMOVED"), ("3-1", "ADDED")
        }, diff.Articles.Select(change => (change.Number, change.Status)));

        Assert.Equal("ARTICLE_NOT_FOUND", LawSnapshot.Lookup(newPath, "A0000001", "2").Status);
        Assert.Equal("LAW_NOT_FOUND", LawSnapshot.Lookup(newPath, "A0000009").Status);
    }

    [Fact]
    public void Failed_import_keeps_prior_snapshot_and_leaves_no_candidate()
    {
        var inputs = Candidate("inputs", "2025/01/01", new[] { ("1", "原文") });
        string existing = Path.Combine(dir, "existing.sqlite");
        LawSnapshot.Import(inputs.Law, inputs.Order, existing);
        byte[] before = File.ReadAllBytes(existing);
        Assert.Throws<IOException>(() => LawSnapshot.Import(inputs.Law, inputs.Order, existing));
        Assert.Equal(before, File.ReadAllBytes(existing));

        Feed(Path.Combine(dir, "inputs", "order.zip"), "order", "2025/02/01", new[] { ("1", "日期不同") });
        string partial = Path.Combine(dir, "partial.sqlite");
        var mismatch = Assert.Throws<LawSourcesException>(() =>
            LawSnapshot.Import(Path.Combine(dir, "inputs", "law.zip"), Path.Combine(dir, "inputs", "order.zip"),
                partial));
        Assert.Equal("DATASET_PUBLICATION_MISMATCH", mismatch.Code);
        Assert.False(File.Exists(partial));
        Assert.Equal(before, File.ReadAllBytes(existing));

        Feed(Path.Combine(dir, "inputs", "order.zip"), "order", "2025/01/01",
            new[] { ("1", "原文"), ("第 1 條", "同條重複") });
        LawSourcesException duplicate = Assert.Throws<LawSourcesException>(() =>
            LawSnapshot.Import(Path.Combine(dir, "inputs", "law.zip"), Path.Combine(dir, "inputs", "order.zip"),
                partial));
        Assert.Equal("DATASET_ARTICLE_DUPLICATE", duplicate.Code);
        Assert.False(File.Exists(partial));
    }

    [Fact]
    public void Import_rejects_untrusted_urls_duplicate_keys_and_invalid_numbers()
    {
        var good = Candidate("good", "2025/01/01", new[] { ("1", "原文") });

        string insecure = ReplaceMember(good.Law, "law-badurl.zip", "https://law.example.test/LawClass/LawAll.aspx?pcode=A0000001");
        LawSourcesException urlError = Assert.Throws<LawSourcesException>(() =>
            LawSnapshot.Import(insecure, good.Order, Path.Combine(dir, "url.sqlite")));
        Assert.Equal("INVALID_OFFICIAL_LAW_URL", urlError.Code);

        var badNumber = Candidate("number", "2025/01/01", new[] { ("第 1 條之 2 之 3", "x") });
        LawSourcesException numberError = Assert.Throws<LawSourcesException>(() =>
            LawSnapshot.Import(badNumber.Law, badNumber.Order, Path.Combine(dir, "number.sqlite")));
        Assert.Equal("INVALID_ARTICLE_NUMBER", numberError.Code);

        string duplicateKeys = ReplaceMemberRaw(good.Law, "law-dupkeys.zip",
            "{\"UpdateDate\":\"2025/01/01\",\"Laws\":[],\"Laws\":[]}");
        LawSourcesException duplicateError = Assert.Throws<LawSourcesException>(() =>
            LawSnapshot.Import(duplicateKeys, good.Order, Path.Combine(dir, "dupkeys.sqlite")));
        Assert.Equal("DATASET_DUPLICATE_JSON_KEY", duplicateError.Code);
    }

    [Fact]
    public void Impact_maps_changed_article_and_law_metadata_to_review_targets()
    {
        var order = Feed(Path.Combine(dir, "impact-order.zip"), "order", "2025/01/01", new[] { ("1", "合成命令") });
        var snapshots = new List<string>();
        foreach ((string name, string text, string effective) in new[]
                 {
                     ("before", "甲", ""), ("after", "乙", "20880101")
                 })
        {
            string law = Feed(Path.Combine(dir, name + ".zip"), "law", "2025/01/01",
                new[] { ("339", text), ("999", text) }, pcode: "C0000001", effective: effective);
            string path = Path.Combine(dir, name + ".sqlite");
            LawSnapshot.Import(law, order, path);
            snapshots.Add(path);
        }

        LawImpactReport impact = LawImpact.Assess(snapshots[0], snapshots[1]);
        Assert.False(impact.RulesChanged);
        Assert.Equal(LawSourcesContract.EventDateApplicability, impact.EventDateApplicability);
        Assert.Equal(new[] { "C0000001:999" }, impact.WithoutMappedArticles);

        var targets = impact.ReviewTargets.ToDictionary(target => target.Target, StringComparer.Ordinal);
        ImpactTarget deception = targets["element:FRAUD_DECEPTION"];
        Assert.Equal(2, deception.Reasons.Count);
        Assert.Equal(new ImpactReason("C0000001:339", "ARTICLE_TEXT", "CHANGED"), deception.Reasons[0]);
        ImpactReason metadata = deception.Reasons[1];
        Assert.Equal(("C0000001:339", "LAW_METADATA", "CHANGED"),
            (metadata.SourceId, metadata.Scope, metadata.Change));
        Assert.Equal(new[] { "LawEffectiveDate" }, metadata.ChangedFields);
        Assert.Equal(new MetadataValueChange("", "20880101"),
            metadata.EffectMetadataChanges!["LawEffectiveDate"]);
        Assert.Equal(ImpactCountsFor(1, 2, impact), impact.Counts);
        Assert.All(targets["criminal_review:culpability"].Reasons,
            reason => Assert.NotEqual("ARTICLE_TEXT", reason.Scope));
    }

    [Fact]
    public void Diff_matches_the_python_parity_fixture()
    {
        string oldPath = Path.Combine(dir, "parity-old.sqlite");
        string newPath = Path.Combine(dir, "parity-new.sqlite");
        var oldInputs = Candidate("parity-old", "2025/01/01",
            new[] { ("第 1 條", "原文\r\n  空白"), ("第 2 條", "將移除") });
        var newInputs = Candidate("parity-new", "2025/02/01",
            new[] { ("第 1 條", "已變動"), ("第 3 條之 1", "新增") },
            abandoned: "廢", effective: "20880101", category: "測試（條文已停止適用）");
        LawSnapshot.Import(oldInputs.Law, oldInputs.Order, oldPath);
        LawSnapshot.Import(newInputs.Law, newInputs.Order, newPath);

        SnapshotDiff diff = LawSnapshot.Diff(oldPath, newPath, "A0000001");
        using JsonDocument fixture = JsonDocument.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "Fixtures", "law_snapshot", "diff_expected.json")));

        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse(fixture.RootElement.GetProperty("laws").GetRawText()),
            JsonNode.Parse(JsonSerializer.Serialize(diff.Laws))),
            JsonSerializer.Serialize(diff.Laws));
        Assert.True(JsonNode.DeepEquals(
            JsonNode.Parse(fixture.RootElement.GetProperty("articles").GetRawText()),
            JsonNode.Parse(JsonSerializer.Serialize(diff.Articles))),
            JsonSerializer.Serialize(diff.Articles));
    }

    private static ImpactCounts ImpactCountsFor(int laws, int articles, LawImpactReport impact) =>
        new(laws, articles, impact.ReviewTargets.Count);

    private string ReplaceMember(string zip, string newName, string lawUrl)
    {
        using var source = new ZipArchive(File.OpenRead(zip), ZipArchiveMode.Read);
        using var entry = source.Entries.Single(entry => entry.FullName == "ChLaw.json").Open();
        using var reader = new StreamReader(entry, Encoding.UTF8);
        JsonDocument document = JsonDocument.Parse(reader.ReadToEnd());
        using (document)
        {
            JsonElement row = document.RootElement.GetProperty("Laws")[0];
            var law = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(row.GetRawText())!;
            law["LawURL"] = JsonSerializer.SerializeToElement(lawUrl);
            var payload = new Dictionary<string, JsonElement>
            {
                ["UpdateDate"] = document.RootElement.GetProperty("UpdateDate"),
                ["Laws"] = JsonSerializer.SerializeToElement(new[] { law })
            };
            return WriteZip(newName, "ChLaw.json", JsonSerializer.SerializeToUtf8Bytes(payload));
        }
    }

    private string ReplaceMemberRaw(string zip, string newName, string content)
    {
        using var source = new ZipArchive(File.OpenRead(zip), ZipArchiveMode.Read);
        _ = source.Entries.Single(entry => entry.FullName == "ChLaw.json");
        return WriteZip(newName, "ChLaw.json", Encoding.UTF8.GetBytes(content));
    }

    private string WriteZip(string name, string member, byte[] content)
    {
        string path = Path.Combine(dir, name);
        using var archive = new ZipArchive(File.Create(path), ZipArchiveMode.Create);
        using Stream entry = archive.CreateEntry(member).Open();
        entry.Write(content);
        return path;
    }

    private static string Sha256(byte[] bytes) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
}