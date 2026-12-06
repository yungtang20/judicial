using System.Text.RegularExpressions;
using Judicial3.Legal.Analysis;

namespace Judicial3.Legal.Questions;

public sealed record QuestionTarget(string ParticipantId, string Role);

public sealed record PlannedQuestion(
    string QuestionId,
    string ParticipantId,
    string Role,
    string ElementId,
    string Purpose,
    string Text,
    string Basis,
    IReadOnlyList<string> SourceIds,
    bool BasisIsVerbatim);

public sealed record QuestionCoverage(string ElementId, IReadOnlyList<string> QuestionIds);

public sealed record QuestionPlan(
    string Status,
    bool FieldUsePermitted,
    IReadOnlyList<PlannedQuestion> Questions,
    IReadOnlyList<QuestionCoverage> Coverage,
    IReadOnlyList<string> UncoveredElementIds,
    double DuplicateRate);

/// <summary>
/// Builds neutral, element-linked question drafts without a model. Drafts are research only:
/// they do not contain verbatim case quotes, so <see cref="PlannedQuestion.BasisIsVerbatim"/>
/// stays false until an AI draft is validated against the case text.
/// </summary>
public static partial class QuestionPlanner
{
    public const string UnapprovedDraft = "UNAPPROVED_RESEARCH_DRAFT";
    public const string Victim = "Victim";
    public const string Suspect = "Suspect";
    public const string Witness = "Witness";
    public const string Reporter = "Reporter";
    public const string Other = "Other";
    public const int MaxQuestionsPerParticipant = 36;

    private static readonly string[] Roles = [Victim, Suspect, Witness, Reporter, Other];

