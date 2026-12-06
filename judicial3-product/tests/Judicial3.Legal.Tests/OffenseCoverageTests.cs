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

    [Fact]
    public void Driving_review_separates_alcohol_drug_and_impairment_paths()
    {
        Assert.Equal("C0000001:185-3", OffenseCatalog.Find("DRIVING_POWERED_VEHICLE").Statute);
        Assert.Equal("C0000001:185-3", OffenseCatalog.Find("ALCOHOL_CONCENTRATION_THRESHOLD").Statute);
        Assert.Equal("C0000001:185-3", OffenseCatalog.Find("DRUG_CONCENTRATION_THRESHOLD").Statute);
        Assert.Equal("K0040013:114", OffenseCatalog.Find("ROAD_ADMIN_ALCOHOL_LIMIT").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-DRIVING-001", [], [])).Draft;

        CandidateOffenseDraft alcoholThreshold = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "DUI_ALCOHOL_THRESHOLD");
        CandidateOffenseDraft alcoholUnsafe = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "DUI_ALCOHOL_UNSAFE");
        CandidateOffenseDraft drugThreshold = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "DUI_DRUG_THRESHOLD");
        CandidateOffenseDraft drugUnsafe = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "DUI_DRUG_UNSAFE");

        Assert.DoesNotContain("ALCOHOL_IMPAIRED_DRIVING", alcoholThreshold.ElementIds);
        Assert.Contains("ALCOHOL_IMPAIRED_DRIVING", alcoholUnsafe.ElementIds);
        Assert.DoesNotContain("DRUG_IMPAIRED_DRIVING", drugThreshold.ElementIds);
        Assert.Contains("DRUG_IMPAIRED_DRIVING", drugUnsafe.ElementIds);
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "ROAD_ADMIN_ALCOHOL_CHECK");
        Assert.All(draft.CandidateOffenses, candidate => Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status));
    }

    [Fact]
    public void Liberty_review_separates_detention_coercion_and_attempts()
    {
        Assert.Equal("C0000001:302", OffenseCatalog.Find("LIBERTY_DEPRIVATION").Statute);
        Assert.Equal("C0000001:304", OffenseCatalog.Find("COERCION_METHOD").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-LIBERTY-001", [], [])).Draft;

        CandidateOffenseDraft detention = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "UNLAWFUL_DETENTION");
        CandidateOffenseDraft coercion = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "COERCION");

        Assert.Contains("LIBERTY_ILLEGAL_METHOD", detention.ElementIds);
        Assert.Contains("LIBERTY_DEPRIVATION", detention.ElementIds);
        Assert.DoesNotContain("LIBERTY_ATTEMPT", detention.ElementIds);
        Assert.Contains("COERCION_METHOD", coercion.ElementIds);
        Assert.Contains("COERCION_ACT", coercion.ElementIds);
        Assert.DoesNotContain("COERCION_ATTEMPT", coercion.ElementIds);
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("LIBERTY_ATTEMPT"));
        Assert.Contains(draft.Gaps, gap => gap.ElementIds.Contains("COERCION_ATTEMPT"));
    }

    [Fact]
    public void Property_review_separates_general_embezzlement_lost_property_and_stolen_property()
    {
        Assert.Equal("C0000001:335", OffenseCatalog.Find("EMBEZZLEMENT_GENERAL_ACT").Statute);
        Assert.Equal("C0000001:349", OffenseCatalog.Find("STOLEN_PROPERTY_ACT").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-PROPERTY-001", [], [])).Draft;

        CandidateOffenseDraft embezzlement = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "EMBEZZLEMENT_GENERAL");
        CandidateOffenseDraft stolen = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "STOLEN_PROPERTY");

        Assert.Contains("EMBEZZLEMENT_HELD_OBJECT", embezzlement.ElementIds);
        Assert.Contains("EMBEZZLEMENT_GENERAL_ACT", embezzlement.ElementIds);
        Assert.Contains("EMBEZZLEMENT_GENERAL_INTENT", embezzlement.ElementIds);
        Assert.DoesNotContain("EMBEZZLEMENT_GENERAL_ATTEMPT", embezzlement.ElementIds);
        Assert.DoesNotContain("EMBEZZLEMENT_LOST_OBJECT", embezzlement.ElementIds);
        Assert.Contains("STOLEN_PROPERTY_OBJECT", stolen.ElementIds);
        Assert.Contains("STOLEN_PROPERTY_ACT", stolen.ElementIds);
        Assert.Contains(draft.CandidateOffenses, candidate => candidate.CandidateId == "EMBEZZLEMENT_LOST_PROPERTY");
    }

    [Fact]
    public void Document_review_separates_private_public_exercise_and_seal_paths()
    {
        Assert.Equal("C0000001:210", OffenseCatalog.Find("PRIVATE_DOCUMENT_ALTERATION").Statute);
        Assert.Equal("C0000001:211", OffenseCatalog.Find("PUBLIC_DOCUMENT_ALTERATION").Statute);
        Assert.Equal("C0000001:216", OffenseCatalog.Find("DOCUMENT_EXERCISE").Statute);
        Assert.Equal("C0000001:217", OffenseCatalog.Find("SEAL_FORGERY_ACT").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-DOCUMENT-001", [], [])).Draft;

        CandidateOffenseDraft privateDocument = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "PRIVATE_DOCUMENT_FORGERY");
        CandidateOffenseDraft publicDocument = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "PUBLIC_DOCUMENT_FORGERY");
        CandidateOffenseDraft exercise = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "EXERCISE_FORGED_DOCUMENT");
        CandidateOffenseDraft forgedSeal = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "FORGED_SEAL");
        CandidateOffenseDraft misusedSeal = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "MISUSED_SEAL");

        Assert.Contains("PRIVATE_DOCUMENT_OBJECT", privateDocument.ElementIds);
        Assert.DoesNotContain("PUBLIC_DOCUMENT_OBJECT", privateDocument.ElementIds);
        Assert.Contains("PUBLIC_DOCUMENT_OBJECT", publicDocument.ElementIds);
        Assert.Contains("DOCUMENT_EXERCISE", exercise.ElementIds);
        Assert.Contains("DOCUMENT_EXERCISE_RANGE", exercise.ElementIds);
        Assert.Contains("SEAL_FORGERY_ACT", forgedSeal.ElementIds);
        Assert.DoesNotContain("SEAL_MISUSE_ACT", forgedSeal.ElementIds);
        Assert.Contains("SEAL_MISUSE_ACT", misusedSeal.ElementIds);
        Assert.All(new[] { privateDocument, publicDocument, exercise, forgedSeal, misusedSeal },
            candidate => Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status));
    }

    [Fact]
    public void Violence_review_covers_killing_abandonment_abortion_and_domestic_procedure()
    {
        Assert.Equal("C0000001:271", OffenseCatalog.Find("HOMICIDE_ACT").Statute);
        Assert.Equal("C0000001:293", OffenseCatalog.Find("ABANDONED_PERSON_HELPLESS").Statute);
        Assert.Equal("D0050071:2", OffenseCatalog.Find("DOMESTIC_ABUSE").Statute);
        Assert.Equal("D0050071:61", OffenseCatalog.Find("DOMESTIC_ORDER_VIOLATION").Statute);

        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-VIOLENCE-001", [], [])).Draft;
        string[] expected =
        [
            "HOMICIDE", "HOMICIDE_ASCENDANT", "ABANDONMENT", "DUTY_ABANDONMENT",
            "ASSISTED_ABORTION", "PROFIT_ABORTION", "NONCONSENSUAL_ABORTION", "ABORTION_ADVERTISEMENT",
            "DOMESTIC_VIOLENCE_REVIEW", "DOMESTIC_ORDER_VIOLATION", "DOMESTIC_NOTIFICATION_CHECK"
        ];

        Assert.All(expected, id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        CandidateOffenseDraft assisted = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "ASSISTED_ABORTION");
        CandidateOffenseDraft nonconsensual = Assert.Single(draft.CandidateOffenses,
            candidate => candidate.CandidateId == "NONCONSENSUAL_ABORTION");
        Assert.Contains("ABORTION_CONSENT", assisted.ElementIds);
        Assert.Contains("ABORTION_NO_CONSENT", nonconsensual.ElementIds);
        Assert.All(draft.CandidateOffenses, candidate => Assert.Equal(FraudDebtAnalyzer.Withheld, candidate.Status));
    }

    [Fact]
    public void Robbery_review_separates_coercion_snatching_and_constructive_robbery()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-ROBBERY-001", [], [])).Draft;
        Assert.All(new[] { "ROBBERY", "SNATCHING", "CONSTRUCTIVE_ROBBERY" },
            id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        Assert.Equal("C0000001:328", OffenseCatalog.Find("ROBBERY_METHOD").Statute);
        Assert.Equal("C0000001:325", OffenseCatalog.Find("SNATCHING_ACT").Statute);
        Assert.Equal("C0000001:329", OffenseCatalog.Find("COERCION_PURPOSE").Statute);
    }

    [Fact]
    public void Privacy_review_covers_voyeurism_recording_distribution_and_synthetic_images()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-PRIVACY-001", [], [])).Draft;
        Assert.All(new[] { "VOYEURISM", "SEX_IMAGE_RECORD", "FORCED_SEX_IMAGE_RECORD", "SEX_IMAGE_DISTRIBUTION", "SYNTHETIC_SEX_IMAGE" },
            id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        Assert.Equal("C0000001:315-1", OffenseCatalog.Find("VOYEURISM_TOOL").Statute);
        Assert.Equal("C0000001:319-4", OffenseCatalog.Find("SYNTHETIC_IMAGE_ACT").Statute);
    }

    [Fact]
    public void Weapons_and_organization_review_excludes_deleted_articles()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-WEAPONS-001", [], [])).Draft;
        Assert.All(new[] { "FIREARM_SUPPLY", "FIREARM_POSSESSION", "AMMUNITION_SUPPLY", "AMMUNITION_POSSESSION",
                "FISH_GUN_OFFENSE", "ORGANIZATION_LEAD", "ORGANIZATION_PARTICIPATION", "ORGANIZATION_RECRUIT", "ORGANIZATION_FINANCING" },
            id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        Assert.Equal("D0080047:8", OffenseCatalog.Find("FIREARM_OBJECT").Statute);
        Assert.Equal("C0000013:2", OffenseCatalog.Find("CRIMINAL_ORGANIZATION").Statute);
        Assert.DoesNotContain(OffenseCatalog.All, element => element.Statute is "D0080047:10" or "C0000013:5");
    }

    [Fact]
    public void Justice_review_covers_official_duties_evidence_and_false_accusation()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-JUSTICE-001", [], [])).Draft;
        Assert.All(new[] { "OBSTRUCT_OFFICIAL", "OBSTRUCT_OFFICIAL_GROUP", "OFFICIAL_PROPERTY_DAMAGE", "INSULT_OFFICIAL",
                "HARBOR_CRIMINAL", "EVIDENCE_TAMPERING", "PERJURY", "FALSE_ACCUSATION" },
            id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        Assert.Equal("C0000001:168", OffenseCatalog.Find("SWORN_STATEMENT").Statute);
        Assert.Equal("C0000001:169", OffenseCatalog.Find("FALSE_ACCUSATION_INTENT").Statute);
    }

    [Fact]
    public void Cyber_review_covers_computer_offenses_and_money_laundering()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-CYBER-001", [], [])).Draft;
        Assert.All(new[] { "COMPUTER_INTRUSION", "DATA_TAMPERING", "COMPUTER_INTERFERENCE",
                "PUBLIC_COMPUTER_AGGRAVATION", "MALWARE_CREATION", "MONEY_LAUNDERING" },
            id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        Assert.Equal("C0000001:363", OffenseCatalog.Find("CYBER_COMPLAINT_REQUIRED").Statute);
        Assert.Equal("G0380131:2", OffenseCatalog.Find("MONEY_LAUNDERING_ACT").Statute);
        Assert.Equal("G0380131:3", OffenseCatalog.Find("SPECIFIC_CRIME_PROCEEDS").Statute);
    }

    [Fact]
    public void Sexual_autonomy_review_covers_adult_and_child_paths()
    {
        FraudDebtDraft draft = FraudDebtAnalyzer.Analyze(
            new SyntheticFraudDebtCase("TEST-SEXUAL-001", [], [])).Draft;
        Assert.All(new[] { "FORCED_SEXUAL_INTERCOURSE", "OPPORTUNISTIC_SEXUAL_CONTACT", "UNDERAGE_SEXUAL_CONTACT",
                "AUTHORITY_SEXUAL_CONTACT", "CHILD_PAID_SEXUAL_CONTACT", "CHILD_SEXUAL_PROCUREMENT",
                "CHILD_FORCED_PAID_SEXUAL_CONTACT", "CHILD_SEXUAL_PERFORMANCE", "CHILD_IMAGE_PRODUCTION",
                "CHILD_IMAGE_DISTRIBUTION", "CHILD_IMAGE_POSSESSION" },
            id => Assert.Single(draft.CandidateOffenses, candidate => candidate.CandidateId == id));
        Assert.Equal("C0000001:221", OffenseCatalog.Find("SEXUAL_INTERCOURSE").Statute);
        Assert.Equal("D0050023:2", OffenseCatalog.Find("CHILD_SEXUAL_IMAGE").Statute);
    }

    [Theory]
    [InlineData("C0000001:185-3")]
    [InlineData("C0000001:302")]
    [InlineData("C0000001:304")]
    [InlineData("C0000001:335")]
    [InlineData("C0000001:349")]
    [InlineData("C0000001:210")]
    [InlineData("C0000001:211")]
    [InlineData("C0000001:216")]
    [InlineData("C0000001:217")]
    [InlineData("K0040013:114")]
    public void Batch_two_statutes_resolve_in_the_public_source_catalog(string sourceId)
    {
        Catalog.PublicSourceCatalog catalog = Catalog.PublicSourceCatalog.LoadDirectory(
            LegalSkillLayout.Resolve().PublicKnowledgeRoot);

        Assert.True(catalog.TryGet(sourceId, out Catalog.PublicSource? source));
        Assert.Equal("NOT_VERIFIED", source.EventDateApplicability);
        Assert.Equal(64, source.TextSha256.Length);
    }

    [Theory]
    [InlineData("PRIVATE_DOCUMENT_ALTERATION", "Suspect")]
    [InlineData("PUBLIC_DOCUMENT_OBJECT", "Victim")]
    [InlineData("DOCUMENT_EXERCISE", "Witness")]
    [InlineData("SEAL_MISUSE_ACT", "Suspect")]
    [InlineData("SEAL_DAMAGE_RISK", "Other")]
    [InlineData("EMBEZZLEMENT_GENERAL_ACT", "Suspect")]
    [InlineData("STOLEN_PROPERTY_OBJECT", "Victim")]
    [InlineData("STOLEN_PROPERTY_ACT", "Witness")]
    [InlineData("LIBERTY_DEPRIVATION", "Victim")]
    [InlineData("COERCION_METHOD", "Suspect")]
    [InlineData("COERCION_ACT", "Witness")]
    [InlineData("DRIVING_POWERED_VEHICLE", "Suspect")]
    [InlineData("ALCOHOL_CONCENTRATION_THRESHOLD", "Other")]
    [InlineData("ALCOHOL_IMPAIRED_DRIVING", "Witness")]
    [InlineData("DRUG_CONCENTRATION_THRESHOLD", "Other")]
    [InlineData("ROAD_ADMIN_ALCOHOL_LIMIT", "Other")]
    [InlineData("EMBEZZLEMENT_LOST_OBJECT", "Victim")]
    [InlineData("POSSESSION_AT_ACT_TIME", "Victim")]
    [InlineData("JUSTIFICATION_PRESENT", "Suspect")]
    [InlineData("JUSTIFICATION_EXCESS", "Suspect")]
    [InlineData("DAMAGE_ACT", "Suspect")]
    [InlineData("INSULT_DEGRADING", "Suspect")]
    [InlineData("DEFAMATION_TRUTH", "Suspect")]
    [InlineData("DEFAMATION_GOOD_FAITH", "Suspect")]
    [InlineData("DRUG_USE", "Suspect")]
    [InlineData("HOMICIDE_ACT", "Suspect")]
    [InlineData("ABANDONED_PERSON_HELPLESS", "Victim")]
    [InlineData("DOMESTIC_RELATION", "Victim")]
    [InlineData("DOMESTIC_NOTIFICATION_DUTY", "Other")]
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
