using System.Security.Cryptography;
using System.Text;
using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// T02：法源目錄解析（provider 快照映射的合成快照語意）、契約
/// <c>legalArticleKey</c> 格式邊界，以及 run 法源摘要。
/// 解析不到快照不是契約錯誤；只有格式錯誤才整批拒收，且不得以模型字串冒充已核驗條號。
/// 真實 provider 涵蓋由 Architecture Loop4/Provider 目錄測試負責。
/// </summary>
public sealed class LegalSourceBindingTests
{
    private const string Sanitized = "虛構案情：甲在超商拿取貨品未結帳。";

    private static readonly string[] Loop4Keys =
    [
        "中華民國刑法#23",
        "中華民國刑法#310",
        "中華民國刑法#311",
        "毒品危害防制條例#2",
        "毒品危害防制條例#11-1",
        "刑事訴訟法#122",
        "刑事訴訟法#131-1",
        "刑事訴訟法#139",
        "刑事訴訟法#152",
    ];

    private static LegalSourceCatalog SyntheticCatalog() => LegalSourceCatalog.FromSnapshots(
    [
        Snapshot("中華民國刑法#339", 1, "2026-11-20", new string('a', 64), "law-C0000001-LawSingle-339"),
        Snapshot("洗錢防制法#19", null, "2024-07-31", new string('b', 64), "law-G0380131-LawSingle-19"),
        Snapshot("中華民國刑法#337", null, "2026-01-01", new string('c', 64), "law-C0000001-LawSingle-337"),
    ]);

    [Fact]
    public void SyntheticCatalogResolvesCanonicalKeyAndVersionForVerifiedArticle()
    {
        var catalog = SyntheticCatalog();

        Assert.True(catalog.IsAvailable);
        Assert.Equal(3, catalog.VerifiedArticleCount);

        var citation = catalog.Resolve("中華民國刑法#339");
        Assert.True(citation.IsVerified);
        Assert.Equal("中華民國刑法#339#1", citation.ArticleKey);
        Assert.Equal("2026-11-20", citation.LawVersionId);
        Assert.Equal(1, citation.Snapshot!.Paragraph);
        Assert.Equal("law-C0000001-LawSingle-339", citation.Snapshot.SnapshotId);

        // 無項次的條文不得被代填項次。
        var moneyLaundering = catalog.Resolve("洗錢防制法#19");
        Assert.True(moneyLaundering.IsVerified);
        Assert.Equal("洗錢防制法#19", moneyLaundering.ArticleKey);
        Assert.Equal("2024-07-31", moneyLaundering.LawVersionId);
    }

    [Theory]
    [InlineData("中華民國刑法#23")]
    [InlineData("中華民國刑法#310")]
    [InlineData("中華民國刑法#311")]
    [InlineData("毒品危害防制條例#2")]
    [InlineData("毒品危害防制條例#11-1")]
    [InlineData("刑事訴訟法#122")]
    [InlineData("刑事訴訟法#131-1")]
    [InlineData("刑事訴訟法#139")]
    [InlineData("刑事訴訟法#152")]
    public void SyntheticCatalogResolvesLoop4ResearchSources(string articleKey)
    {
        var catalog = LegalSourceCatalog.FromSnapshots(
            Loop4Keys.Select(key => Snapshot(key, null, "2026-01-01", new string('a', 64))));

        LegalCitation citation = catalog.Resolve(articleKey);

        Assert.True(citation.IsVerified, articleKey);
        Assert.Equal(articleKey, citation.ArticleKey);
        Assert.NotNull(citation.LawVersionId);
        Assert.False(string.IsNullOrWhiteSpace(citation.Snapshot!.TextSha256));
    }

    [Fact]
    public void ParagraphMismatchStaysUnverifiedAndKeepsTheClaim()
    {
        var catalog = SyntheticCatalog();

        var citation = catalog.Resolve("中華民國刑法#339#2");

        Assert.False(citation.IsVerified);
        Assert.Null(citation.Snapshot);
        Assert.Equal("中華民國刑法#339#2", citation.ArticleKey);
        Assert.Null(citation.LawVersionId);
    }

    [Theory]
    [InlineData("洗錢防制法#19#1")]
    [InlineData("洗錢防制法#19#99")]
    [InlineData("中華民國刑法#337#1")]
    public void UnspecifiedSnapshotParagraphDoesNotVerifyClaimedParagraph(string claim)
    {
        var catalog = SyntheticCatalog();

        var citation = catalog.Resolve(claim);

        Assert.False(citation.IsVerified);
        Assert.Equal(claim, citation.ArticleKey);
        Assert.Null(citation.LawVersionId);
        Assert.Null(citation.Snapshot);
    }

    [Fact]
    public void MatchingSnapshotParagraphRemainsVerified()
    {
        var catalog = SyntheticCatalog();

        var citation = catalog.Resolve("中華民國刑法#339#1");

        Assert.True(citation.IsVerified);
        Assert.Equal("中華民國刑法#339#1", citation.ArticleKey);
        Assert.Equal("2026-11-20", citation.LawVersionId);
    }

