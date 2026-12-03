using Judicial3.Legal.Analysis;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class OffenseCoverageTests
{
    [Fact]
    public void Theft_and_lost_property_candidates_use_possession_at_act_time()
    {
        LegalElementDefinition theft = OffenseCatalog.Find("THEFT_TAKING");
        LegalElementDefinition lost = OffenseCatalog.Find("EMBEZZLEMENT_LOST_OBJECT");

        Assert.Equal("C0000001:320", theft.Statute);
        Assert.Equal("C0000001:337", lost.Statute);
        Assert.Contains("離本人所持有", lost.Description, StringComparison.Ordinal);
        Assert.Single(OffenseCatalog.All, element => element.Id == "THEFT_INTENT");

        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-LOST-001", [], []));

        Assert.Contains(analysis.Draft.CandidateOffenses, candidate => candidate.CandidateId == "THEFT");
        CandidateOffenseDraft lostCandidate = Assert.Single(
            analysis.Draft.CandidateOffenses,
            candidate => candidate.CandidateId == "EMBEZZLEMENT_LOST_PROPERTY");
        Assert.Contains("EMBEZZLEMENT_LOST_OBJECT", lostCandidate.ElementIds);
        Assert.All(analysis.Draft.CandidateOffenses,
            candidate => Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status));
        Assert.Equal(FraudDebtAnalyzer.Withheld, analysis.Draft.LegalConclusion);
    }

    [Fact]
    public void Harm_review_includes_defense_and_property_damage_alternatives()
    {
        Assert.Equal("C0000001:23", OffenseCatalog.Find("JUSTIFICATION_PRESENT").Statute);
        Assert.Equal("C0000001:278", OffenseCatalog.Find("SERIOUS_HARM_RESULT").Statute);
        Assert.Equal("C0000001:354", OffenseCatalog.Find("DAMAGE_ACT").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-HARM-001", [], [])).Draft;

        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "BODILY_HARM");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "SERIOUS_HARM");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "PROPERTY_DAMAGE");
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("JUSTIFICATION_PRESENT"));
        Assert.Equal(FraudDebtAnalyzer.Withheld, draft.LegalConclusion);
    }

    [Fact]
    public void Defamation_and_public_insult_remain_separate_candidates()
    {
        LegalElementDefinition insult = OffenseCatalog.Find("INSULT_DEGRADING");
        LegalElementDefinition statement = OffenseCatalog.Find("DEFAMATION_STATEMENT");
        LegalElementDefinition truth = OffenseCatalog.Find("DEFAMATION_TRUTH");

        Assert.Equal("C0000001:309", insult.Statute);
        Assert.Equal("C0000001:310", statement.Statute);
        Assert.Contains("私德", truth.Requirement, StringComparison.Ordinal);
        Assert.Equal("C0000001:311", OffenseCatalog.Find("DEFAMATION_GOOD_FAITH").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-REPUTATION-001", [], [])).Draft;

        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "PUBLIC_INSULT");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "DEFAMATION");
        Assert.Equal(FraudDebtAnalyzer.Withheld, draft.LegalConclusion);
    }

    [Fact]
    public void Drug_review_separates_use_possession_and_supply()
    {
        Assert.Equal("C0000008:2", OffenseCatalog.Find("DRUG_CLASSIFICATION").Statute);
        Assert.Equal("C0000008:10", OffenseCatalog.Find("DRUG_USE").Statute);
        Assert.Equal("C0000008:11", OffenseCatalog.Find("DRUG_WEIGHT").Statute);
        Assert.Equal("C0000008:4", OffenseCatalog.Find("DRUG_SALE").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-DRUG-001", [], [])).Draft;

        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "DRUG_USE");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "DRUG_POSSESSION");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "DRUG_SALE");
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("DRUG_CLASSIFICATION"));
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("DRUG_WEIGHT"));
    }

    [Theory]
    [InlineData("EMBEZZLEMENT_LOST_OBJECT", "Victim")]
    [InlineData("POSSESSION_AT_ACT_TIME", "Victim")]
    [InlineData("JUSTIFICATION_PRESENT", "Suspect")]
    [InlineData("JUSTIFICATION_EXCESS", "Suspect")]
    [InlineData("DAMAGE_ACT", "Suspect")]
    [InlineData("INSULT_DEGRADING", "Suspect")]
    [InlineData("DEFAMATION_TRUTH", "Suspect")]
    [InlineData("DEFAMATION_GOOD_FAITH", "Suspect")]
    [InlineData("DRUG_USE", "Suspect")]
    [InlineData("DRUG_CLASSIFICATION", "Other")]
    [InlineData("DRUG_WEIGHT", "Other")]
    [InlineData("SEARCH_CONSENT", "Other")]
    [InlineData("SEIZURE_RECEIPT", "Other")]
    public void New_core_elements_have_neutral_role_linked_questions(string elementId, string role)
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-QUESTION-COVERAGE",
                [new SyntheticFact("F1", "P-A", "虛構：此要件與案件爭點直接相關。", [elementId])], [])).Draft;

        Questions.QuestionPlan plan = Questions.QuestionPlanner.Plan(draft,
            [new Questions.QuestionTarget("P-A", role)]);

        Questions.PlannedQuestion question = Assert.Single(plan.Questions,
            item => item.ElementId == elementId);
        Assert.False(question.BasisIsVerbatim);
        Assert.DoesNotContain("已構成", question.Text, StringComparison.Ordinal);
        Assert.DoesNotContain("犯罪成立", question.Text, StringComparison.Ordinal);
        Assert.Equal(Questions.QuestionPlanner.UnapprovedDraft, plan.Status);
    }

    [Fact]
    public void Search_and_seizure_review_keeps_warrant_exceptions_and_receipts_distinct()
    {
        Assert.Equal("C0010001:128", OffenseCatalog.Find("SEARCH_WARRANT").Statute);
        Assert.Equal("C0010001:130", OffenseCatalog.Find("SEARCH_INCIDENT_ARREST").Statute);
        Assert.Equal("C0010001:131-1", OffenseCatalog.Find("SEARCH_CONSENT").Statute);
        Assert.Equal("C0010001:139", OffenseCatalog.Find("SEIZURE_RECEIPT").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-SEARCH-001", [], [])).Draft;

        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "SEARCH_WITH_WARRANT");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "SEARCH_WITHOUT_WARRANT");
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "SEIZURE");
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("SEARCH_CONSENT"));
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("SEIZURE_RECEIPT"));
    }
}
