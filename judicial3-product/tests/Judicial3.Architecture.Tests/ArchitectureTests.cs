using System.Reflection;
using NetArchTest.Rules;
using Xunit;

namespace Judicial3.Architecture.Tests;

public sealed class ArchitectureTests
{
    [Fact]
    public void DomainDoesNotDependOnOtherJudicial3AssembliesOrPackages()
    {
        // Domain is the innermost layer: no judicial3 sibling, no Sqlite, no WebView2.
        var result = Types.InAssembly(typeof(Judicial3.Domain.CaseRecord).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Judicial3.Application",
                "Judicial3.Storage",
                "Judicial3.Composition",
                "Judicial3.Desktop",
                "Microsoft.Data.Sqlite",
                "Microsoft.Web.WebView2")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void ApplicationDoesNotDependOnStorageDesktopOrPackages()
    {
        var result = Types.InAssembly(typeof(Judicial3.Application.CaseApplication).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Judicial3.Storage",
                "Judicial3.Composition",
                "Judicial3.Desktop",
                "Microsoft.Data.Sqlite",
                "Microsoft.Web.WebView2")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void OnlyDesktopReferencesWebView2()
    {
        var inner = new[]
        {
            typeof(Judicial3.Domain.CaseRecord).Assembly,
            typeof(Judicial3.Application.CaseApplication).Assembly,
            typeof(Judicial3.Storage.SourceStore).Assembly,
            typeof(Judicial3.Composition.CaseHost).Assembly
        };
        foreach (var assembly in inner)
        {
            var result = Types.InAssembly(assembly)
                .ShouldNot()
                .HaveDependencyOnAny("Microsoft.Web.WebView2")
                .GetResult();

            Assert.True(result.IsSuccessful, Format(result));
        }

        Assembly? desktop = Assembly.Load(new AssemblyName("Judicial3.Desktop"));
        Assert.NotNull(desktop);
        using var definition = Mono.Cecil.AssemblyDefinition.ReadAssembly(desktop!.Location);
        bool hasWebView2 = definition.MainModule.AssemblyReferences.Any(r => r.Name == "Microsoft.Web.WebView2.WinForms");
        Assert.True(hasWebView2, "Judicial3.Desktop 應參考 Microsoft.Web.WebView2。");
    }

    [Fact]
    public void DesktopDoesNotDependOnStorage()
    {
        // Desktop 只與 Application 層對話；儲存實作只在組裝根 Judicial3.Composition 綁定。
        Assembly desktop = Assembly.Load(new AssemblyName("Judicial3.Desktop"));

        var result = Types.InAssembly(desktop)
            .ShouldNot()
            .HaveDependencyOnAny("Judicial3.Storage", "Microsoft.Data.Sqlite")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));

        using var definition = Mono.Cecil.AssemblyDefinition.ReadAssembly(desktop.Location);
        bool referencesStorage = definition.MainModule.AssemblyReferences.Any(reference => reference.Name == "Judicial3.Storage");
        Assert.False(referencesStorage, "Judicial3.Desktop 不得參考 Judicial3.Storage 組件。");
    }