    [Fact]
    public void FromSnapshotsDuplicateKeyKeepsFirst()
    {
        var first = Snapshot("中華民國刑法#339", 1, "2026-11-20", new string('a', 64));
        var duplicate = Snapshot("中華民國刑法#339", 1, "2020-01-01", new string('b', 64));

        var catalog = LegalSourceCatalog.FromSnapshots([first, duplicate]);

        Assert.Equal(1, catalog.VerifiedArticleCount);
        Assert.Equal(new string('a', 64), catalog.Resolve("中華民國刑法#339").Snapshot!.TextSha256);
    }

    [Fact]
    public void WellFormedUnknownArticleIsUnverifiedButNotAContractError()
    {
        Assert.True(LegalSourceCatalog.IsWellFormedClaim("中華民國刑法#999"));

        var catalog = SyntheticCatalog();
        var citation = catalog.Resolve("中華民國刑法#999");

        Assert.False(citation.IsVerified);
        Assert.Null(citation.Snapshot);
        Assert.Equal("中華民國刑法#999", citation.ArticleKey);
        Assert.Null(citation.LawVersionId);
    }

    [Fact]
    public void EmptyCatalogFailsOpenAndNeverVerifies()
    {
        var citation = LegalSourceCatalog.Empty.Resolve("中華民國刑法#339");

        Assert.False(LegalSourceCatalog.Empty.IsAvailable);
        Assert.Equal(0, LegalSourceCatalog.Empty.VerifiedArticleCount);
        Assert.False(citation.IsVerified);
        Assert.Equal("中華民國刑法#339", citation.ArticleKey);
    }

    [Theory]
    [InlineData("刑法339")]
    [InlineData("中華民國刑法")]
    [InlineData("中華民國刑法#")]
    [InlineData("中華民國刑法#abc")]
    [InlineData("中華民國刑法#339#")]
    public void MalformedArticleKeyIsRejectedByTheContract(string key)
    {
        Assert.False(LegalSourceCatalog.IsWellFormedClaim(key));
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(ElementJson(key), Sanitized));
    }

    [Fact]
    public void MissingOrNullArticleKeyIsAcceptedAsNoClaim()
    {
        var missing = AnalysisContract.Parse(ElementJson(null), Sanitized);
        Assert.Null(missing.Candidates[0].Elements[0].LegalArticleKey);

        var explicitNull = AnalysisContract.Parse(
            ElementJson(null).Replace("\"basisQuotes\":[]", "\"basisQuotes\":[],\"legalArticleKey\":null", StringComparison.Ordinal),
            Sanitized);
        Assert.Null(explicitNull.Candidates[0].Elements[0].LegalArticleKey);
    }

    [Fact]
    public void EmptyArticleKeyIsRejected()
    {
        Assert.Throws<AiResponseInvalidException>(() => AnalysisContract.Validate(ElementJson(""), Sanitized));
    }

    [Fact]
    public void WellFormedArticleKeyParsesIntoTheContract()
    {
        var parsed = AnalysisContract.Parse(ElementJson("中華民國刑法#339#1"), Sanitized);

        Assert.Equal("中華民國刑法#339#1", parsed.Candidates[0].Elements[0].LegalArticleKey);
    }

    [Fact]
    public void DigestIsOrderIndependentDeduplicatedAndDefinedForEmptySet()
    {
        var first = Snapshot("中華民國刑法#339", 1, "2026-11-20", new string('a', 64));
        var second = Snapshot("洗錢防制法#19", null, "2024-07-31", new string('b', 64));

        Assert.Equal(
            LegalSourceCatalog.ComputeDigest([first, second]),
            LegalSourceCatalog.ComputeDigest([second, first, second, first]));
        Assert.NotEqual(
            LegalSourceCatalog.ComputeDigest([first]),
            LegalSourceCatalog.ComputeDigest([first with { VersionDateIso = "2020-01-01" }]));

        string emptyDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(""))).ToLowerInvariant();
        Assert.Equal(emptyDigest, LegalSourceCatalog.ComputeDigest([]));
        Assert.NotEqual(emptyDigest, LegalSourceCatalog.ComputeDigest([first]));
    }

    private static LegalArticleSnapshot Snapshot(string key, int? paragraph, string version, string textSha256, string snapshotId = "虛構快照") =>
        new(key, "虛構法規", "999", paragraph, "虛構引用", version, textSha256, snapshotId);

    private static string ElementJson(string? legalArticleKey)
    {
        string key = legalArticleKey is null ? "" : $",\"legalArticleKey\":\"{legalArticleKey}\"";
        return $$"""
            {"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條）","status":"unknown","elements":[{"element":"要件","status":"Unknown","inference":"SourceMissing","support":"","against":"","basisQuotes":[]{{key}}}]}],"evidenceGaps":[]}
            """;
    }
}
