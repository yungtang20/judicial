using Judicial3.Legal;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Coverage;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class CatalogSkeletonTests
{
    private static LegalSkillLayout Layout() => LegalSkillLayout.Resolve();

    [Fact]
    public void Public_snapshot_loads_and_all_hashes_verify()
    {
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(Layout().PublicKnowledgeRoot);

        Assert.True(catalog.Count > 0);
        Assert.True(catalog.TryGet("C0010001:230", out PublicSource source));
        Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        Assert.Equal(PublicSourceCatalog.ComputeTextSha256(source.Text), source.TextSha256);
    }

    [Fact]
    public void Coverage_map_is_consistent_with_public_sources()
    {
        LegalSkillLayout layout = Layout();
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(layout.PublicKnowledgeRoot);
        PoliceCoverageMap map = PoliceCoverageMap.LoadFromFile(
            Path.Combine(layout.PublicKnowledgeRoot, "police_coverage_map.json"));

        CoverageSummary summary = map.Summarize();

        Assert.Equal(14, summary.Total);
        Assert.Equal(14, summary.Provided + summary.Pending);
        Assert.Equal(12, summary.Provided);
        Assert.Equal(2, summary.Pending);
        Assert.Equal(2, summary.AdditionalAreas);
        Assert.Equal(summary.Pending, summary.PendingIds.Count);
        Assert.True(map.AdditionalAreas.ContainsKey("POLICE_POWERS"));
        map.Validate(catalog);
        Assert.Empty(map.FindMissingLegalBasis(catalog));
    }

    [Fact]
    public void Additional_area_basis_resolves_against_public_sources()
    {
        LegalSkillLayout layout = Layout();
        PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(layout.PublicKnowledgeRoot);
        PoliceCoverageMap map = PoliceCoverageMap.LoadFromFile(
            Path.Combine(layout.PublicKnowledgeRoot, "police_coverage_map.json"));

        CoverageItem powers = map.AdditionalAreas["POLICE_POWERS"];

        Assert.Equal(PoliceCoverageMap.ProvidedStatus, powers.Status);
        Assert.NotEmpty(powers.LegalBasis);
        Assert.All(powers.LegalBasis, basis => Assert.True(catalog.TryGet(basis, out _), basis));
        CoverageItem confidentiality = map.AdditionalAreas["INVESTIGATION_CONFIDENTIALITY"];
        Assert.Equal(PoliceCoverageMap.ProvidedStatus, confidentiality.Status);
        Assert.Equal("C0010028:1-15", Assert.Single(confidentiality.LegalBasis));
        Assert.True(catalog.TryGet("C0010028:1-15", out _));
    }

    [Fact]
    public void Tampered_source_text_fails_hash_validation()
    {
        const string json = """
        {"schema":"lst-public-research-sources/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED","observed_at_local_date":"2026-11-28","catalog_updated_on":"2026-11-28","history_and_effective_dates":"PARTIAL_NOT_SUFFICIENT_FOR_EVENT_TIME_APPLICABILITY","sources":[{"id":"C0010001:242","kind":"STATUTE","name":"n","url":"https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=242","text":"tampered","provenance":"test","event_date_applicability":"NOT_VERIFIED","text_sha256":"0000000000000000000000000000000000000000000000000000000000000000"}]}
        """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PublicSourceCatalog.Parse(json));

        Assert.Contains("SOURCE_TEXT_HASH_MISMATCH", error.Message);
    }

    [Fact]
    public void Provided_item_without_legal_basis_is_rejected()
    {
        const string json = """
        {"schema":"lst-police-coverage-map/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED","updated_on":"2026-11-28","items":{"CASE_INTAKE":{"status":"PROVIDED","legal_basis":[],"open_questions":[]}},"additional_areas":{}}
        """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PoliceCoverageMap.Parse(json));

        Assert.Contains("CASE_INTAKE", error.Message);
    }

    [Fact]
    public void Pending_item_citing_legal_basis_is_rejected()
    {
        const string json = """
        {"schema":"lst-police-coverage-map/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED","updated_on":"2026-11-28","items":{"CASE_DIVERSION":{"status":"PENDING","legal_basis":["C0010001:230"]}},"additional_areas":{}}
        """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PoliceCoverageMap.Parse(json));

        Assert.Contains("CASE_DIVERSION", error.Message);
        Assert.Contains("PENDING", error.Message);
    }

    [Fact]
    public void Duplicate_legal_basis_is_rejected()
    {
        const string json = """
        {"schema":"lst-police-coverage-map/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED","updated_on":"2026-11-28","items":{"CASE_INTAKE":{"status":"PROVIDED","legal_basis":["C0010001:230","C0010001:230"]}},"additional_areas":{}}
        """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PoliceCoverageMap.Parse(json));

        Assert.Contains("duplicate legal_basis", error.Message);
    }

    [Fact]
    public void Unsupported_coverage_field_is_rejected()
    {
        const string json = """
        {"schema":"lst-police-coverage-map/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED","updated_on":"2026-11-28","items":{"CASE_INTAKE":{"status":"PROVIDED","legal_basis":["C0010001:230"],"label":"案件受理"}},"additional_areas":{}}
        """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => PoliceCoverageMap.Parse(json));

        Assert.Contains("unsupported field 'label'", error.Message);
    }

    [Fact]
    public void Cross_file_duplicate_with_whitespace_difference_is_deduplicated()
    {
        string directory = CreateTempCatalogDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "a.json"), CatalogWith("C0010001:242", "條文內容"));
            File.WriteAllText(Path.Combine(directory, "b.json"), CatalogWith("C0010001:242", "條文\n內容"));

            PublicSourceCatalog catalog = PublicSourceCatalog.LoadDirectory(directory);

            Assert.Equal(1, catalog.Count);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Cross_file_conflicting_text_is_rejected()
    {
        string directory = CreateTempCatalogDirectory();
        try
        {
            File.WriteAllText(Path.Combine(directory, "a.json"), CatalogWith("C0010001:242", "甲說"));
            File.WriteAllText(Path.Combine(directory, "b.json"), CatalogWith("C0010001:242", "乙說"));

            InvalidDataException error = Assert.Throws<InvalidDataException>(
                () => PublicSourceCatalog.LoadDirectory(directory));

            Assert.Contains("Conflicting public source id 'C0010001:242'", error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void Private_knowledge_folder_contains_no_data_files()
    {
        string privateRoot = Layout().PrivateKnowledgeRoot;
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".gitignore", "PRIVATE_SOURCE.json" };

        foreach (string file in Directory.EnumerateFiles(privateRoot, "*", SearchOption.AllDirectories))
            Assert.Contains(Path.GetFileName(file), allowed);
    }

    private static string CreateTempCatalogDirectory()
    {
        string directory = Path.Combine(Path.GetTempPath(), "lsk-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static string CatalogWith(string id, string text)
    {
        string hash = PublicSourceCatalog.ComputeTextSha256(text);
        string escaped = System.Text.Json.JsonEncodedText.Encode(text).ToString();
        return $$"""
        {"schema":"lst-public-research-sources/v1","scope":"RESEARCH_ONLY_NOT_LEGAL_REVIEWED","observed_at_local_date":"2026-11-28","catalog_updated_on":"2026-11-28","history_and_effective_dates":"PARTIAL_NOT_SUFFICIENT_FOR_EVENT_TIME_APPLICABILITY","sources":[{"id":"{{id}}","kind":"STATUTE","name":"n","url":"https://law.moj.gov.tw/LawClass/LawSingle.aspx?pcode=C0010001&flno=242","text":"{{escaped}}","provenance":"test","event_date_applicability":"NOT_VERIFIED","text_sha256":"{{hash}}"}]}
        """;
    }
}