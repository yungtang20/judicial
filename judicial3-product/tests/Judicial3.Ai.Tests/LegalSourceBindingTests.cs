using System.Security.Cryptography;
using System.Text;
using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

/// <summary>
/// T02：凍結法源 manifest 的解析、契約 <c>legalArticleKey</c> 格式邊界，以及 run 法源摘要。
/// 解析不到快照不是契約錯誤；只有格式錯誤才整批拒收，且不得以模型字串冒充已核驗條號。
/// </summary>
public sealed class LegalSourceBindingTests
{
    private const string Sanitized = "虛構案情：甲在超商拿取貨品未結帳。";

    [Fact]
    public void ManifestResolvesCanonicalKeyAndVersionForVerifiedArticle()
    {
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());

        Assert.True(catalog.IsAvailable);
        Assert.Equal(100, catalog.VerifiedArticleCount);

        var citation = catalog.Resolve("中華民國刑法#339");
        Assert.True(citation.IsVerified);
        Assert.Equal("中華民國刑法#339#1", citation.ArticleKey);
        Assert.Equal("2026-11-20", citation.LawVersionId);
        Assert.Equal(1, citation.Snapshot!.Paragraph);
        Assert.Equal("law-C0000001-LawSingle-339", citation.Snapshot.SnapshotId);

        var embezzlement = catalog.Resolve("中華民國刑法#335");
        Assert.True(embezzlement.IsVerified);
        Assert.Equal("中華民國刑法#335#1", embezzlement.ArticleKey);

        // 無項次的條文不得被代填項次。
        var moneyLaundering = catalog.Resolve("洗錢防制法#19");
        Assert.True(moneyLaundering.IsVerified);
        Assert.Equal("洗錢防制法#19", moneyLaundering.ArticleKey);
        Assert.Equal("2024-07-31", moneyLaundering.LawVersionId);
    }

    [Theory]
    [InlineData("中華民國刑法#23")]
    [InlineData("中華民國刑法#185-3")]
    [InlineData("中華民國刑法#210")]
    [InlineData("中華民國刑法#211")]
    [InlineData("中華民國刑法#216")]
    [InlineData("中華民國刑法#217")]
    [InlineData("中華民國刑法#302")]
    [InlineData("中華民國刑法#304")]
    [InlineData("中華民國刑法#349")]
    [InlineData("道路交通安全規則#114")]
    [InlineData("中華民國刑法#310")]
    [InlineData("中華民國刑法#311")]
    [InlineData("毒品危害防制條例#2")]
    [InlineData("毒品危害防制條例#11-1")]
    [InlineData("刑事訴訟法#122")]
    [InlineData("刑事訴訟法#131-1")]
    [InlineData("刑事訴訟法#139")]
    [InlineData("刑事訴訟法#152")]
    [InlineData("中華民國刑法#271")]
    [InlineData("家庭暴力防治法#61")]
    [InlineData("兒童及少年性剝削防制條例#31")]
    [InlineData("槍砲彈藥刀械管制條例#8")]
    [InlineData("組織犯罪防制條例#3")]
    [InlineData("洗錢防制法#2")]
    public void ManifestResolvesLoop4ResearchSources(string articleKey)
    {
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());

        LegalCitation citation = catalog.Resolve(articleKey);

        Assert.True(citation.IsVerified, articleKey);
        Assert.Equal(articleKey, citation.ArticleKey);
        Assert.NotNull(citation.LawVersionId);
        Assert.False(string.IsNullOrWhiteSpace(citation.Snapshot!.TextSha256));
    }

    [Fact]
    public void ParagraphMismatchStaysUnverifiedAndKeepsTheClaim()
    {
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());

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
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());

        var citation = catalog.Resolve(claim);

        Assert.False(citation.IsVerified);
        Assert.Equal(claim, citation.ArticleKey);
        Assert.Null(citation.LawVersionId);
        Assert.Null(citation.Snapshot);
    }

    [Fact]
    public void MatchingSnapshotParagraphRemainsVerified()
    {
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());

        var citation = catalog.Resolve("中華民國刑法#339#1");

        Assert.True(citation.IsVerified);
        Assert.Equal("中華民國刑法#339#1", citation.ArticleKey);
        Assert.Equal("2026-11-20", citation.LawVersionId);
    }

    [Fact]
    public void VerifiedManifestRequiresMatchingTextHash()
    {
        const string manifest = """
            {"articles":[{"articleKey":"synthetic#1","lawName":"synthetic","articleNumber":"1","lawVersionDateISO":"2020-01-01","text":"synthetic","textSha256":"b3cc0475bb78a5026098858e9889acf666d31062d513d303314eca31d36e72f2","snapshotId":"synthetic","status":"VERIFIED"}]}
            """;

        Assert.True(LegalSourceCatalog.Parse(manifest).Resolve("synthetic#1").IsVerified);
        Assert.Throws<InvalidDataException>(() => LegalSourceCatalog.Parse(
            manifest.Replace("\"text\":\"synthetic\"", "\"text\":\"altered\"", StringComparison.Ordinal)));
        Assert.Throws<InvalidDataException>(() => LegalSourceCatalog.Parse(
            manifest.Replace("b3cc0475bb78a5026098858e9889acf666d31062d513d303314eca31d36e72f2",
                new string('0', 64), StringComparison.Ordinal)));
        Assert.Throws<InvalidDataException>(() => LegalSourceCatalog.Parse(
            manifest.Replace("\"text\":\"synthetic\",", "", StringComparison.Ordinal)));
    }

    [Fact]
    public void WellFormedUnknownArticleIsUnverifiedButNotAContractError()
    {
        Assert.True(LegalSourceCatalog.IsWellFormedClaim("中華民國刑法#999"));

        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());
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
            ElementJson(null).Replace("\"basisQuotes\":[]", "\"basisQuotes\":[],\"legalArticleKey\":null"),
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

    private static LegalArticleSnapshot Snapshot(string key, int? paragraph, string version, string textSha256) =>
        new(key, "虛構法規", "999", paragraph, "虛構引用", version, textSha256, "虛構快照");

    private static string ElementJson(string? legalArticleKey)
    {
        string key = legalArticleKey is null ? "" : $",\"legalArticleKey\":\"{legalArticleKey}\"";
        return $$"""
            {"requiresHumanReview":true,"candidates":[{"offense":"竊盜罪（刑法第320條）","status":"unknown","elements":[{"element":"要件","status":"Unknown","inference":"SourceMissing","support":"","against":"","basisQuotes":[]{{key}}}]}],"evidenceGaps":[]}
            """;
    }

    private static string ManifestPath()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "evaluation", "legal-sources", "manifest.json");
            if (File.Exists(candidate)) return candidate;
        }
        throw new InvalidOperationException($"找不到法源 manifest（起點：{AppContext.BaseDirectory}）");
    }
}
