using Judicial3.Ai;
using Judicial3.Composition;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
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
    public void EveryLoop4CatalogSourceResolvesToTheProviderCatalog()
    {
        string[] sourceIds =
        [
            .. TheftCatalog.All.SelectMany(element => element.SourceIds),
            .. HarmCatalog.All.SelectMany(element => element.SourceIds),
            .. DefamationCatalog.All.SelectMany(element => element.SourceIds),
            .. DrugCatalog.All.SelectMany(element => element.SourceIds),
            .. SearchSeizureCatalog.All.SelectMany(element => element.SourceIds)
        ];
        LegalSourceCatalog catalog = ProviderLegalSourceCatalog.ToLegalSourceCatalog(
            PublicSourceCatalog.LoadDirectory(FixtureDir()).Sources.Values);

        foreach (string sourceId in sourceIds.Distinct(StringComparer.Ordinal))
        {
            string[] parts = sourceId.Split(':');
            Assert.Equal(2, parts.Length);
            string articleKey = $"{LawNames[parts[0]]}#{parts[1]}";
            LegalCitation citation = catalog.Resolve(articleKey);
            Assert.True(citation.IsVerified, $"Unresolved Loop 4 source: {articleKey}");
        }
    }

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
