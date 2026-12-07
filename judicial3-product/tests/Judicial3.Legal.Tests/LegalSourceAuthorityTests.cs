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

    [Fact]
    public void Domestic_violence_catalog_contains_parent_and_enforcement_rules_with_revision_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        string[] parentNumbers = Enumerable.Range(1, 66).Select(number => number.ToString())
            .Concat(["30-1", "34-1", "36-1", "36-2", "50-1", "50-2", "58-1", "58-2", "61-1", "61-2", "63-1"]).ToArray();
        string[] ruleNumbers = Enumerable.Range(1, 25).Where(number => number != 19).Select(number => number.ToString())
            .Concat(["9-1", "9-2", "9-3", "23-1", "23-2", "23-3"]).ToArray();
        string[] parent2023 = ["3", "4", "6", "14", "15", "16", "32", "50", "50-1", "50-2", "54", "58-2", "59", "60", "61", "61-1", "61-2", "62", "63-1", "64", "66"];
        string[] parent2015 = ["2", "5", "8", "11", "17", "19", "20", "30-1", "31", "34", "34-1", "36", "36-1", "36-2", "37", "38", "42", "48", "49", "58-1"];
        string[] rules2024 = ["5", "9-1", "9-2", "9-3", "10", "12", "20", "22", "23-1", "23-2", "23-3"];

        Assert.Equal(77, parentNumbers.Select(number => $"D0050071:{number}").Distinct().Count());
        Assert.Equal(77, catalog.Sources.Keys.Count(id => id.StartsWith("D0050071:", StringComparison.Ordinal)));
        Assert.All(parentNumbers, number =>
        {
            PublicSource source = catalog.Sources[$"D0050071:{number}"];
            string published = parent2023.Contains(number) ? "2023-12-06" : parent2015.Contains(number) ? "2015-02-04" : number == "58" ? "2021-01-27" : number == "10" ? "2008-01-09" : "2007-03-28";
            Assert.Equal(published, source.PublishedDate);
            Assert.Equal(number == "63-1" ? "2016-02-04" : published, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });

        Assert.Equal(30, catalog.Sources.Keys.Count(id => id.StartsWith("D0050072:", StringComparison.Ordinal)));
        Assert.All(ruleNumbers, number =>
        {
            PublicSource source = catalog.Sources[$"D0050072:{number}"];
            string published = rules2024.Contains(number) ? "2024-07-03" : "2015-07-29";
            Assert.Equal(published, source.PublishedDate);
            Assert.Equal(published, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
        Assert.DoesNotContain("D0050072:19", catalog.Sources.Keys);
    }

    [Fact]
    public void Sexual_harassment_catalog_preserves_delayed_and_mixed_effective_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        Assert.Equal(34, catalog.Sources.Keys.Count(id => id.StartsWith("D0050074:", StringComparison.Ordinal)));
        Assert.All(Enumerable.Range(1, 34), number =>
        {
            PublicSource source = catalog.Sources[$"D0050074:{number}"];
            string effective = number is >= 14 and <= 24 or 27 or 30 ? "2024-03-08" : number is 7 or 28 ? "NOT_VERIFIED" : "2023-08-16";
            Assert.Equal("2023-08-16", source.PublishedDate);
            Assert.Equal(effective, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
        AssertFamily("D0050135", 26);
        AssertFamily("D0050136", 14);

        void AssertFamily(string pcode, int count)
        {
            Assert.Equal(count, catalog.Sources.Keys.Count(id => id.StartsWith($"{pcode}:", StringComparison.Ordinal)));
            Assert.All(Enumerable.Range(1, count), number =>
            {
                PublicSource source = catalog.Sources[$"{pcode}:{number}"];
                Assert.Equal("2024-03-06", source.PublishedDate);
                Assert.Equal("2024-03-06", source.EffectiveDate);
                Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
            });
        }
    }

    [Fact]
    public void Drug_procedure_catalog_contains_parent_and_direct_subordinate_law_with_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        string[] parentNumbers = Enumerable.Range(1, 36).Where(number => number is not 16 and not 22).Select(number => number.ToString())
            .Concat(["2-1", "2-2", "11-1", "20-1", "23-1", "23-2", "24-1", "30-1", "31-1", "32-1", "32-2", "33-1", "35-1"]).ToArray();
        string[] latest2020 = ["2", "4", "9", "11", "15", "17", "19", "20", "21", "23", "27", "28", "32-1", "34", "35-1"];
        Assert.Equal(47, parentNumbers.Distinct().Count());
        Assert.Equal(47, catalog.Sources.Keys.Count(id => id.StartsWith("C0000008:", StringComparison.Ordinal)));
        Assert.All(parentNumbers, number =>
        {
            PublicSource source = catalog.Sources[$"C0000008:{number}"];
            string published = number is "12" or "36" ? "2022-05-04" : number is "2-2" or "31-1" ? "2017-06-14" : number == "2-1" ? "2010-11-24" : number is "11-1" or "25" ? "2009-05-20" : "2003-07-09";
            if (number is "18" or "24" or "33-1" || latest2020.Contains(number)) published = "2020-01-15";
            string effective = number is "18" or "24" ? "2021-05-01" : number == "33-1" ? "2021-07-01" : latest2020.Contains(number) ? "2020-07-15" : number is "11-1" or "25" ? "2009-11-20" : number == "2-1" ? "2010-11-24" : number is "2-2" or "31-1" ? "2017-06-14" : number is "12" or "36" ? "2022-05-04" : "2004-01-09";
            Assert.Equal(published, source.PublishedDate);
            Assert.Equal(effective, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });

        Assert.Equal(27, catalog.Sources.Keys.Count(id => id.StartsWith("I0030019:", StringComparison.Ordinal)));
        string[] rules2023 = ["4", "6", "7", "9", "9-2", "9-3", "10", "11", "11-1", "12", "14", "18"];
        string[] ruleNumbers = Enumerable.Range(1, 27).Where(number => number is not 13 and not 16 and not 20 and not 22).Select(number => number.ToString())
            .Concat(["9-1", "9-2", "9-3", "11-1"]).ToArray();
        Assert.All(ruleNumbers, number =>
        {
            PublicSource source = catalog.Sources[$"I0030019:{number}"];
            string published = rules2023.Contains(number) ? "2023-06-28" : number is "2" or "9-1" or "27" ? "2013-05-31" : number is "17" or "25" or "26" ? "2004-01-09" : "1999-04-21";
            string effective = number is "2" or "9-1" or "27" ? "2013-06-01" : published;
            Assert.Equal(published, source.PublishedDate);
            Assert.Equal(effective, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
        AssertFamily("I0030027", 10, "2018-09-06", "2018-09-06", ["3", "4", "5", "8"], "2004-01-07", "2004-01-07");
        AssertFamily("I0030057", 8, "2021-04-29", "2021-05-01", [], "2021-04-29", "2021-05-01");
        AssertFamily("I0030024", 16, "2021-04-29", "2021-05-01", [], "2021-04-29", "2021-05-01");

        void AssertFamily(string pcode, int count, string published, string effective, string[] special, string otherPublished, string otherEffective)
        {
            Assert.Equal(count, catalog.Sources.Keys.Count(id => id.StartsWith($"{pcode}:", StringComparison.Ordinal)));
            Assert.All(Enumerable.Range(1, count), number =>
            {
                PublicSource source = catalog.Sources[$"{pcode}:{number}"];
                bool isSpecial = special.Contains(number.ToString());
                Assert.Equal(isSpecial ? published : otherPublished, source.PublishedDate);
                Assert.Equal(isSpecial ? effective : otherEffective, source.EffectiveDate);
                Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
            });
        }
    }

    [Fact]
    public void Case_diversion_boundary_catalog_preserves_actor_scope_and_dates()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        AssertFamily("C0010001", ["5", "8", "9", "10", "250"], "1928-07-28", "1928-09-01");
        AssertFamily("A0030055", ["3", "17", "18"], "1999-02-03", "2001-01-01");
        AssertFamily("D0080067", ["33", "35"], "1991-06-29", "1991-06-29");
        Assert.All(Enumerable.Range(1, 17).Where(number => number != 13), number =>
        {
            PublicSource source = catalog.Sources[$"D0080076:{number}"];
            string expected = number == 3 ? "2012-05-29" : "1994-01-24";
            Assert.Equal(expected, source.PublishedDate);
            Assert.Equal(expected, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });
        Assert.DoesNotContain("D0080076:13", catalog.Sources.Keys);

        string[] handlingIds = Enumerable.Range(1, 65).Where(number => number is not 12 and not 34 and not 35 and not 36 and not 37 and not 45 and not 46 and not 60)
            .Select(number => number.ToString()).ToArray();
        Assert.Equal(57, handlingIds.Length);
        Assert.Equal(57, catalog.Sources.Keys.Count(id => id.StartsWith("D0080070:", StringComparison.Ordinal)));
        Assert.All(handlingIds, number =>
        {
            PublicSource source = catalog.Sources[$"D0080070:{number}"];
            string expected = number is "33" or "50" ? "2012-06-21" : "1992-02-21";
            Assert.Equal(expected, source.PublishedDate);
            Assert.Equal(expected, source.EffectiveDate);
            Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        });

        void AssertFamily(string pcode, string[] ids, string published, string effective)
        {
            Assert.All(ids, number =>
            {
                PublicSource source = catalog.Sources[$"{pcode}:{number}"];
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
