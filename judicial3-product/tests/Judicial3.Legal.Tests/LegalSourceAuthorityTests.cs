using Judicial3.Legal.Catalog;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class LegalSourceAuthorityTests
{
    [Fact]
    public void Deployed_manifest_verifies_every_raw_snapshot()
    {
        string manifest = ManifestPath();
        LegalSourceAuthority authority = LegalSourceAuthority.LoadFromFile(manifest);

        Assert.Equal(100, authority.VerifiedArticleCount);
        Assert.Equal(128, authority.Snapshots.Count);
        Assert.All(authority.Snapshots.Values, snapshot => Assert.Equal(LegalRawSnapshotStatus.Verified, snapshot.Status));
    }

    [Fact]
    public void Missing_raw_snapshots_are_explicitly_absent_not_verified()
    {
        LegalSourceAuthority authority = LegalSourceAuthority.LoadFromFile(ManifestPath(),
            Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")));

        Assert.All(authority.Snapshots.Values, snapshot => Assert.Equal(LegalRawSnapshotStatus.Absent, snapshot.Status));
    }

    [Fact]
    public void Public_source_preserves_verification_precision_fields()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        PublicSource source = catalog.Sources["C0000001:185-3"];

        Assert.Equal("TEXT_MATCH_OFFICIAL", source.VerificationStatus);
        Assert.Equal("TEXT_MATCH_OFFICIAL", catalog.Sources["K0040013:114"].VerificationStatus);
        Assert.Equal("TEXT_MATCH_OFFICIAL", catalog.Sources["C0010028:1-15"].VerificationStatus);
        Assert.Equal("TEXT_MATCH_LAW_ALL_20261204", source.OfficialPageCrosscheck);
        Assert.False(string.IsNullOrWhiteSpace(source.RetrievedAt));
        Assert.Equal("STATUTE", source.SourceType);
        Assert.Equal("STATUTE", source.AuthorityLevel);
        Assert.Equal("NOT_VERIFIED", source.PublishedDate);
        Assert.Equal("NOT_VERIFIED", source.EffectiveDate);
        Assert.Null(source.ValidUntil);
    }

    [Fact]
    public void No_whitespace_matches_do_not_claim_exact_official_verification()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        PublicSource[] normalized = catalog.Sources.Values.Where(source =>
            source.OfficialPageCrosscheck?.StartsWith("TEXT_MATCH_NO_WHITESPACE", StringComparison.Ordinal) == true)
            .ToArray();

        Assert.NotEmpty(normalized);
        Assert.All(normalized, source =>
            Assert.NotEqual("TEXT_MATCH_OFFICIAL", source.VerificationStatus));
        Assert.All(catalog.Sources.Values.Where(source => source.VerificationStatus == "TEXT_MATCH_NO_WHITESPACE"),
            source => Assert.StartsWith("TEXT_MATCH_NO_WHITESPACE", source.OfficialPageCrosscheck, StringComparison.Ordinal));
    }

    private static string ManifestPath() => Path.Combine(
        Path.GetFullPath(Path.Combine(LegalSkillLayout.Resolve().SkillRoot, "..")),
        "judicial3-product", "evaluation", "legal-sources", "manifest.json");
}
