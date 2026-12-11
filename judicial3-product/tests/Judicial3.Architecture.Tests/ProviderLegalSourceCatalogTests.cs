using System.Text.RegularExpressions;
using Judicial3.Ai;
using Judicial3.Composition;
using Judicial3.Legal.Catalog;
using Xunit;

namespace Judicial3.Architecture.Tests;

/// <summary>
/// ADR-0013 frozen-manifest retirement (runtime phase): the Ai legal-source
/// catalog is built from the provider public catalog. Only TEXT_MATCH_OFFICIAL
/// records become verified snapshots; unparseable names are skipped.
/// </summary>
public sealed class ProviderLegalSourceCatalogTests
{
    private static readonly Regex NamePattern = new(
        @"^(?<law>.+?)第(?<article>[0-9]+(?:-[0-9]+)?)條(?:之(?<sub>[0-9]+))?(?:第(?<paragraph>[0-9]+)項)?$",
        RegexOptions.CultureInvariant);

    [Fact]
    public void FixtureCatalog_MapsTextMatchRecordsToVerifiedSnapshots()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(FixtureDir());

        LegalSourceCatalog legal = ProviderLegalSourceCatalog.ToLegalSourceCatalog(catalog.Sources.Values);

        Assert.True(legal.IsAvailable);
        int expected = catalog.Sources.Values.Count(
            source => source.VerificationStatus == "TEXT_MATCH_OFFICIAL" && NamePattern.IsMatch(source.Name.Trim()));
        Assert.Equal(expected, legal.VerifiedArticleCount);
        Assert.True(legal.Resolve("中華民國刑法#277").IsVerified);
        Assert.False(legal.Resolve("中華民國刑法#9999").IsVerified);
    }

    [Fact]
    public void SyntheticMapping_ParsesArticleAndParagraphAndSkipsUnverified()
    {
        LegalSourceCatalog legal = ProviderLegalSourceCatalog.ToLegalSourceCatalog(
        [
            Source("C0000001:277", "中華民國刑法第277條", "TEXT_MATCH_OFFICIAL", "2026-01-15"),
            Source("C0010001:131-1", "刑事訴訟法第131條之1", "TEXT_MATCH_OFFICIAL", "2026-01-15"),
            Source("G0380131:19", "洗錢防制法第19條第1項", "TEXT_MATCH_OFFICIAL", ""),
            Source("C0000001:999", "中華民國刑法第999條", "NOT_VERIFIED", "2026-01-15"),
            Source("X:1", "無條號名稱", "TEXT_MATCH_OFFICIAL", "2026-01-15"),
        ]);

        Assert.Equal(3, legal.VerifiedArticleCount);

        LegalCitation harm = legal.Resolve("中華民國刑法#277");
        Assert.True(harm.IsVerified);
        Assert.Equal("2026-01-15", harm.Snapshot!.VersionDateIso);
        Assert.Null(harm.Snapshot.Paragraph);

        Assert.True(legal.Resolve("刑事訴訟法#131-1").IsVerified);
        Assert.True(legal.Resolve("洗錢防制法#19#1").IsVerified);
        Assert.False(legal.Resolve("中華民國刑法#999").IsVerified);
    }

    [Fact]
    public void Load_NullClientReturnsEmptyCatalog()
    {
        LegalSourceCatalog legal = ProviderLegalSourceCatalog.Load(null);

        Assert.False(legal.IsAvailable);
        Assert.Equal(0, legal.VerifiedArticleCount);
        Assert.False(legal.Resolve("中華民國刑法#277").IsVerified);
    }

    private static PublicSource Source(string id, string name, string verificationStatus, string effectiveDate) =>
        new(id, "law", name, "https://example.invalid/", "text", "test", "aa", "NOT_VERIFIED")
        {
            VerificationStatus = verificationStatus,
            EffectiveDate = effectiveDate,
        };

    private static string FixtureDir()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        for (int depth = 0; depth < 8 && directory is not null; depth++, directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName, "Fixtures", "public-catalog");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException($"找不到 public-catalog fixtures（起點：{AppContext.BaseDirectory}）");
    }
}
