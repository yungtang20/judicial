using System.Security.Cryptography;
using System.Text;
using Judicial3.Application;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Legal;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Police;
using Judicial3.Legal.Questions;
using Xunit;

namespace Judicial3.Architecture.Tests;

/// <summary>
/// GATE-09 介接：主程式以案件資料庫的虛構案件驅動 Legal 模組，並把研究草稿落庫；
/// 同時確認產品內沒有第二份公開法源目錄，載入路徑只有 LegalSkillLayout 一處。
/// </summary>
public sealed class LegalSkillContractFlowTests
{
    [Fact]
    public void SyntheticCaseDrivesAnalysisQuestionsAndTraceThenPersistsAndGoesStale()
    {
        string dir = Path.Combine(Path.GetTempPath(), "judicial3-legal-flow-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        var application = CaseHost.OpenOrCreate(dir);
        CaseSummary summary = application.CreateCase(DateTimeOffset.UtcNow, "完全虛構法律流程");
        SourceRecord source = application.AppendSource(summary.Id, 0, "虛構甲陳稱交付價金後未收到商品。", DateTimeOffset.UtcNow);
        Participant participant = application.AddParticipant(summary.Id, "虛構甲", ParticipantRole.Victim, []);

        string caseKey = "TEST-" + summary.Id.Value.ToString("N");
        string personKey = participant.Id.Value.ToString("D");
        var input = new SyntheticFraudDebtCase(
            caseKey,
            [new SyntheticFact("F1", personKey, "虛構甲已交付價金", ["FRAUD_DISPOSITION", "CIVIL_OBLIGATION"])],
            [new SyntheticEvidence("E1", "虛構轉帳紀錄", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal) { ["FRAUD_DISPOSITION"] = FraudDebtAnalyzer.Supported })]);

        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(input);
        Assert.Equal(FraudDebtAnalyzer.NotLegallyReviewed, analysis.Draft.Status);
        Assert.Equal(FraudDebtAnalyzer.Withheld, analysis.Draft.LegalConclusion);
        Assert.False(analysis.Draft.FieldUsePermitted);
        Assert.True(analysis.Draft.RequiresHumanReview);
        Assert.All(analysis.Draft.Elements, element => Assert.Equal(FraudDebtAnalyzer.NotDetermined, element.ElementStatus));
        Assert.All(analysis.Draft.CandidateOffenses, candidate => Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status));
        Assert.Contains(analysis.Draft.Gaps, gap => gap.ElementIds.Contains("FRAUD_KNOWLEDGE"));

        QuestionPlan plan = QuestionPlanner.Plan(analysis.Draft, [new QuestionTarget(personKey, "Victim")]);
        Assert.Equal(QuestionPlanner.UnapprovedDraft, plan.Status);
        Assert.False(plan.FieldUsePermitted);
        Assert.NotEmpty(plan.Questions);
        Assert.All(plan.Questions, question => Assert.Equal(personKey, question.ParticipantId));
        Assert.All(plan.Questions, question => Assert.DoesNotContain("已構成", question.Text));
        Assert.Contains(plan.Coverage, coverage => coverage.ElementId == "FRAUD_DECEPTION");

        Assert.NotEmpty(analysis.Trace.Edges);
        Assert.All(analysis.Trace.Edges, edge => Assert.Contains(edge.Status,
            new[]
            {
                "CALLER_ASSERTED_UNVERIFIED", "EVENT_DATE_APPLICABILITY_UNVERIFIED",
                "RESEARCH_LINK_UNVERIFIED", "RETIRED_DRAFT", "PROCEDURE_APPLICABILITY_UNVERIFIED"
            }));

        AnalysisRunRecord run = application.AddAnalysisRun(
            summary.Id, source.Revision, "research-port", "none",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Text))),
            null, null, true, System.Text.Json.JsonSerializer.Serialize(analysis.Draft),
            analysis.Draft.Elements.Select(element => new AnalysisElementInput(
                "詐欺取財（研究候選）", element.Name, string.Empty, string.Empty,
                ElementStatus.Unknown, ElementInference.SourceMissing, [])).ToArray(),
            analysis.Draft.Gaps.Select(gap => new AnalysisGapInput(
                Enum.Parse<GapCategory>(gap.Category), gap.Text)).ToArray(),
            DateTimeOffset.UtcNow);

        AnalysisRunView stored = Assert.Single(application.ListAnalysisRuns(summary.Id));
        Assert.Equal(run.RunId, stored.Run.RunId);
        Assert.False(stored.IsStale);
        Assert.Equal(analysis.Draft.Elements.Count, stored.Elements.Count);

        application.AppendSource(summary.Id, source.Revision, "虛構補述：另有一筆匯款紀錄。", DateTimeOffset.UtcNow);
        AnalysisRunView reopened = Assert.Single(CaseHost.OpenOrCreate(dir).ListAnalysisRuns(summary.Id));
        Assert.True(reopened.IsStale);
        Assert.Equal(source.Revision, reopened.Run.SourceRevision);
    }

    [Fact]
    public void OnlyOnePublicSourceCatalogTreeExistsInsideTheProduct()
    {
        LegalSkillLayout layout = LegalSkillLayout.Resolve();
        DirectoryInfo? repositoryRoot = new(layout.SkillRoot);
        while (repositoryRoot is not null && !Directory.Exists(Path.Combine(repositoryRoot.FullName, "judicial3-product")))
            repositoryRoot = repositoryRoot.Parent;
        string productRoot = Path.Combine(
            repositoryRoot?.FullName ?? throw new DirectoryNotFoundException("Repository root not found."),
            "judicial3-product");

        string[] copies = Directory
            .EnumerateFiles(productRoot, "*_public_sources.json", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal) &&
                           !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToArray();
        Assert.Empty(copies);
    }
}
