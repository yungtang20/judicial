using Judicial3.Ai;
using Judicial3.Legal.Analysis;
using Xunit;

namespace Judicial3.Architecture.Tests;

public sealed class Loop4LegalSourceCoverageTests
{
    private static readonly IReadOnlyDictionary<string, string> LawNames =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["C0000001"] = "中華民國刑法",
            ["C0000008"] = "毒品危害防制條例",
            ["C0010001"] = "刑事訴訟法"
        };

    [Fact]
    public void EveryLoop4CatalogSourceResolvesToTheFrozenManifest()
    {
        string[] sourceIds =
        [
            .. TheftCatalog.All.SelectMany(element => element.SourceIds),
            .. HarmCatalog.All.SelectMany(element => element.SourceIds),
            .. DefamationCatalog.All.SelectMany(element => element.SourceIds),
            .. DrugCatalog.All.SelectMany(element => element.SourceIds),
            .. SearchSeizureCatalog.All.SelectMany(element => element.SourceIds)
        ];
        var catalog = LegalSourceCatalog.LoadFromFile(ManifestPath());

        foreach (string sourceId in sourceIds.Distinct(StringComparer.Ordinal))
        {
            string[] parts = sourceId.Split(':');
            Assert.Equal(2, parts.Length);
            string articleKey = $"{LawNames[parts[0]]}#{parts[1]}";
            LegalCitation citation = catalog.Resolve(articleKey);
            Assert.True(citation.IsVerified, $"Unresolved Loop 4 source: {articleKey}");
        }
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
