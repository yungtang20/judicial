using Judicial3.Legal;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Questions;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class CivilRemedyAnalysisTests
{
    private static string FixturePublicDir() =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "public-catalog");
    private static SyntheticFraudDebtCase CompleteCase()
    {
        var facts = CivilRemedyCatalog.All.Select((element, index) =>
            new SyntheticFact($"F{index}", "P-A", $"合成事實：{element.Name}", [element.Id])).ToArray();
        var evidence = CivilRemedyCatalog.All.Select((element, index) =>
            new SyntheticEvidence($"E{index}", $"合成證據：{element.Name}", [facts[index].Id],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [element.Id] = FraudDebtAnalyzer.Supported
                })).ToArray();
        return new SyntheticFraudDebtCase("TEST-CIVIL-001", facts, evidence);
    }

    [Fact]
    public void Civil_candidates_and_questions_use_verified_sources()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(CompleteCase());
        string[] expected =
        [
            "CIVIL_DELAY", "CIVIL_TORT", "CIVIL_JOINT_TORT", "CIVIL_PERSONALITY", "CIVIL_DELAY_NO_FAULT",
            "CIVIL_IMPOSSIBILITY_ATTRIBUTABLE", "CIVIL_DEFECTIVE_PERFORMANCE", "CIVIL_BREACH_PERSONALITY",
            "CIVIL_PENALTY", "CIVIL_UNJUST_ENRICHMENT", "CIVIL_AGENCY", "CIVIL_JOINT_OBLIGATION"
        ];
        Assert.Equal(expected, analysis.Draft.CandidateOffenses
            .Where(candidate => candidate.CandidateId.StartsWith("CIVIL_", StringComparison.Ordinal))
            .Select(candidate => candidate.CandidateId).ToArray());
        Assert.All(analysis.Draft.CandidateOffenses, candidate => Assert.Equal("WITHHELD", candidate.Status));

        PublicSourceCatalog sources = PublicSourceCatalog.LoadDirectory(
            FixturePublicDir());
        foreach (string sourceId in CivilRemedyCatalog.All.SelectMany(element => element.SourceIds).Distinct())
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
        Assert.Contains(plan.Questions, question => question.ElementId == "TORT_JOINT" &&
            question.Text.Contains("分工", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "PERSONALITY_INJURY" &&
            question.Text.Contains("社會評價", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "CIVIL_PENALTY" &&
            question.Text.Contains("實際損害", StringComparison.Ordinal));
    }
    [Theory]
    [InlineData("CIVIL_IMPOSSIBILITY_ATTRIBUTABLE", "B0000001:226", "哪些給付已不能")]
    [InlineData("CIVIL_DEFECTIVE_PERFORMANCE", "B0000001:227", "實際給付有何差異")]
    [InlineData("CIVIL_BREACH_PERSONALITY", "B0000001:227-1", "人格權")]
    public void Breach_candidates_trace_sources_and_ask_without_deciding(
        string id, string sourceId, string questionText)
    {
        var input = new SyntheticFraudDebtCase("TEST-CIVIL-BREACH", [], []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        CandidateOffenseDraft candidate = Assert.Single(draft.CandidateOffenses, item => item.CandidateId == id);
        Assert.Equal("WITHHELD", candidate.Status);
        Assert.Contains(sourceId, candidate.SourceIds);
        Assert.Equal("NOT_DETERMINED", FraudDebtAnalyzer.FindElement(draft, id).ElementStatus);
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains(id));

        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-V", QuestionPlanner.Victim)]);
        PlannedQuestion question = Assert.Single(plan.Questions, item => item.ElementId == id);
        Assert.Contains(questionText, question.Text);
        Assert.Contains(sourceId, question.SourceIds);
        Assert.False(plan.FieldUsePermitted);
    }


    [Fact]
    public void Joint_tort_requires_causal_contribution_not_group_label()
    {
        var input = new SyntheticFraudDebtCase("TEST-CIVIL-CAUSATION",
            [new SyntheticFact("F1", "P-A", "合成：只有集團成員標籤，沒有具體分工事實。", ["TORT_JOINT"])],
            [new SyntheticEvidence("E1", "合成刑事判決摘要", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["TORT_JOINT"] = FraudDebtAnalyzer.Opposed
                })]);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        ElementFinding joint = FraudDebtAnalyzer.FindElement(draft, "TORT_JOINT");
        Assert.Equal("NOT_DETERMINED", joint.ElementStatus);
        Assert.Equal(new[] { "E1" }, joint.EvidenceOpposeIds);

        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-A", QuestionPlanner.Suspect)]);
        PlannedQuestion question = Assert.Single(plan.Questions, question => question.ElementId == "TORT_JOINT");
        Assert.Equal("釐清事實", question.Purpose);
        Assert.Contains("互相利用或補充", question.Text);
    }

    [Fact]
    public void Contributory_negligence_requires_a_causal_link_not_a_fixed_reduction()
    {
        var input = new SyntheticFraudDebtCase("TEST-CIVIL-CONTRIBUTORY",
            [new SyntheticFact("F1", "P-V", "合成：被害人未採取防範措施，但與結果無相當因果。", ["TORT_CONTRIBUTORY"])],
            [new SyntheticEvidence("E1", "合成現場與醫療資料", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["TORT_CONTRIBUTORY"] = FraudDebtAnalyzer.Opposed
                })]);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        Assert.Equal("WITHHELD", draft.LegalConclusion);
        Assert.Equal("NOT_DETERMINED", FraudDebtAnalyzer.FindElement(draft, "TORT_CONTRIBUTORY").ElementStatus);

        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-V", QuestionPlanner.Victim)]);
        PlannedQuestion question = Assert.Single(plan.Questions,
            question => question.ElementId == "TORT_CONTRIBUTORY");
        Assert.Equal("釐清事實", question.Purpose);
        Assert.Contains("相當因果關係", question.Text);
    }

    [Fact]
    public void Impossibility_review_does_not_require_due_date()
    {
        var input = new SyntheticFraudDebtCase("TEST-CIVIL-IMPOSSIBILITY",
            [new SyntheticFact("F1", "P-A", "合成：給付已不能，發生原因待確認。", ["CIVIL_DELAY_NO_FAULT"])],
            []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        CandidateOffenseDraft candidate = Assert.Single(draft.CandidateOffenses,
            item => item.CandidateId == "CIVIL_DELAY_NO_FAULT");

        Assert.DoesNotContain("CIVIL_DUE_DATE", candidate.ElementIds);
        Assert.DoesNotContain("CIVIL_NON_PERFORMANCE", candidate.ElementIds);
        Assert.Contains("B0000001:225", candidate.SourceIds);
        Assert.Equal("WITHHELD", candidate.Status);
        Assert.Equal("NOT_DETERMINED", FraudDebtAnalyzer.FindElement(draft, "CIVIL_DELAY_NO_FAULT").ElementStatus);
    }

    [Fact]
    public void Unjust_enrichment_questions_cover_both_sides_without_deciding()
    {
        var input = new SyntheticFraudDebtCase("TEST-ENRICHMENT", [], []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        CandidateOffenseDraft candidate = Assert.Single(draft.CandidateOffenses,
            item => item.CandidateId == "CIVIL_UNJUST_ENRICHMENT");
        Assert.Equal("WITHHELD", candidate.Status);
        Assert.Contains("B0000001:179", candidate.SourceIds);
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("CIVIL_UNJUST_ENRICHMENT"));

        QuestionPlan plan = QuestionPlanner.Plan(draft,
        [
            new QuestionTarget("P-V", QuestionPlanner.Victim),
            new QuestionTarget("P-S", QuestionPlanner.Suspect)
        ]);
        foreach (string participant in new[] { "P-V", "P-S" })
        {
            PlannedQuestion question = Assert.Single(plan.Questions,
                item => item.ParticipantId == participant && item.ElementId == "CIVIL_UNJUST_ENRICHMENT");
            Assert.Contains("給付目的", question.Text);
            Assert.Contains("兩者關聯", question.Text);
            Assert.Contains("B0000001:179", question.SourceIds);
        }
        Assert.False(plan.FieldUsePermitted);
    }

    [Fact]
    public void Agency_questions_preserve_authorization_and_seal_context_for_both_sides()
    {
        var input = new SyntheticFraudDebtCase("TEST-AGENCY", [], []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        CandidateOffenseDraft candidate = Assert.Single(draft.CandidateOffenses,
            item => item.CandidateId == "CIVIL_AGENCY");
        Assert.Equal("WITHHELD", candidate.Status);
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("CIVIL_AGENCY"));

        QuestionPlan plan = QuestionPlanner.Plan(draft,
        [
            new QuestionTarget("P-V", QuestionPlanner.Victim),
            new QuestionTarget("P-S", QuestionPlanner.Suspect)
        ]);
        foreach (string participant in new[] { "P-V", "P-S" })
        {
            PlannedQuestion question = Assert.Single(plan.Questions,
                item => item.ParticipantId == participant && item.ElementId == "CIVIL_AGENCY");
            Assert.Contains("授權範圍", question.Text);
            Assert.Contains("交付印鑑", question.Text);
            Assert.Contains("目的及對外表示", question.Text);
            Assert.Contains("第三人當時知道什麼", question.Text);
            Assert.Contains("可供查證的資料", question.Text);
            Assert.Contains("B0000001:169", question.SourceIds);
            Assert.Contains("B0000001:170", question.SourceIds);
        }
        Assert.False(plan.FieldUsePermitted);
    }

    [Fact]
    public void Penalty_review_preserves_actual_loss_and_reasonableness_questions()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(CompleteCase());
        CandidateOffenseDraft penalty = Assert.Single(analysis.Draft.CandidateOffenses,
            candidate => candidate.CandidateId == "CIVIL_PENALTY");
        Assert.Equal("WITHHELD", penalty.Status);
        Assert.Contains("B0000001:252", penalty.SourceIds);

        QuestionPlan plan = QuestionPlanner.Plan(analysis.Draft,
            [new QuestionTarget("P-V", QuestionPlanner.Victim)]);
        PlannedQuestion question = Assert.Single(plan.Questions,
            question => question.ElementId == "CIVIL_PENALTY");
        Assert.Contains("實際損害", question.Text);
        Assert.Contains("過高或合理", question.Text);
    }
}
