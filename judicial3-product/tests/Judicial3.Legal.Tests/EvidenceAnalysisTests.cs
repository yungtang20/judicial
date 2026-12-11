using Judicial3.Legal;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Questions;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class EvidenceAnalysisTests
{
    private static string FixturePublicDir() =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "public-catalog");
    [Fact]
    public void Evidence_rules_have_verified_sources_and_neutral_questions()
    {
        var facts = EvidenceCatalog.All.Select((element, index) =>
            new SyntheticFact($"F{index}", "P-A", $"合成事實：{element.Name}", [element.Id])).ToArray();
        var evidence = EvidenceCatalog.All.Select((element, index) =>
            new SyntheticEvidence($"E{index}", $"合成證據：{element.Name}", [facts[index].Id],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [element.Id] = FraudDebtAnalyzer.Supported
                })).ToArray();
        var input = new SyntheticFraudDebtCase("TEST-EVIDENCE-001", facts, evidence);

        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(input);
        Assert.All(analysis.Draft.Elements, element => Assert.Equal("NOT_DETERMINED", element.ElementStatus));
        Assert.DoesNotContain(analysis.Draft.CandidateOffenses,
            candidate => candidate.ElementIds.Any(id => id.StartsWith("EVIDENCE_", StringComparison.Ordinal)));

        PublicSourceCatalog sources = PublicSourceCatalog.LoadDirectory(
            FixturePublicDir());
        foreach (string sourceId in EvidenceCatalog.All.SelectMany(element => element.SourceIds).Distinct())
            Assert.True(sources.TryGet(sourceId, out _), $"Missing public source: {sourceId}");

        QuestionPlan plan = QuestionPlanner.Plan(analysis.Draft,
        [
            new QuestionTarget("P-V", QuestionPlanner.Victim),
            new QuestionTarget("P-S", QuestionPlanner.Suspect),
            new QuestionTarget("P-W", QuestionPlanner.Witness),
            new QuestionTarget("P-R", QuestionPlanner.Reporter)
        ]);
        Assert.Equal("UNAPPROVED_RESEARCH_DRAFT", plan.Status);
        Assert.False(plan.FieldUsePermitted);
        Assert.Contains(plan.Questions, question => question.ElementId == "EVIDENCE_ADMISSIBILITY" &&
            question.Text.Contains("如何取得", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "EVIDENCE_CORROBORATION" &&
            question.Text.Contains("獨立資料", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "EVIDENCE_DEFENDANT_METHOD" &&
            question.Text.Contains("有利文件", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "EVIDENCE_HEARSAY" &&
            question.Text.Contains("親自經歷或聽聞", StringComparison.Ordinal));
    }

    [Fact]
    public void Caller_asserted_support_does_not_establish_admissibility_or_weight()
    {
        var input = new SyntheticFraudDebtCase("TEST-EVIDENCE-SUPPORT",
            [new SyntheticFact("F1", "P-V", "合成：付款經過待查。", ["FRAUD_DECEPTION"])],
            [new SyntheticEvidence("E1", "合成對話紀錄", ["F1"],
                new Dictionary<string, string> { ["FRAUD_DECEPTION"] = FraudDebtAnalyzer.Supported })]);

        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(input);
        ElementFinding finding = FraudDebtAnalyzer.FindElement(analysis.Draft, "FRAUD_DECEPTION");
        Assert.Contains("E1", finding.EvidenceSupportIds);
        Assert.Equal("NOT_DETERMINED", finding.ElementStatus);
        Assert.Contains(analysis.Draft.EvidenceRelations, relation =>
            relation.EvidenceId == "E1" && relation.ElementId == "FRAUD_DECEPTION" &&
            relation.Direction == "SUPPORTED" && relation.DirectionStatus == "CALLER_ASSERTED_UNVERIFIED");
        Assert.Contains(analysis.Trace.Edges, edge =>
            edge.From == "evidence:E1" && edge.To == "element:FRAUD_DECEPTION" &&
            edge.Relation == "SUPPORTED" && edge.Status == "CALLER_ASSERTED_UNVERIFIED");
        Assert.Contains(analysis.Draft.Gaps, gap => gap.GapId == "GAP-EVIDENCE_ADMISSIBILITY");
        Assert.Contains(analysis.Draft.Gaps, gap => gap.GapId == "GAP-EVIDENCE_PROBATIVE_VALUE");
        Assert.Equal("WITHHELD", analysis.Draft.LegalConclusion);
        Assert.False(analysis.Draft.FieldUsePermitted);
    }

    [Fact]
    public void Confession_alone_does_not_remove_corroboration_gap()
    {
        var input = new SyntheticFraudDebtCase("TEST-CONFESSION-ONLY",
            [new SyntheticFact("F1", "P-S", "合成：只有陳述，沒有其他資料。", ["EVIDENCE_CONFESSION"])],
            [new SyntheticEvidence("E1", "合成陳述紀錄", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["EVIDENCE_CONFESSION"] = FraudDebtAnalyzer.Supported
                })]);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        Assert.Equal("WITHHELD", draft.LegalConclusion);
        Assert.Contains(draft.Gaps, gap => gap.GapId == "GAP-EVIDENCE_CORROBORATION");
        Assert.Contains(draft.Gaps, gap => gap.GapId == "GAP-EVIDENCE_ADMISSIBILITY");

        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-S", QuestionPlanner.Suspect)]);
        Assert.Contains(plan.Questions, question => question.ElementId == "EVIDENCE_DEFENDANT_METHOD" &&
            question.Purpose == "釐清事實");
    }
}