    private static readonly IReadOnlyDictionary<string, string[]> RoleElements =
        new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [Victim] =
            [
                "FRAUD_DECEPTION", "FRAUD_DAMAGE", "CIVIL_OBLIGATION", "CIVIL_DUE_DATE",
                "FRAUD_ERROR", "FRAUD_DISPOSITION", "FRAUD_CAUSATION",
                "CIVIL_NON_PERFORMANCE", "CIVIL_DELAY_DAMAGE",
                "SEXUAL_CONTACT_COMPLETED", "SEXUAL_PRIVATE_PART", "SEXUAL_RESISTANCE",
                "STALK_REPETITION", "STALK_REFUSAL", "STALK_FEAR", "STALK_RELATION",
                "STALK_ORDER_VIOLATION", "HARM_INJURY", "THREAT_FEAR",
                "EVIDENCE_ADMISSIBILITY", "EVIDENCE_PROBATIVE_VALUE", "EVIDENCE_CORROBORATION",
                "TORT_ACT", "TORT_CAUSATION", "TORT_DAMAGE", "TORT_CONTRIBUTORY",
                "PERSONALITY_INJURY", "PERSONALITY_NONPECUNIARY", "PERSONALITY_REPUTATION",
                "CIVIL_PENALTY", "CIVIL_UNJUST_ENRICHMENT", "CIVIL_IMPOSSIBILITY_ATTRIBUTABLE",
                "CIVIL_DEFECTIVE_PERFORMANCE", "CIVIL_BREACH_PERSONALITY", "CIVIL_AGENCY", "THEFT_TAKING",
                "EMBEZZLEMENT_LOST_OBJECT", "POSSESSION_AT_ACT_TIME", "SERIOUS_HARM_RESULT",
                "DAMAGE_OBJECT", "DAMAGE_RESULT", "INSULT_PUBLIC", "DEFAMATION_REPUTATION",
                "LIBERTY_DEPRIVATION", "COERCION_ACT", "EMBEZZLEMENT_HELD_OBJECT", "STOLEN_PROPERTY_OBJECT",
                "PRIVATE_DOCUMENT_OBJECT", "PUBLIC_DOCUMENT_OBJECT", "PRIVATE_DOCUMENT_DAMAGE_RISK",
                "PUBLIC_DOCUMENT_DAMAGE_RISK", "SEAL_OBJECT", "HOMICIDE_ASCENDANT", "ABANDONED_PERSON_HELPLESS",
                "ABORTION_CONSENT", "ABORTION_NO_CONSENT", "DOMESTIC_ABUSE", "DOMESTIC_RELATION",
                "ROBBERY_RESISTANCE", "ROBBERY_PROPERTY", "SNATCHING_OBJECT", "SNATCHING_ACT",
                "PRIVATE_ACTIVITY", "SEX_IMAGE", "IMAGE_RECORD_NO_CONSENT", "IMAGE_DISTRIBUTION_NO_CONSENT",
                "IMAGE_COERCION_METHOD", "IMAGE_DAMAGE_RISK", "SEXUAL_INTERCOURSE", "SEXUAL_COERCION_METHOD",
                "SEXUAL_AGGRAVATION", "SEXUAL_CONTACT_TYPE", "SEXUAL_INCAPACITY", "UNDERAGE_AGE", "UNDERAGE_ACT_TYPE",
                "AUTHORITY_RELATION", "AUTHORITY_EXPLOITATION", "AUTHORITY_CONTACT_TYPE", "PAID_SEXUAL_CONTACT",
                "CHILD_COERCION_METHOD", "CHILD_AUDIENCE", "CHILD_SEXUAL_IMAGE"
            ],
            [Suspect] =
            [
                "FRAUD_KNOWLEDGE", "FRAUD_INTENT", "FRAUD_DECEPTION", "FRAUD_BENEFIT_INTENT",
                "FRAUD_BENEFIT_GAIN", "CIVIL_NON_PERFORMANCE", "CIVIL_NO_ATTRIUTABLE_CAUSE",
                "SEXUAL_INTENT", "SEXUAL_AUTHORITY", "FORCED_METHOD", "STALK_GENDER_LINK",
                "STALK_METHOD", "THREAT_CONTENT", "THEFT_INTENT", "THEFT_TAKING",
                "JUSTIFICATION_PRESENT", "JUSTIFICATION_EXCESS", "DAMAGE_ACT", "INSULT_DEGRADING",
                "DEFAMATION_TRUTH", "DEFAMATION_GOOD_FAITH", "DRUG_USE",
                "EVIDENCE_CONFESSION", "EVIDENCE_DEFENDANT_METHOD",
                "TORT_UNLAWFUL", "TORT_FAULT", "TORT_JOINT", "CIVIL_DELAY_NO_FAULT",
                "CIVIL_PENALTY", "CIVIL_AGENCY", "CIVIL_JOINT_OBLIGATION", "CIVIL_UNJUST_ENRICHMENT",
                "CIVIL_IMPOSSIBILITY_ATTRIBUTABLE", "CIVIL_DEFECTIVE_PERFORMANCE", "CIVIL_BREACH_PERSONALITY",
                "THEFT_ATTEMPT", "EMBEZZLEMENT_LOST_INTENT", "EMBEZZLEMENT_LOST_TAKING",
                "DEFAMATION_INTENT", "DEFAMATION_STATEMENT", "DRUG_POSSESSION",
                "DRUG_MANUFACTURE", "DRUG_TRANSPORT", "DRUG_SALE", "DRIVING_POWERED_VEHICLE",
                "ALCOHOL_IMPAIRED_DRIVING", "DRUG_IMPAIRED_DRIVING", "LIBERTY_ILLEGAL_METHOD",
                "LIBERTY_ATTEMPT", "COERCION_METHOD", "COERCION_ATTEMPT", "EMBEZZLEMENT_GENERAL_ACT",
                "EMBEZZLEMENT_GENERAL_INTENT", "EMBEZZLEMENT_GENERAL_ATTEMPT", "STOLEN_PROPERTY_ACT",
                "PRIVATE_DOCUMENT_ALTERATION", "PUBLIC_DOCUMENT_ALTERATION", "DOCUMENT_EXERCISE",
                "SEAL_FORGERY_ACT", "SEAL_MISUSE_ACT", "HOMICIDE_ACT", "HOMICIDE_ATTEMPT",
                "ABANDONMENT_ACT", "DUTY_TO_SUPPORT", "DUTY_ABANDONMENT_ACT", "DUTY_ABANDONMENT_ATTEMPT",
                "ABORTION_ACT", "ABORTION_PROFIT", "ABORTION_PUBLICITY", "DOMESTIC_ORDER_KNOWN", "DOMESTIC_ORDER_VIOLATION",
                "ROBBERY_METHOD", "ROBBERY_INTENT", "ROBBERY_ATTEMPT", "SNATCHING_ACT", "SNATCHING_INTENT",
                "SNATCHING_ATTEMPT", "PRECEDING_THEFT_OR_SNATCHING", "IMMEDIATE_COERCION", "COERCION_PURPOSE",
                "VOYEURISM_TOOL", "VOYEURISM_NO_CAUSE", "IMAGE_NO_CAUSE", "FORCED_IMAGE_RECORD",
                "IMAGE_COERCION_METHOD", "IMAGE_DISTRIBUTION_ACT", "SYNTHETIC_IMAGE_ACT",
                "FIREARM_SUPPLY_ACT", "FIREARM_POSSESSION", "FISH_GUN_ACT", "AMMUNITION_SUPPLY_ACT", "AMMUNITION_POSSESSION",
                "ORGANIZATION_LEAD_ACT", "ORGANIZATION_PARTICIPATION_ACT", "ORGANIZATION_RECRUIT_ACT",
                "ORGANIZATION_COERCION_ACT", "ORGANIZATION_FINANCING_ACT", "ORGANIZATION_NON_MEMBER",
                "OFFICIAL_COERCION", "OFFICIAL_GROUP_ROLE", "OFFICIAL_PROPERTY_ACT", "OFFICIAL_INSULT",
                "HARBOR_ACT", "HARBOR_SUBSTITUTE", "EVIDENCE_TAMPERING_ACT", "EVIDENCE_USE_ACT",
                "FALSE_STATEMENT", "FALSE_ACCUSATION_INTENT", "ACCUSATION_TO_AUTHORITY", "FALSE_ACCUSATION_EVIDENCE",
                "COMPUTER_INTRUSION_METHOD", "COMPUTER_NO_CAUSE", "EM_TAMPERING_ACT", "COMPUTER_INTERFERENCE_ACT",
                "MALWARE_PROGRAM", "MALWARE_USE", "MONEY_LAUNDERING_ACT", "MONEY_LAUNDERING_ATTEMPT",
                "SEXUAL_INTERCOURSE", "SEXUAL_COERCION_METHOD", "SEXUAL_CONTACT_TYPE", "UNDERAGE_ACT_TYPE",
                "AUTHORITY_EXPLOITATION", "AUTHORITY_CONTACT_TYPE", "PAID_SEXUAL_CONTACT", "CHILD_PROCUREMENT_ACT",
                "CHILD_COERCION_METHOD", "CHILD_SEXUAL_PERFORMANCE_ACT", "CHILD_IMAGE_PRODUCTION_ACT",
                "CHILD_IMAGE_DISTRIBUTION_ACT", "CHILD_IMAGE_POSSESSION_ACT", "CHILD_NO_JUSTIFICATION"
            ],
            [Witness] =
            [
                "FRAUD_DECEPTION", "FRAUD_ERROR", "FRAUD_CAUSATION", "CIVIL_OBLIGATION",
                "SEXUAL_CONTACT_COMPLETED", "SEXUAL_RESISTANCE", "STALK_REPETITION", "STALK_FEAR",
                "STALK_RELATION", "HARM_ACT", "THREAT_CONTENT",
                "EVIDENCE_HEARSAY", "EVIDENCE_ADMISSIBILITY", "EVIDENCE_PARTY_SCOPE",
                "TORT_ACT", "TORT_CAUSATION", "TORT_JOINT", "PERSONALITY_INJURY", "CIVIL_UNJUST_ENRICHMENT",
                "THEFT_OBJECT", "THEFT_TAKING", "DRIVING_POWERED_VEHICLE",
                "ALCOHOL_IMPAIRED_DRIVING", "DRUG_IMPAIRED_DRIVING", "LIBERTY_ILLEGAL_METHOD",
                "LIBERTY_DEPRIVATION", "COERCION_METHOD", "COERCION_ACT", "EMBEZZLEMENT_HELD_OBJECT",
                "STOLEN_PROPERTY_OBJECT", "STOLEN_PROPERTY_ACT", "PRIVATE_DOCUMENT_OBJECT",
                "PUBLIC_DOCUMENT_OBJECT", "PRIVATE_DOCUMENT_ALTERATION", "PUBLIC_DOCUMENT_ALTERATION",
                "DOCUMENT_EXERCISE", "SEAL_OBJECT", "SEAL_FORGERY_ACT", "SEAL_MISUSE_ACT",
                "HOMICIDE_RESULT", "ABANDONMENT_ACT", "DUTY_ABANDONMENT_ACT", "DOMESTIC_ABUSE", "DOMESTIC_RELATION",
                "ROBBERY_METHOD", "ROBBERY_RESISTANCE", "ROBBERY_PROPERTY", "SNATCHING_OBJECT", "SNATCHING_ACT",
                "IMMEDIATE_COERCION", "PRIVATE_ACTIVITY", "VOYEURISM_TOOL", "IMAGE_DISTRIBUTION_ACT", "SYNTHETIC_IMAGE_ACT",
                "FIREARM_SUPPLY_ACT", "FISH_GUN_ACT", "AMMUNITION_SUPPLY_ACT", "CRIMINAL_ORGANIZATION",
                "ORGANIZATION_LEAD_ACT", "ORGANIZATION_PARTICIPATION_ACT", "ORGANIZATION_RECRUIT_ACT",
                "OFFICIAL_DUTY", "OFFICIAL_COERCION", "PUBLIC_PLACE", "GROUP_THREE", "OFFICIAL_GROUP_ROLE",
                "OFFICIAL_PROPERTY", "OFFICIAL_PROPERTY_ACT", "OFFICIAL_INSULT", "HARBOR_PERSON", "HARBOR_ACT",
                "CRIMINAL_CASE_EVIDENCE", "EVIDENCE_TAMPERING_ACT", "EVIDENCE_USE_ACT", "PROCEEDING_CONTEXT",
                "SWORN_STATEMENT", "FALSE_STATEMENT", "MATERIAL_FACT", "ACCUSATION_TO_AUTHORITY",
                "COMPUTER_INTRUSION_METHOD", "EM_TAMPERING_ACT", "EM_DAMAGE", "COMPUTER_INTERFERENCE_ACT",
                "COMPUTER_BASE_OFFENSE", "MALWARE_PROGRAM", "SPECIFIC_CRIME_PROCEEDS", "MONEY_LAUNDERING_ACT",
                "SEXUAL_COERCION_METHOD", "SEXUAL_INCAPACITY", "AUTHORITY_RELATION", "PAID_SEXUAL_CONTACT",
                "CHILD_PROCUREMENT_ACT", "CHILD_AUDIENCE", "CHILD_SEXUAL_PERFORMANCE_ACT",
                "CHILD_IMAGE_PRODUCTION_ACT", "CHILD_IMAGE_DISTRIBUTION_ACT"
            ],
            [Reporter] =
            [
                "FRAUD_DECEPTION", "FRAUD_DISPOSITION", "CIVIL_OBLIGATION", "CIVIL_DUE_DATE",
                "SEXUAL_CONTACT_COMPLETED", "STALK_REPETITION", "STALK_POLICE_PROCEDURE",
                "STALK_ORDER_ISSUED", "THREAT_FEAR",
                "EVIDENCE_ADMISSIBILITY", "EVIDENCE_CORROBORATION",
                "TORT_ACT", "TORT_DAMAGE", "CIVIL_DELAY_NO_FAULT", "CIVIL_UNJUST_ENRICHMENT",
                "THEFT_OBJECT", "THEFT_TAKING"
            ],
            [Other] =
            [
                "FRAUD_DECEPTION", "FRAUD_DISPOSITION", "FRAUD_DAMAGE",
                "DRUG_OBJECT", "DRUG_CLASSIFICATION", "DRUG_WEIGHT", "DRUG_LOWER_TIER_AUTHORITY", "DRUG_SUPPLY_ATTEMPT",
                "SEARCH_TARGET_NECESSITY", "SEARCH_THIRD_PARTY_REASON", "SEARCH_WARRANT", "SEARCH_WARRANT_SCOPE",
                "SEARCH_INCIDENT_ARREST", "SEARCH_EMERGENCY", "SEARCH_CONSENT", "SEARCH_FORCE_PROPORTIONALITY",
                "SEIZURE_OBJECT", "SEIZURE_AUTHORITY", "SEIZURE_DISCOVERED", "SEIZURE_RECEIPT",
                "SEIZURE_CUSTODY", "SEIZURE_RETURN", "ALCOHOL_CONCENTRATION_THRESHOLD",
                "DRUG_CONCENTRATION_THRESHOLD", "ROAD_ADMIN_ALCOHOL_LIMIT", "PRIVATE_DOCUMENT_DAMAGE_RISK",
                "PUBLIC_DOCUMENT_DAMAGE_RISK", "DOCUMENT_EXERCISE_RANGE", "SEAL_DAMAGE_RISK",
                "DOMESTIC_ORDER_VALID", "DOMESTIC_SUSPICION", "DOMESTIC_NOTIFICATION_DUTY",
                "FIREARM_OBJECT", "FIREARM_NO_PERMISSION", "FISH_GUN_OBJECT", "FISH_GUN_NO_PERMISSION",
                "AMMUNITION_OBJECT", "AMMUNITION_NO_PERMISSION", "CRIMINAL_ORGANIZATION",
                "COMPUTER_SYSTEM", "EM_RECORD", "PUBLIC_COMPUTER_SYSTEM", "CYBER_COMPLAINT_REQUIRED",
                "SPECIFIC_CRIME_PROCEEDS", "MONEY_LAUNDERING_VALUE", "CHILD_AGE", "CHILD_PAID_AGE_TIER",
                "CHILD_PAID_ADULT_ACTOR", "CHILD_SEXUAL_IMAGE"
            ]
        };

    public static IReadOnlyList<string> RolesForElements(IEnumerable<string> elementIds)
    {
        var scope = elementIds.ToHashSet(StringComparer.Ordinal);
        return Roles.Where(role => RoleElements[role].Any(scope.Contains)).ToArray();
    }

    public static QuestionPlan Plan(
        FraudDebtDraft draft,
        IReadOnlyList<QuestionTarget> targets,
        int maxQuestionsPerParticipant = MaxQuestionsPerParticipant,
        IReadOnlyCollection<string>? elementScope = null)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(targets);
        HashSet<string>? scope = elementScope?.ToHashSet(StringComparer.Ordinal);
        if (scope is not null)
        {
            foreach (string elementId in scope)
            {
                if (!OffenseCatalog.TryFind(elementId, out _))
                    throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
            }
        }
        if (maxQuestionsPerParticipant < 1 || maxQuestionsPerParticipant > MaxQuestionsPerParticipant)
            throw new LegalAnalysisException("INVALID_QUESTION_LIMIT");

        var seenTargets = new HashSet<string>(StringComparer.Ordinal);
        foreach (QuestionTarget target in targets)
        {
            if (!TargetId().IsMatch(target.ParticipantId) || !Roles.Contains(target.Role, StringComparer.Ordinal) ||
                !seenTargets.Add(target.ParticipantId))
                throw new LegalAnalysisException("INVALID_QUESTION_TARGET");
        }

        var questions = new List<PlannedQuestion>();
        foreach (QuestionTarget target in targets)
        {
            int added = 0;
            for (int pass = 0; pass < 2 && added < maxQuestionsPerParticipant; pass++)
            {
                foreach (string elementId in RoleElements[target.Role])
                {
                    if (added >= maxQuestionsPerParticipant)
                        break;
                    if (scope is not null && !scope.Contains(elementId))
                        continue;
                    ElementFinding element = FraudDebtAnalyzer.FindElement(draft, elementId);
                    bool related = element.RelatedFactIds.Count > 0 ||
                        element.EvidenceSupportIds.Count > 0 || element.EvidenceOpposeIds.Count > 0;
                    if (related != (pass == 0))
                        continue;
                    string text = BuildText(target.Role, element);
                    if (string.IsNullOrWhiteSpace(text) || text.Any(char.IsControl))
                        throw new LegalAnalysisException("INVALID_QUESTION_TEXT");
                    questions.Add(new PlannedQuestion(
                        $"Q-{target.ParticipantId}-{elementId}", target.ParticipantId, target.Role, elementId,
                        Purpose(element), text,
                        $"研究依據：{element.Statute}；{element.Requirement}", element.SourceIds, false));
                    added++;
                }
            }
        }

        var coverage = OffenseCatalog.All
            .Select(element => new QuestionCoverage(element.Id, questions
                .Where(question => question.ElementId == element.Id)
                .Select(question => question.QuestionId)
                .ToArray()))
            .ToArray();
        int duplicates = questions.Count - questions
            .Select(question => (question.ParticipantId, Text: Normalize(question.Text)))
            .Distinct()
            .Count();
        return new QuestionPlan(
            UnapprovedDraft, false, questions.AsReadOnly(), coverage,
            coverage.Where(item => item.QuestionIds.Count == 0).Select(item => item.ElementId).ToArray(),
            questions.Count == 0 ? 0 : (double)duplicates / questions.Count);
    }

    private static string BuildText(string role, ElementFinding element) => role == Other
        ? $"請說明與「{element.Name}」有關的事實，以及可取得的文件、紀錄、聯絡對象或調查方向。"
        : OffenseCatalog.Find(element.ElementId).QuestionHint;

    private static string Purpose(ElementFinding element) =>
        element.EvidenceOpposeIds.Count > 0 && element.EvidenceSupportIds.Count > 0 ? "矛盾" :
        element.EvidenceSupportIds.Count > 0 ? "反證" : "釐清事實";

    private static string Normalize(string text) => string.Concat(text.Where(character => !char.IsWhiteSpace(character)));

    [GeneratedRegex("^[A-Za-z0-9_-]{1,64}$", RegexOptions.CultureInvariant)]
    private static partial Regex TargetId();
}
