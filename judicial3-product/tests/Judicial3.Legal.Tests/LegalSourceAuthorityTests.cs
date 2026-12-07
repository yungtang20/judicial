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

    [Fact]
    public void Money_laundering_versions_keep_effective_dates_separate_from_event_applicability()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        string[] currentIds = ["G0380131:2024-07-31:2", "G0380131:2024-07-31:3", "G0380131:2024-07-31:19"];
        string[] historicalIds = ["G0380131:2016-12-28:2", "G0380131:2016-12-28:3", "G0380131:2016-12-28:14"];

        Assert.All(currentIds, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2024-07-31", source.PublishedDate);
            Assert.Equal("2024-07-31", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
        Assert.All(historicalIds, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2016-12-28", source.PublishedDate);
            Assert.Equal("2017-06-28", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
    }

    [Fact]
    public void Urine_collection_articles_do_not_infer_effective_date_from_publication()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        string[] ids = ["C0010001:205-2", "C0010001:205-3", "C0010001:205-4"];

        Assert.All(ids, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2025-11-11", source.PublishedDate);
            Assert.Equal("NOT_VERIFIED", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
    }

    [Fact]
    public void Urine_procedure_catalog_contains_every_operative_article()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        string[] ids = Enumerable.Range(1, 14).Select(number => $"I0030029:{number}")
            .Concat(["I0030029:17", "I0030029:18"]).ToArray();

        Assert.Equal(16, catalog.Sources.Keys.Count(id => id.StartsWith("I0030029:", StringComparison.Ordinal)));
        Assert.All(ids, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2025-04-22", source.PublishedDate);
            Assert.Equal("2025-04-22", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
    }

    [Fact]
    public void Juvenile_diversion_catalog_contains_article3_and_every_liaison_article()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        PublicSource article3 = catalog.Sources["C0010011:3"];
        Assert.Equal("2019-06-19", article3.PublishedDate);
        Assert.Equal("2019-06-19", article3.EffectiveDate);
        Assert.Equal("NOT_VERIFIED", article3.EventDateApplicability);

        string[] ids = Enumerable.Range(1, 78).Select(number => $"C0010034:{number}").ToArray();
        Assert.Equal(78, catalog.Sources.Keys.Count(id => id.StartsWith("C0010034:", StringComparison.Ordinal)));
        Assert.All(ids, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2020-08-27", source.PublishedDate);
            Assert.Equal("2020-08-27", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
    }

    [Fact]
    public void Juvenile_procedure_catalog_preserves_article_specific_effective_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        Assert.Equal(15, catalog.Sources.Keys.Count(id => id.StartsWith("C0010011:", StringComparison.Ordinal)));

        string[] inquiryIds = ["C0010011:3-1", "C0010011:3-2", "C0010011:3-3", "C0010011:3-4"];
        Assert.All(inquiryIds, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2019-06-19", source.PublishedDate);
            Assert.Equal("2019-06-19", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });

        PublicSource article18 = catalog.Sources["C0010011:18"];
        Assert.Equal("2023-06-21", article18.PublishedDate);
        Assert.Equal("NOT_VERIFIED", article18.EffectiveDate);

        string[] delayedIds = Enumerable.Range(1, 8).Select(number => $"C0010011:18-{number}").ToArray();
        Assert.All(delayedIds, id =>
        {
            PublicSource source = catalog.Sources[id];
            Assert.Equal("2023-06-21", source.PublishedDate);
            Assert.Equal("2024-01-01", source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });

        PublicSource article18_9 = catalog.Sources["C0010011:18-9"];
        Assert.Equal("2023-06-21", article18_9.PublishedDate);
        Assert.Equal("2023-06-21", article18_9.EffectiveDate);
        Assert.Equal("NOT_VERIFIED", article18_9.EventDateApplicability);
    }

    [Fact]
    public void Stalking_catalog_preserves_parent_and_subordinate_law_effective_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        AssertDateFamily(catalog, "D0080211", 23, "2021-12-01");
        AssertDateFamily(catalog, "D0080213", 18, "2022-03-18");
        AssertDateFamily(catalog, "D0080214", 8, "2022-03-18");

        static void AssertDateFamily(PublicSourceCatalog catalog, string pcode, int count, string published)
        {
            string[] ids = Enumerable.Range(1, count).Select(number => $"{pcode}:{number}").ToArray();
            Assert.Equal(count, catalog.Sources.Keys.Count(id => id.StartsWith($"{pcode}:", StringComparison.Ordinal)));
            Assert.All(ids, id =>
            {
                PublicSource source = catalog.Sources[id];
                Assert.Equal(published, source.PublishedDate);
                Assert.Equal("2022-06-01", source.EffectiveDate);
                Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
            });
        }
    }

    [Fact]
    public void Organized_crime_catalog_contains_every_operative_article_with_revision_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        string[] ids = new[] { "1", "2", "3", "4", "6", "6-1", "7", "7-1", "8", "9", "10", "11", "12", "13", "14", "15", "16", "19" }
            .Select(number => $"C0000013:{number}").ToArray();
        Assert.Equal(18, catalog.Sources.Keys.Count(id => id.StartsWith("C0000013:", StringComparison.Ordinal)));
        Assert.All(ids, id =>
        {
            PublicSource source = catalog.Sources[id];
            string expected = id switch
            {
                "C0000013:2" or "C0000013:12" => "2018-01-03",
                "C0000013:3" or "C0000013:4" or "C0000013:6-1" or "C0000013:7" or "C0000013:8" or "C0000013:13" => "2023-05-24",
                "C0000013:7-1" => "2017-04-19",
                _ => "1996-12-11"
            };
            Assert.Equal(expected, source.PublishedDate);
            Assert.Equal(expected, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
    }

    [Fact]
    public void Sexual_assault_catalog_contains_parent_and_subordinate_law_with_effective_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        AssertFamily("D0080079", 56, "2023-02-15");
        AssertFamily("D0080080", 18, "2023-08-16");
        AssertFamily("D0080220", 8, "2023-08-16");
        AssertFamily("I0030032", 18, "2024-07-22");

        void AssertFamily(string pcode, int count, string published)
        {
            string[] ids = Enumerable.Range(1, count).Select(number => $"{pcode}:{number}").ToArray();
            Assert.Equal(count, catalog.Sources.Keys.Count(id => id.StartsWith($"{pcode}:", StringComparison.Ordinal)));
            Assert.All(ids, id =>
            {
                PublicSource source = catalog.Sources[id];
                string effective = pcode switch
                {
                    "D0080079" when id == "D0080079:13" => "2023-08-15",
                    "D0080079" => "2023-02-15",
                    "D0080080" when id is "D0080080:7" or "D0080080:8" or "D0080080:9" or "D0080080:10" or "D0080080:17" => "2023-08-15",
                    "D0080080" => "2023-02-17",
                    _ => published
                };
                Assert.Equal(published, source.PublishedDate);
                Assert.Equal(effective, source.EffectiveDate);
                Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
            });
        }
    }

    private static string ManifestPath() => Path.Combine(
        Path.GetFullPath(Path.Combine(LegalSkillLayout.Resolve().SkillRoot, "..")),
        "judicial3-product", "evaluation", "legal-sources", "manifest.json");
}
