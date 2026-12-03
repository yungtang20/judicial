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
                "DAMAGE_OBJECT", "DAMAGE_RESULT", "INSULT_PUBLIC", "DEFAMATION_REPUTATION"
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
                "DRUG_MANUFACTURE", "DRUG_TRANSPORT", "DRUG_SALE"
            ],
            [Witness] =
            [
                "FRAUD_DECEPTION", "FRAUD_ERROR", "FRAUD_CAUSATION", "CIVIL_OBLIGATION",
                "SEXUAL_CONTACT_COMPLETED", "SEXUAL_RESISTANCE", "STALK_REPETITION", "STALK_FEAR",
                "STALK_RELATION", "HARM_ACT", "THREAT_CONTENT",
                "EVIDENCE_HEARSAY", "EVIDENCE_ADMISSIBILITY", "EVIDENCE_PARTY_SCOPE",
                "TORT_ACT", "TORT_CAUSATION", "TORT_JOINT", "PERSONALITY_INJURY", "CIVIL_UNJUST_ENRICHMENT",
                "THEFT_OBJECT", "THEFT_TAKING"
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
                "SEIZURE_CUSTODY", "SEIZURE_RETURN"
            ]
        };

    public static QuestionPlan Plan(
        FraudDebtDraft draft,
        IReadOnlyList<QuestionTarget> targets,
        int maxQuestionsPerParticipant = MaxQuestionsPerParticipant)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(targets);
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
