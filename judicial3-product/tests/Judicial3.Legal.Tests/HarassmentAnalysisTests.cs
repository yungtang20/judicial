using Judicial3.Legal;
using Judicial3.Legal.Analysis;
using Judicial3.Legal.Catalog;
using Judicial3.Legal.Questions;
using Xunit;

namespace Judicial3.Legal.Tests;

public sealed class HarassmentAnalysisTests
{
    private static SyntheticFraudDebtCase CompleteCase()
    {
        var facts = HarassmentCatalog.All.Select((element, index) =>
            new SyntheticFact($"F{index}", "P-A", $"合成事實：{element.Name}", [element.Id])).ToArray();
        var evidence = HarassmentCatalog.All.Select((element, index) =>
            new SyntheticEvidence($"E{index}", $"合成證據：{element.Name}", [facts[index].Id],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [element.Id] = FraudDebtAnalyzer.Supports
                })).ToArray();
        return new SyntheticFraudDebtCase("TEST-HARASSMENT-001", facts, evidence);
    }

    [Fact]
    public void Candidates_and_question_hints_share_the_same_offense_catalog()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(CompleteCase());
        string[] expected =
        [
            "FRAUD_TAKING", "FRAUD_BENEFIT", "CIVIL_DELAY",
            "CIVIL_TORT", "CIVIL_JOINT_TORT", "CIVIL_PERSONALITY", "CIVIL_DELAY_NO_FAULT",
            "CIVIL_IMPOSSIBILITY_ATTRIBUTABLE", "CIVIL_DEFECTIVE_PERFORMANCE", "CIVIL_BREACH_PERSONALITY",
            "CIVIL_PENALTY", "CIVIL_UNJUST_ENRICHMENT", "CIVIL_AGENCY", "CIVIL_JOINT_OBLIGATION",
            "SEXUAL_HARASSMENT", "SEXUAL_HARASSMENT_AUTHORITY", "FORCED_INDECENCY",
            "STALKING", "STALKING_RELATED_PERSON", "STALKING_ORDER_VIOLATION",
            "BODILY_HARM", "THREATEN_SAFETY", "THEFT", "EMBEZZLEMENT_LOST_PROPERTY",
            "EMBEZZLEMENT_GENERAL", "STOLEN_PROPERTY", "SERIOUS_HARM", "PROPERTY_DAMAGE",
            "PUBLIC_INSULT", "DEFAMATION", "DRUG_USE", "DRUG_POSSESSION", "DRUG_MANUFACTURE",
            "DRUG_TRANSPORT", "DRUG_SALE", "PRIVATE_DOCUMENT_FORGERY", "PUBLIC_DOCUMENT_FORGERY",
            "EXERCISE_FORGED_DOCUMENT", "FORGED_SEAL", "MISUSED_SEAL", "UNLAWFUL_DETENTION", "COERCION",
            "DUI_ALCOHOL_THRESHOLD", "DUI_ALCOHOL_UNSAFE", "DUI_DRUG_THRESHOLD", "DUI_DRUG_UNSAFE",
            "ROAD_ADMIN_ALCOHOL_CHECK", "SEARCH_WITH_WARRANT", "SEARCH_WITHOUT_WARRANT", "SEIZURE",
            "HOMICIDE", "HOMICIDE_ASCENDANT", "ABANDONMENT", "DUTY_ABANDONMENT",
            "ASSISTED_ABORTION", "PROFIT_ABORTION", "NONCONSENSUAL_ABORTION", "ABORTION_ADVERTISEMENT",
            "DOMESTIC_VIOLENCE_REVIEW", "DOMESTIC_ORDER_VIOLATION", "DOMESTIC_NOTIFICATION_CHECK",
            "ROBBERY", "SNATCHING", "CONSTRUCTIVE_ROBBERY", "VOYEURISM", "SEX_IMAGE_RECORD",
            "FORCED_SEX_IMAGE_RECORD", "SEX_IMAGE_DISTRIBUTION", "SYNTHETIC_SEX_IMAGE",
            "FIREARM_SUPPLY", "FIREARM_POSSESSION", "FISH_GUN_OFFENSE", "AMMUNITION_SUPPLY", "AMMUNITION_POSSESSION",
            "ORGANIZATION_LEAD", "ORGANIZATION_PARTICIPATION", "ORGANIZATION_RECRUIT", "ORGANIZATION_FINANCING",
            "OBSTRUCT_OFFICIAL", "OBSTRUCT_OFFICIAL_GROUP", "OFFICIAL_PROPERTY_DAMAGE", "INSULT_OFFICIAL",
            "HARBOR_CRIMINAL", "EVIDENCE_TAMPERING", "PERJURY", "FALSE_ACCUSATION",
            "COMPUTER_INTRUSION", "DATA_TAMPERING", "COMPUTER_INTERFERENCE", "PUBLIC_COMPUTER_AGGRAVATION",
            "MALWARE_CREATION", "MONEY_LAUNDERING", "FORCED_SEXUAL_INTERCOURSE", "OPPORTUNISTIC_SEXUAL_CONTACT",
            "UNDERAGE_SEXUAL_CONTACT", "AUTHORITY_SEXUAL_CONTACT", "CHILD_PAID_SEXUAL_CONTACT",
            "CHILD_SEXUAL_PROCUREMENT", "CHILD_FORCED_PAID_SEXUAL_CONTACT", "CHILD_SEXUAL_PERFORMANCE",
            "CHILD_IMAGE_PRODUCTION", "CHILD_IMAGE_DISTRIBUTION", "CHILD_IMAGE_POSSESSION"
        ];
        Assert.Equal(expected, analysis.Draft.CandidateOffenses.Select(candidate => candidate.CandidateId).ToArray());
        Assert.All(analysis.Draft.CandidateOffenses, candidate => Assert.Equal("WITHHELD", candidate.Status));
        Assert.All(analysis.Draft.Elements, element => Assert.Equal("NOT_DETERMINED", element.ElementStatus));

        PublicSourceCatalog sources = PublicSourceCatalog.LoadDirectory(
            LegalSkillLayout.Resolve().PublicKnowledgeRoot);
        foreach (string sourceId in HarassmentCatalog.All.SelectMany(element => element.SourceIds).Distinct())
            Assert.True(sources.TryGet(sourceId, out _), $"Missing public source: {sourceId}");

        QuestionPlan plan = QuestionPlanner.Plan(analysis.Draft,
        [
            new QuestionTarget("P-V", QuestionPlanner.Victim),
            new QuestionTarget("P-S", QuestionPlanner.Suspect),
            new QuestionTarget("P-R", QuestionPlanner.Reporter)
        ]);
        Assert.Equal("UNAPPROVED_RESEARCH_DRAFT", plan.Status);
        Assert.False(plan.FieldUsePermitted);
        Assert.Contains(plan.Questions, question => question.ElementId == "SEXUAL_CONTACT_COMPLETED" &&
            question.Text.Contains("實際發生的接觸", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "STALK_REPETITION" &&
            question.Text.Contains("反覆或持續", StringComparison.Ordinal));
        Assert.Contains(plan.Questions, question => question.ElementId == "STALK_POLICE_PROCEDURE" &&
            question.Text.Contains("書面告誡", StringComparison.Ordinal));
        Assert.DoesNotContain(plan.Questions, question => question.ElementId.StartsWith("POLICE_POWERS", StringComparison.Ordinal));
    }

    [Fact]
    public void Theft_questions_cover_taking_and_disposition_without_deciding_intent()
    {
        var input = new SyntheticFraudDebtCase("TEST-THEFT-QUESTIONS", [], []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        CandidateOffenseDraft candidate = Assert.Single(draft.CandidateOffenses,
            item => item.CandidateId == "THEFT");
        Assert.Equal("WITHHELD", candidate.Status);
        Assert.Contains("C0000001:320", candidate.SourceIds);
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("THEFT_INTENT"));

        QuestionPlan plan = QuestionPlanner.Plan(draft,
        [
            new QuestionTarget("P-V", QuestionPlanner.Victim),
            new QuestionTarget("P-S", QuestionPlanner.Suspect),
            new QuestionTarget("P-W", QuestionPlanner.Witness),
            new QuestionTarget("P-R", QuestionPlanner.Reporter)
        ]);
        foreach (string participant in new[] { "P-V", "P-S", "P-W", "P-R" })
        {
            PlannedQuestion taking = Assert.Single(plan.Questions,
                item => item.ParticipantId == participant && item.ElementId == "THEFT_TAKING");
            Assert.Contains("如何移動", taking.Text);
            Assert.Contains("C0000001:320", taking.SourceIds);
        }
        PlannedQuestion intent = Assert.Single(plan.Questions,
            item => item.ParticipantId == "P-S" && item.ElementId == "THEFT_INTENT");
        Assert.Contains("目的", intent.Text);
        Assert.Contains("事後處置或返還經過", intent.Text);
        Assert.DoesNotContain("是否意圖為自己或第三人不法所有", intent.Text);
        Assert.False(plan.FieldUsePermitted);
    }

    [Fact]
    public void Limited_questions_prioritize_case_related_elements()
    {
        var input = new SyntheticFraudDebtCase("TEST-THEFT-LIMIT",
            [new SyntheticFact("F1", "P-V", "合成：物品移動經過待查。", ["THEFT_TAKING"])], []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        QuestionPlan plan = QuestionPlanner.Plan(draft,
            [new QuestionTarget("P-V", QuestionPlanner.Victim)], 1);
        PlannedQuestion question = Assert.Single(plan.Questions);
        Assert.Equal("THEFT_TAKING", question.ElementId);
        Assert.Contains("如何移動", question.Text);
        Assert.False(plan.FieldUsePermitted);
    }

    [Fact]
    public void Limited_questions_keep_original_order_without_related_case_data()
    {
        var input = new SyntheticFraudDebtCase("TEST-EMPTY-LIMIT", [], []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        QuestionPlan plan = QuestionPlanner.Plan(draft,
            [new QuestionTarget("P-V", QuestionPlanner.Victim)], 1);
        Assert.Equal("FRAUD_DECEPTION", Assert.Single(plan.Questions).ElementId);
    }

    [Fact]
    public void Uncompleted_contact_leaves_an_explicit_gap_instead_of_attempt_conclusion()
    {
        var input = new SyntheticFraudDebtCase("TEST-SEXUAL-ATTEMPT",
            [new SyntheticFact("F1", "P-S", "合成：欲擁抱但遭制止，未觸及。", ["SEXUAL_CONTACT_COMPLETED"])],
            []);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        Assert.Equal("WITHHELD", draft.LegalConclusion);
        Assert.Contains(draft.Gaps, gap => gap.GapId == "GAP-SEXUAL_CONTACT_COMPLETED");

        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-S", QuestionPlanner.Suspect)]);
        PlannedQuestion question = Assert.Single(plan.Questions,
            question => question.ElementId == "SEXUAL_INTENT");
        Assert.Contains("目的、對話與行為安排", question.Text);
        Assert.Equal("釐清事實", question.Purpose);
    }

    [Fact]
    public void Property_dispute_preserves_gender_link_counterevidence_without_deciding_offense()
    {
        var input = new SyntheticFraudDebtCase("TEST-STALKING-PROPERTY",
            [new SyntheticFact("F1", "P-A", "合成：雙方只有財產分配爭議。", ["STALK_GENDER_LINK"])],
            [new SyntheticEvidence("E1", "合成調解與對話紀錄", ["F1"],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["STALK_GENDER_LINK"] = FraudDebtAnalyzer.Contradicts
                })]);
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(input).Draft;
        ElementFinding link = FraudDebtAnalyzer.FindElement(draft, "STALK_GENDER_LINK");
        Assert.Equal("NOT_DETERMINED", link.ElementStatus);
        Assert.Equal(new[] { "E1" }, link.EvidenceOpposeIds);

        QuestionPlan plan = QuestionPlanner.Plan(draft, [new QuestionTarget("P-A", QuestionPlanner.Suspect)]);
        PlannedQuestion question = Assert.Single(plan.Questions, question => question.ElementId == "STALK_GENDER_LINK");
        Assert.Equal("釐清事實", question.Purpose);
        Assert.Contains("財產或工作糾紛", question.Text);
    }

    [Fact]
    public void Protective_order_violation_is_a_distinct_candidate_and_staleness_target()
    {
        FraudDebtAnalysis analysis = FraudDebtAnalyzer.Analyze(CompleteCase());
        CandidateOffenseDraft stalking = Assert.Single(analysis.Draft.CandidateOffenses,
            candidate => candidate.CandidateId == "STALKING");
        CandidateOffenseDraft violation = Assert.Single(analysis.Draft.CandidateOffenses,
            candidate => candidate.CandidateId == "STALKING_ORDER_VIOLATION");
        Assert.NotEqual(stalking.ElementIds, violation.ElementIds);
        Assert.Contains("D0080211:19", violation.SourceIds);
        Assert.DoesNotContain("D0080211:19", stalking.SourceIds);

        QuestionPlan plan = QuestionPlanner.Plan(analysis.Draft,
            [new QuestionTarget("P-R", QuestionPlanner.Reporter)]);
        EvidenceStaleness stale = EvidenceInvalidation.Assess(analysis.Draft, plan,
            [new EvidenceChange("E16", EvidenceChangeKind.Withdrawn, [])]);
        Assert.True(stale.RequiresRecompute);
        Assert.Contains("STALKING_ORDER_VIOLATION", stale.AffectedCandidateIds);
        Assert.Contains("STALK_ORDER_ISSUED", stale.AffectedElementIds);
    }
}