    [Fact]
    public void StorageDoesNotDependOnDesktopOrComposition()
    {
        // 相依方向只有 Composition → Storage；反向（Storage → Composition）會形成循環。
        var result = Types.InAssembly(typeof(Judicial3.Storage.SourceStore).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("Judicial3.Desktop", "Judicial3.Composition")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));
    }

    [Fact]
    public void AiDoesNotTouchTheCaseDatabase()
    {
        // AI 組件（含出站 gateway）不得碰案件資料庫；
        // 草稿入庫只由 Desktop 命令層經 Application 層做（Q6：AI Gateway 不操作資料庫）。
        var result = Types.InAssembly(typeof(Judicial3.Ai.AiResult).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Judicial3.Storage",
                "Judicial3.Application",
                "Judicial3.Domain",
                "Microsoft.Data.Sqlite")
            .GetResult();

        Assert.True(result.IsSuccessful, Format(result));

        using var definition = Mono.Cecil.AssemblyDefinition.ReadAssembly(typeof(Judicial3.Ai.AiResult).Assembly.Location);
        bool referencesDatabase = definition.MainModule.AssemblyReferences
            .Any(reference => reference.Name is "Judicial3.Storage" or "Microsoft.Data.Sqlite");
        Assert.False(referencesDatabase, "Judicial3.Ai 不得參考案件資料庫（Judicial3.Storage / Microsoft.Data.Sqlite）。");
    }

    [Fact]
    public void OnlyLegalSourcesSubNamespaceTouchesSnapshotDatabaseOrOfficialDownloads()
    {
        // 官方法源快照與候選下載是 Legal 內唯一允許 SQLite／HttpClient 的邊界；
        // 其餘 Legal 型別維持純邏輯，Refresh 也必須由呼叫端注入 HttpClient（無環境網路）。
        var assembly = typeof(Judicial3.Legal.Sources.LawSnapshot).Assembly;
        Type[] dependents = Types.InAssembly(assembly)
            .That().HaveDependencyOnAny("Microsoft.Data.Sqlite", "System.Net.Http")
            .GetTypes()
            .ToArray();

        Assert.Contains(typeof(Judicial3.Legal.Sources.LawSnapshot), dependents);
        Assert.All(dependents, type =>
            Assert.StartsWith("Judicial3.Legal.Sources", type.Namespace ?? string.Empty, StringComparison.Ordinal));
    }

    [Fact]
    public void NonSourcesLegalNamespacesStayPureOfDatabaseAndNetwork()
    {
        // 只有 Legal.Sources 可碰 SQLite／HttpClient；Analysis、Trace、Questions、Police
        // 必須維持純邏輯，官方下載與快照只能由呼叫端注入。
        var assembly = typeof(Judicial3.Legal.Sources.LawSnapshot).Assembly;
        string[] pureNamespaces =
        [
            "Judicial3.Legal.Analysis",
            "Judicial3.Legal.Trace",
            "Judicial3.Legal.Questions",
            "Judicial3.Legal.Police"
        ];
        Type[] dependents = Types.InAssembly(assembly)
            .That().HaveDependencyOnAny("Microsoft.Data.Sqlite", "System.Net.Http")
            .GetTypes()
            .Where(type => pureNamespaces.Any(ns =>
                string.Equals(type.Namespace, ns, StringComparison.Ordinal) ||
                (type.Namespace?.StartsWith(ns + ".", StringComparison.Ordinal) ?? false)))
            .ToArray();

        Assert.Empty(dependents);
    }

    [Fact]
    public void GatewayFactoryDefaultsToRealCaseAndBlocksUnapprovedEgress()
    {
        var keys = new Judicial3.Ai.InMemoryAiKeyProvider();
        keys.Save("ai-api-key", "test-only");
        using var http = new HttpClient();
        var gateway = Judicial3.Composition.CaseHost.BuildAiGateway(Guid.NewGuid(), "Gemini", keys, http);

        var prepared = gateway.PrepareAnalysis("test-model", "完全虛構的測試文字", [], "測試指令");

        Assert.Equal(Judicial3.Ai.EgressStance.Real, gateway.Stance);
        Assert.Equal(Judicial3.Ai.PolicyDecision.Block, prepared.Preview.Decision);
    }

    [Fact]
    public void GatewayFactoryRejectsUnknownProviderInsteadOfSilentlySelectingAnother()
    {
        using var http = new HttpClient();
        Assert.Throws<ArgumentException>(() =>
            Judicial3.Composition.CaseHost.BuildAiGateway(
                Guid.NewGuid(), "unknown", new Judicial3.Ai.InMemoryAiKeyProvider(), http));
    }

    private static string Format(NetArchTest.Rules.TestResult result) =>
        result.FailingTypeNames is null ? "(no failing type names reported)" : string.Join(", ", result.FailingTypeNames);
}
