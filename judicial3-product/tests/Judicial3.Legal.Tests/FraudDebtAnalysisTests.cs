using Judicial3.Legal.Analysis;
using Judicial3.Legal.Questions;
using Judicial3.Legal.Trace;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class FraudDebtAnalysisTests
{
    private static SyntheticFraudDebtCase Case() => new(
        "TEST-FRAUD-001",
        [
            new SyntheticFact("F1", "P-B", "合成：對方稱可代為投資並保證回收。",
                ["FRAUD_DECEPTION", "FRAUD_ERROR"]),
            new SyntheticFact("F2", "P-B", "合成：被害人依指示匯款。",
                ["FRAUD_DISPOSITION", "FRAUD_DAMAGE"])
        ],
        [
            new SyntheticEvidence("E1", "合成對話紀錄", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["FRAUD_DECEPTION"] = FraudDebtAnalyzer.Supports
                }),
            new SyntheticEvidence("E2", "合成匯款與退款紀錄", ["F2"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["FRAUD_DISPOSITION"] = FraudDebtAnalyzer.Supports,
                    ["FRAUD_DAMAGE"] = FraudDebtAnalyzer.Contradicts
                })
        ]);

    [Fact]
    public void Synthetic_case_yields_withheld_analysis_without_promoting_assertions()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(Case());
        FraudDebtDraft draft = analysis.Draft;
        Assert.Equal("ANALYSIS_NOT_LEGALLY_REVIEWED", draft.Status);
        Assert.Equal("WITHHELD", draft.LegalConclusion);
        Assert.False(draft.FieldUsePermitted);
        Assert.False(draft.FormalApproved);
        Assert.False(draft.ModelAvailable);
        Assert.True(draft.RequiresHumanReview);
        Assert.Equal("NOT_VERIFIED", draft.EventDateApplicability);
        Assert.Equal(OffenseCatalog.All.Count, draft.Elements.Count);
        Assert.All(draft.Elements, element => Assert.Equal("NOT_DETERMINED", element.ElementStatus));
        Assert.All(draft.CandidateOffenses, candidate => Assert.Equal("WITHHELD", candidate.Status));

        ElementFinding deception = FraudDebtAnalyzer.FindElement(draft, "FRAUD_DECEPTION");
        Assert.Equal(new[] { "E1" }, deception.EvidenceSupportIds);
        Assert.Empty(deception.EvidenceOpposeIds);
        Assert.Equal(new[] { "F1" }, deception.RelatedFactIds);
        Assert.Equal(new[] { "C0000001:339" }, deception.SourceIds);

        ElementFinding damage = FraudDebtAnalyzer.FindElement(draft, "FRAUD_DAMAGE");
        Assert.Equal(new[] { "E2" }, damage.EvidenceOpposeIds);
        Assert.All(draft.EvidenceRelations,
            relation => Assert.Equal("CALLER_ASSERTED_UNVERIFIED", relation.DirectionStatus));
    }

    [Fact]
    public void Missing_support_becomes_a_categorised_gap_not_a_conclusion()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(Case()).Draft;
        var gaps = draft.Gaps.ToDictionary(gap => gap.GapId, StringComparer.Ordinal);
        Assert.DoesNotContain("GAP-FRAUD_DECEPTION", gaps.Keys);
        Assert.DoesNotContain("GAP-FRAUD_DISPOSITION", gaps.Keys);
        Assert.Equal("SubjectiveEvidence", gaps["GAP-FRAUD_INTENT"].Category);
        Assert.Equal("ProcedureCheck", gaps["GAP-CIVIL_DUE_DATE"].Category);
        Assert.Equal("ObjectiveTrace", gaps["GAP-FRAUD_CAUSATION"].Category);
        Assert.Contains("不得用後來未付款反推", gaps["GAP-FRAUD_KNOWLEDGE"].Text);
    }

    [Fact]
    public void Trace_links_evidence_fact_element_and_source_in_both_directions()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(Case());
        string[] path = ["evidence:E1", "fact:F1", "element:FRAUD_DECEPTION", "source:C0000001:339"];
        foreach ((string left, string right) in path.Zip(path.Skip(1)))
        {
            int shared = analysis.Trace.Neighbors[left].Intersect(analysis.Trace.Neighbors[right]).Single();
            TraceEdge edge = analysis.Trace.Edges[shared];
            Assert.Equal(new[] { left, right }.ToHashSet(), new[] { edge.From, edge.To }.ToHashSet());
        }
        Assert.Contains(analysis.Trace.Edges, edge =>
            edge.From == "evidence:E2" && edge.To == "element:FRAUD_DAMAGE" && edge.Relation == "CONTRADICTS");
        Assert.All(analysis.Trace.Edges, edge => Assert.False(string.IsNullOrWhiteSpace(edge.Status)));
    }

    [Fact]
    public void Trace_rejects_a_question_that_references_unknown_evidence()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(Case());
        var question = new TraceQuestion("Q-X", "FRAUD_DECEPTION", "P-B", ["E404"], []);
        LegalAnalysisException error = Assert.Throws<LegalAnalysisException>(() =>
            TraceGraph.Build(Case(), analysis.Draft, [question]));
        Assert.Equal("TRACE_REFERENCE_NOT_FOUND", error.Code);
    }

    [Fact]
    public void Trace_rejects_evidence_not_disclosed_to_the_question_person()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(Case());
        var question = new TraceQuestion("Q-X", "FRAUD_DECEPTION", "P-B", ["E1"], []);

        LegalAnalysisException error = Assert.Throws<LegalAnalysisException>(() =>
            TraceGraph.Build(Case(), analysis.Draft, [question]));

        Assert.Equal("TRACE_QUESTION_EVIDENCE_NOT_DISCLOSED", error.Code);
    }

    [Fact]
    public void Trace_links_only_evidence_disclosed_to_the_question_person()
    {
        SyntheticFraudDebtCase input = Case();
        var disclosed = input with
        {
            Evidence =
            [
                input.Evidence[0] with { DisclosedTo = ["P-B"] },
                input.Evidence[1]
            ]
        };
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(disclosed);
        var question = new TraceQuestion("Q-X", "FRAUD_DECEPTION", "P-B", ["E1"], []);

        TraceGraphResult trace = TraceGraph.Build(disclosed, analysis.Draft, [question]);

        Assert.Contains(trace.Edges, edge => edge.From == "question:Q-X" && edge.To == "evidence:E1" &&
            edge.Relation == "REVIEWS_DISCLOSED_EVIDENCE" && edge.Status == "CALLER_ASSERTED_UNVERIFIED");
        var wrongPerson = question with { PersonId = "P-A" };
        Assert.Equal("TRACE_QUESTION_EVIDENCE_NOT_DISCLOSED", Assert.Throws<LegalAnalysisException>(() =>
            TraceGraph.Build(disclosed, analysis.Draft, [wrongPerson])).Code);
    }

    [Fact]
    public void Question_plan_covers_elements_by_role_and_stays_neutral()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(Case()).Draft;
        QuestionPlan plan = QuestionPlanner.Plan(draft,
        [
            new QuestionTarget("P-B", QuestionPlanner.Victim),
            new QuestionTarget("P-A", QuestionPlanner.Suspect),
            new QuestionTarget("P-C", QuestionPlanner.Other)
        ]);

        Assert.Equal("UNAPPROVED_RESEARCH_DRAFT", plan.Status);
        Assert.False(plan.FieldUsePermitted);
        Assert.NotEmpty(plan.Questions);
        Assert.All(plan.Questions, question =>
        {
            Assert.False(question.BasisIsVerbatim);
            Assert.StartsWith("研究依據：", question.Basis);
            Assert.DoesNotContain("{{", question.Text);
        });
        PlannedQuestion dueDate = Assert.Single(plan.Questions,
            question => question.ElementId == "CIVIL_DUE_DATE" && question.Role == QuestionPlanner.Victim);
        Assert.All(new[] { "若沒有", "催告", "訴狀", "支付命令", "送達" },
            term => Assert.Contains(term, dueDate.Text));
        Assert.Equal(new[] { "B0000001:229" }, dueDate.SourceIds);

        Assert.DoesNotContain(plan.Questions, question =>
            question.Role == QuestionPlanner.Other &&
            (question.Text.Contains("涉嫌", StringComparison.Ordinal) ||
             question.Text.Contains("犯罪", StringComparison.Ordinal)));
        Assert.Contains("FRAUD_KNOWLEDGE", plan.Coverage.Select(item => item.ElementId));
        Assert.Contains("FRAUD_ATTEMPT", plan.UncoveredElementIds);
        Assert.Equal(0d, plan.DuplicateRate);
    }

    [Fact]
    public void Other_role_does_not_claim_evidence_is_missing_when_evidence_exists()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(Case()).Draft;
        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-C", QuestionPlanner.Other)]);
        PlannedQuestion question = Assert.Single(plan.Questions,
            item => item.ElementId == "FRAUD_DECEPTION");
        Assert.Contains("E1", FraudDebtAnalyzer.FindElement(draft, "FRAUD_DECEPTION").EvidenceSupportIds);
        Assert.DoesNotContain("缺少", question.Text);
        Assert.Contains("文件", question.Text);
        Assert.False(plan.FieldUsePermitted);
    }

    [Fact]
    public void Opposing_evidence_alone_does_not_imply_a_conflict()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(Case()).Draft;
        QuestionPlan plan = QuestionPlanner.Plan(draft,
            [new QuestionTarget("P-B", QuestionPlanner.Victim)]);
        PlannedQuestion damage = Assert.Single(plan.Questions,
            question => question.ElementId == "FRAUD_DAMAGE");
        Assert.Equal("釐清事實", damage.Purpose);
        Assert.Equal("NOT_DETERMINED", FraudDebtAnalyzer.FindElement(draft, "FRAUD_DAMAGE").ElementStatus);
    }

    [Fact]
    public void Supporting_and_opposing_evidence_sets_conflict_purpose()
    {
        var input = new SyntheticFraudDebtCase("TEST-CONFLICT",
            [new SyntheticFact("F1", "P-B", "合成：損害事實待查。", ["FRAUD_DAMAGE"])],
            [
                new SyntheticEvidence("E1", "合成支持資料", ["F1"],
                    new Dictionary<string, string> { ["FRAUD_DAMAGE"] = FraudDebtAnalyzer.Supports }),
                new SyntheticEvidence("E2", "合成反對資料", ["F1"],
                    new Dictionary<string, string> { ["FRAUD_DAMAGE"] = FraudDebtAnalyzer.Contradicts })
            ]);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-B", QuestionPlanner.Victim)]);
        PlannedQuestion damage = Assert.Single(plan.Questions, question => question.ElementId == "FRAUD_DAMAGE");
        Assert.Equal("矛盾", damage.Purpose);
        Assert.Equal("NOT_DETERMINED", FraudDebtAnalyzer.FindElement(draft, "FRAUD_DAMAGE").ElementStatus);
        Assert.False(plan.FieldUsePermitted);
    }

    [Fact]
    public void Invalid_question_targets_fail_closed()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(Case()).Draft;
        foreach (string id in new[] { "", "P B", "P;B", new string('X', 65) })
        {
            Assert.Equal("INVALID_QUESTION_TARGET", Assert.Throws<LegalAnalysisException>(() =>
                QuestionPlanner.Plan(draft, [new QuestionTarget(id, QuestionPlanner.Victim)])).Code);
        }
        Assert.Equal("INVALID_QUESTION_TARGET", Assert.Throws<LegalAnalysisException>(() =>
            QuestionPlanner.Plan(draft, [new QuestionTarget("P-A", "Judge")])).Code);
        Assert.Equal("INVALID_QUESTION_LIMIT", Assert.Throws<LegalAnalysisException>(() =>
            QuestionPlanner.Plan(draft, [new QuestionTarget("P-A", QuestionPlanner.Victim)], 37)).Code);
    }

    [Fact]
    public void Withdrawing_or_adding_evidence_marks_analysis_and_questions_stale()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(Case());
        QuestionPlan plan = QuestionPlanner.Plan(analysis.Draft,
        [
            new QuestionTarget("P-B", QuestionPlanner.Victim),
            new QuestionTarget("P-A", QuestionPlanner.Suspect)
        ]);

        EvidenceStaleness withdrawn = EvidenceInvalidation.Assess(analysis.Draft, plan,
            [new EvidenceChange("E1", EvidenceChangeKind.Withdrawn, [])]);
        Assert.True(withdrawn.RequiresRecompute);
        Assert.Equal(new[] { "FRAUD_DECEPTION" }, withdrawn.AffectedElementIds);
        Assert.Contains("Q-P-B-FRAUD_DECEPTION", withdrawn.AffectedQuestionIds);
        Assert.Equal(new[] { "FRAUD_TAKING" }, withdrawn.AffectedCandidateIds);
        Assert.Equal("EVIDENCE_WITHDRAWN:E1", Assert.Single(withdrawn.Reasons));

        EvidenceStaleness added = EvidenceInvalidation.Assess(analysis.Draft, plan,
            [new EvidenceChange("E9", EvidenceChangeKind.Added, ["FRAUD_KNOWLEDGE"])]);
        Assert.True(added.RequiresRecompute);
        Assert.Equal(new[] { "FRAUD_KNOWLEDGE" }, added.AffectedElementIds);
        Assert.Contains("Q-P-A-FRAUD_KNOWLEDGE", added.AffectedQuestionIds);
        Assert.Empty(added.AffectedCandidateIds);
        Assert.Equal("WITHHELD", analysis.Draft.LegalConclusion);
        Assert.Contains(analysis.Draft.EvidenceRelations, relation => relation.EvidenceId == "E1");
    }

    [Fact]
    public void Unknown_evidence_change_without_elements_fails_closed()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(Case()).Draft;
        Assert.Equal("EVIDENCE_NOT_FOUND", Assert.Throws<LegalAnalysisException>(() =>
            EvidenceInvalidation.Assess(draft, null,
                [new EvidenceChange("E404", EvidenceChangeKind.Withdrawn, [])])).Code);
        Assert.Equal("UNKNOWN_ELEMENT_ID", Assert.Throws<LegalAnalysisException>(() =>
            EvidenceInvalidation.Assess(draft, null,
                [new EvidenceChange("E9", EvidenceChangeKind.Added, ["FRAUD_UNKNOWN"])])).Code);
    }

    [Fact]
    public void Analyzer_rejects_non_synthetic_cases_and_broken_references()
    {
        var real = new SyntheticFraudDebtCase("CASE-001", [], []);
        Assert.Equal("SYNTHETIC_CASE_ID_REQUIRED",
            Assert.Throws<LegalAnalysisException>(() => FraudDebtAnalyzer.Analyze(real)).Code);

        var missingFact = new SyntheticFraudDebtCase("TEST-X", [],
            [new SyntheticEvidence("E1", "合成", ["F404"], new Dictionary<string, string>())]);
        Assert.Equal("EVIDENCE_FACT_NOT_FOUND",
            Assert.Throws<LegalAnalysisException>(() => FraudDebtAnalyzer.Analyze(missingFact)).Code);

        var unknownDirection = new SyntheticFraudDebtCase("TEST-X",
            [new SyntheticFact("F1", "P-A", "合成", ["FRAUD_DECEPTION"])],
            [new SyntheticEvidence("E1", "合成", ["F1"],
                new Dictionary<string, string> { ["FRAUD_DECEPTION"] = "GUILTY" })]);
        Assert.Equal("INVALID_EVIDENCE_DIRECTION",
            Assert.Throws<LegalAnalysisException>(() => FraudDebtAnalyzer.Analyze(unknownDirection)).Code);

        var unknownElement = new SyntheticFraudDebtCase("TEST-X",
            [new SyntheticFact("F1", "P-A", "合成", ["FRAUD_UNKNOWN"])], []);
        Assert.Equal("UNKNOWN_ELEMENT_ID",
            Assert.Throws<LegalAnalysisException>(() => FraudDebtAnalyzer.Analyze(unknownElement)).Code);
    }
}
