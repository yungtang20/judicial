using System.Text.Json.Nodes;
using Judicial3.Legal.Catalog;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class ProvenanceIntegrityTests
{
    [Fact]
    public void Snapshot_provenance_is_consistent()
    {
        ProvenanceReport report = ProvenanceIntegrity.Verify(CreateFixtureSkillRoot());

        Assert.True(report.IsConsistent, Describe(report));
        Assert.Equal(8, report.CatalogCount);
        Assert.True(report.SourceRows > 0);
    }

    [Fact]
    public void Consistent_snapshot_passes()
    {
        using TempSkillRoot skill = TempSkillRoot.Create();

        ProvenanceReport report = ProvenanceIntegrity.Verify(skill.Root);

        Assert.True(report.IsConsistent, Describe(report));
        Assert.Equal(1, report.CatalogCount);
        Assert.Equal(1, report.SourceRows);
        Assert.Contains("C0010001:242", report.SourceIds);
    }

    [Fact]
    public void Coverage_hash_drift_is_reported()
    {
        using TempSkillRoot skill = TempSkillRoot.Create();
        File.AppendAllText(skill.CoveragePath, "\n");

        ProvenanceReport report = ProvenanceIntegrity.Verify(skill.Root);

        Assert.False(report.IsConsistent);
        Assert.Contains(report.Mismatches, mismatch =>
            mismatch.Path == "police_coverage_map.json" && mismatch.Detail == "sha256 mismatch");
    }

    [Fact]
    public void Unknown_legal_basis_is_reported()
    {
        using TempSkillRoot skill = TempSkillRoot.Create();
        skill.WriteCoverage(
            """
            "CASE_INTAKE":{"status":"PROVIDED","legal_basis":["C0010001:999"]}
            """);
        skill.RefreshProvenance();

        ProvenanceReport report = ProvenanceIntegrity.Verify(skill.Root);

        Assert.False(report.IsConsistent);
        Assert.Contains(report.Mismatches, mismatch =>
            mismatch.Path == "CASE_INTAKE" && mismatch.Detail.Contains("C0010001:999"));
    }

    [Fact]
    public void Missing_provenance_file_is_reported()
    {
        using TempSkillRoot skill = TempSkillRoot.Create();
        File.Delete(skill.ProvenancePath);

        ProvenanceReport report = ProvenanceIntegrity.Verify(skill.Root);

        Assert.False(report.IsConsistent);
        Assert.Contains(report.Mismatches, mismatch => mismatch.Path == "PROVENANCE.json");
    }

    private static string CreateFixtureSkillRoot()
    {
        string root = Path.Combine(Path.GetTempPath(), "lsk-prov-fixture-" + Guid.NewGuid().ToString("N"));
        string publicDir = Path.Combine(root, "knowledge", "public");
        Directory.CreateDirectory(publicDir);
        foreach (string file in Directory.EnumerateFiles(FixturePublicDir()))
        {
            File.Copy(file, Path.Combine(publicDir, Path.GetFileName(file)));
        }

        return root;
    }

    private static string FixturePublicDir() =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "public-catalog");

    private static string Describe(ProvenanceReport report) =>
        string.Join("; ", report.Mismatches.Select(mismatch => $"{mismatch.Path}: {mismatch.Detail}"));

    private sealed class TempSkillRoot : IDisposable
    {
        private const string SourceText = "扣押，應制作收據。";

        private TempSkillRoot(string root)
        {
            Root = root;
            PublicRoot = Path.Combine(root, "knowledge", "public");
            Directory.CreateDirectory(PublicRoot);
        }

        public string Root { get; }

        public string PublicRoot { get; }

        public string CatalogPath => Path.Combine(PublicRoot, "test_public_sources.json");

        public string CoveragePath => Path.Combine(PublicRoot, "police_coverage_map.json");

        public string ProvenancePath => Path.Combine(PublicRoot, "PROVENANCE.json");

        public static TempSkillRoot Create()
        {
            var skill = new TempSkillRoot(Path.Combine(Path.GetTempPath(), "lsk-prov-" + Guid.NewGuid().ToString("N")));
            skill.WriteCatalog();
            skill.WriteCoverage(
                """
                "CASE_INTAKE":{"status":"PROVIDED","legal_basis":["C0010001:242"]}
                """);
            skill.RefreshProvenance();
            return skill;
        }

        public void WriteCoverage(string entries)
        {
            File.WriteAllText(
                CoveragePath,
                "{\"schema\":\"lst-police-coverage-map/v1\"," +
                "\"scope\":\"RESEARCH_ONLY_NOT_LEGAL_REVIEWED\"," +
                "\"updated_on\":\"2026-11-28\"," +
                "\"items\":{" + entries + "}," +
                "\"additional_areas\":{}}");
        }

        public void RefreshProvenance()
        {
            string catalogHash = ProvenanceIntegrity.ComputeFileSha256(CatalogPath);
            string coverageHash = ProvenanceIntegrity.ComputeFileSha256(CoveragePath);
            var provenance = new JsonObject
            {
                ["schema"] = ProvenanceIntegrity.ExpectedSchema,
                ["files"] = new JsonObject
                {
                    ["test_public_sources.json"] = new JsonObject
                    {
                        ["sha256"] = catalogHash,
                        ["sources"] = 1
                    },
                    ["police_coverage_map.json"] = new JsonObject
                    {
                        ["sha256"] = coverageHash,
                        ["items"] = 1,
                        ["provided"] = 1,
                        ["pending"] = 0
                    }
                }
            };
            File.WriteAllText(ProvenancePath, provenance.ToJsonString());
        }

        private void WriteCatalog()
        {
            var document = new JsonObject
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
                        ["text"] = SourceText,
                        ["provenance"] = "SYNTHETIC_TEST",
                        ["event_date_applicability"] = "NOT_VERIFIED",
                        ["text_sha256"] = PublicSourceCatalog.ComputeTextSha256(SourceText)
                    }
                }
            };
            File.WriteAllText(CatalogPath, document.ToJsonString());
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}