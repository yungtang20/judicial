using Judicial3.Legal.Analysis;
using Judicial3.Legal.Questions;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class CandidateSelectionTests
{
    [Fact]
    public void Selection_excludes_unrelated_candidates_and_scopes_questions()
    {
        var input = new SyntheticFraudDebtCase("TEST-SELECT-THEFT",
            [new SyntheticFact("F1", "P1", "虛構：有人移動他人物品。", ["THEFT_TAKING"])],
            [new SyntheticEvidence("E1", "虛構監視器紀錄", ["F1"],
                new Dictionary<string, string> { ["THEFT_TAKING"] = FraudDebtAnalyzer.Insufficient })]);

        CandidateSelectionResult selection = CandidateSelection.Select(input, FraudDebtAnalyzer.Analyze(input).Draft);
        QuestionPlan plan = QuestionPlanner.Plan(selection.ScopedDraft,
            [new QuestionTarget("P1", QuestionPlanner.Suspect)], elementScope: selection.ScopedElementIds);

        SelectedCandidate candidate = Assert.Single(selection.Candidates);
        Assert.Equal("THEFT", candidate.CandidateId);
        Assert.Equal(["THEFT_TAKING"], candidate.MatchedElementIds);
        Assert.Single(selection.ScopedDraft.CandidateOffenses);
        Assert.DoesNotContain(selection.ScopedDraft.Elements, element => element.ElementId == "HOMICIDE_ACT");
        Assert.Contains(plan.Questions, question => question.ElementId == "THEFT_INTENT");
        Assert.DoesNotContain(plan.Questions, question => question.ElementId == "FRAUD_DECEPTION");
    }

    [Fact]
    public void Selection_keeps_explicit_alternative_and_shared_candidates()
    {
        var input = new SyntheticFraudDebtCase("TEST-SELECT-EXPLICIT",
            [new SyntheticFact("F1", "P1", "虛構：有人陳述一項事實。", ["DEFAMATION_STATEMENT"])], [],
            CandidateIds: ["PUBLIC_INSULT"]);

        CandidateSelectionResult selection = CandidateSelection.Select(input, FraudDebtAnalyzer.Analyze(input).Draft);

        Assert.Equal(["DEFAMATION", "PUBLIC_INSULT"], selection.Candidates.Select(candidate => candidate.CandidateId).ToArray());
        Assert.Equal(["DEFAMATION_STATEMENT"], selection.Candidates[0].MatchedElementIds);
        Assert.Empty(selection.Candidates[1].MatchedElementIds);
        Assert.Contains("INSULT_PUBLIC", selection.ScopedElementIds);
    }

    [Fact]
    public void Selection_sorts_by_matched_count_then_ratio_and_preserves_opposition_as_unverified()
    {
        var input = new SyntheticFraudDebtCase("TEST-SELECT-HOMICIDE",
            [new SyntheticFact("F1", "P1", "虛構：死亡與親屬關係待查。",
                ["HOMICIDE_ACT", "HOMICIDE_RESULT", "HOMICIDE_ASCENDANT"])],
            [new SyntheticEvidence("E1", "虛構反證", ["F1"],
                new Dictionary<string, string> { ["HOMICIDE_RESULT"] = FraudDebtAnalyzer.Contradicts })]);

        CandidateSelectionResult selection = CandidateSelection.Select(input, FraudDebtAnalyzer.Analyze(input).Draft);

        Assert.Equal(["HOMICIDE_ASCENDANT", "HOMICIDE"], selection.Candidates.Select(candidate => candidate.CandidateId).ToArray());
        Assert.Equal(3, selection.Candidates[0].MatchedElementIds.Count);
        Assert.Equal(1, selection.Candidates[0].MatchRatio);
        Assert.All(selection.ScopedDraft.Elements, element => Assert.Equal(FraudDebtAnalyzer.NotDetermined, element.ElementStatus));
        Assert.All(selection.ScopedDraft.CandidateOffenses, candidate => Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status));
        Assert.Contains(selection.ScopedDraft.EvidenceRelations, relation => relation.Direction == FraudDebtAnalyzer.Contradicts);
    }

    [Fact]
    public void Empty_input_produces_no_candidate_or_candidate_question()
    {
        var input = new SyntheticFraudDebtCase("TEST-SELECT-EMPTY", [], []);
        CandidateSelectionResult selection = CandidateSelection.Select(input, FraudDebtAnalyzer.Analyze(input).Draft);
        QuestionPlan plan = QuestionPlanner.Plan(selection.ScopedDraft,
            [new QuestionTarget("P1", QuestionPlanner.Suspect)], elementScope: selection.ScopedElementIds);

        Assert.Equal(CandidateSelection.EmptyInput, selection.SelectionStatus);
        Assert.Empty(selection.Candidates);
        Assert.Empty(selection.ScopedDraft.Elements);
        Assert.Empty(selection.ScopedDraft.Gaps);
        Assert.Empty(plan.Questions);
    }

    [Fact]
    public void Explicit_candidate_without_asserted_elements_still_produces_empty_scope()
    {
        var input = new SyntheticFraudDebtCase("TEST-SELECT-EXPLICIT-EMPTY", [], [], CandidateIds: ["THEFT"]);

        CandidateSelectionResult selection = CandidateSelection.Select(input, FraudDebtAnalyzer.Analyze(input).Draft);

        Assert.Equal(CandidateSelection.EmptyInput, selection.SelectionStatus);
        Assert.Empty(selection.Candidates);
        Assert.Empty(selection.ScopedElementIds);
        Assert.Empty(selection.ScopedDraft.Elements);
    }

    [Fact]
    public void Unknown_explicit_candidate_fails_closed()
    {
        var input = new SyntheticFraudDebtCase("TEST-SELECT-UNKNOWN", [], [], CandidateIds: ["NOT_A_CANDIDATE"]);
        LegalAnalysisException error = Assert.Throws<LegalAnalysisException>(() =>
            CandidateSelection.Select(input, FraudDebtAnalyzer.Analyze(input).Draft));
        Assert.Equal("UNKNOWN_CANDIDATE_ID", error.Message);
    }
}
