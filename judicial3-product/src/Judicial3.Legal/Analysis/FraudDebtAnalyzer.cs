using Judicial3.Legal.Trace;

namespace Judicial3.Legal.Analysis;

public sealed class LegalAnalysisException : Exception
{
    public string Code { get; }

    public LegalAnalysisException(string code) : base(code) => Code = code;
}

public sealed record SyntheticFact(
    string Id,
    string PersonId,
    string Text,
    IReadOnlyList<string> ElementIds);

public sealed record SyntheticEvidence(
    string Id,
    string Description,
    IReadOnlyList<string> FactIds,
    IReadOnlyDictionary<string, string> ElementDirections)
{
    /// <summary>GAP-010 契約對齊：此證據已揭露予哪些 person（空＝未揭露予任何人）。Init-only 保持既有位置建構相容。</summary>
    public IReadOnlyList<string> DisclosedTo { get; init; } = [];
}

public sealed record SyntheticFraudDebtCase(
    string CaseId,
    IReadOnlyList<SyntheticFact> Facts,
    IReadOnlyList<SyntheticEvidence> Evidence);

public sealed record ElementFinding(
    string ElementId,
    string Name,
    string Statute,
    IReadOnlyList<string> SourceIds,
    string ElementStatus,
    IReadOnlyList<string> EvidenceSupportIds,
    IReadOnlyList<string> EvidenceOpposeIds,
    IReadOnlyList<string> RelatedFactIds,
    string Requirement);

public sealed record EvidenceRelation(
    string EvidenceId,
    string ElementId,
    string Direction,
    string DirectionStatus);

public sealed record EvidenceGap(
    string GapId,
    string Category,
    string Text,
    IReadOnlyList<string> ElementIds);

public sealed record CandidateOffenseDraft(
    string CandidateId,
    string Offense,
    string Status,
    IReadOnlyList<string> ElementIds,
    IReadOnlyList<string> SourceIds);

public sealed record FraudDebtDraft(
    string CaseId,
    string Status,
    string LegalConclusion,
    bool FieldUsePermitted,
    bool FormalApproved,
    bool ModelAvailable,
    bool RequiresHumanReview,
    string EventDateApplicability,
    IReadOnlyList<ElementFinding> Elements,
    IReadOnlyList<EvidenceRelation> EvidenceRelations,
    IReadOnlyList<EvidenceGap> Gaps,
    IReadOnlyList<CandidateOffenseDraft> CandidateOffenses);

public sealed record FraudDebtAnalysis(FraudDebtDraft Draft, TraceGraphResult Trace);

/// <summary>
/// Deterministic analysis over caller-supplied synthetic facts and evidence. Caller-asserted
/// directions never become satisfied elements: every element stays NOT_DETERMINED and the legal
/// conclusion stays WITHHELD. Missing support is reported as an evidence gap, not filled in.
/// </summary>
public static class FraudDebtAnalyzer
{
    public const string NotDetermined = "NOT_DETERMINED";
    public const string Supported = "SUPPORTED";
    public const string Opposed = "OPPOSED";
    public const string Uncertain = "UNCERTAIN";
    public const string Withheld = "WITHHELD";
    public const string NotLegallyReviewed = "ANALYSIS_NOT_LEGALLY_REVIEWED";
    public const string NotVerified = "NOT_VERIFIED";
    public const string CallerAsserted = "CALLER_ASSERTED_UNVERIFIED";

    private static readonly string[] Directions = [Supported, Opposed, Uncertain];

    private static readonly (string Id, string Offense, string[] Elements)[] CandidateDefinitions =
    [
        ("FRAUD_TAKING", "詐欺取財（研究候選）", 
            ["FRAUD_INTENT", "FRAUD_DECEPTION", "FRAUD_ERROR", "FRAUD_DISPOSITION", "FRAUD_DAMAGE", "FRAUD_CAUSATION"]),
        ("FRAUD_BENEFIT", "詐欺得利（研究候選）",
            ["FRAUD_INTENT", "FRAUD_BENEFIT_INTENT", "FRAUD_BENEFIT_DISPOSITION", "FRAUD_BENEFIT_GAIN", "FRAUD_CAUSATION"]),
        ("CIVIL_DELAY", "民事給付遲延（研究候選）",
            ["CIVIL_OBLIGATION", "CIVIL_DUE_DATE", "CIVIL_NON_PERFORMANCE", "CIVIL_NO_ATTRIUTABLE_CAUSE",
             "CIVIL_DELAY_DAMAGE"]),
        ("CIVIL_TORT", "侵權行為損害賠償（研究候選）",
            ["TORT_ACT", "TORT_UNLAWFUL", "TORT_FAULT", "TORT_CAUSATION", "TORT_DAMAGE"]),
        ("CIVIL_JOINT_TORT", "共同侵權連帶賠償（研究候選）",
            ["TORT_ACT", "TORT_UNLAWFUL", "TORT_FAULT", "TORT_CAUSATION", "TORT_DAMAGE", "TORT_JOINT"]),
        ("CIVIL_PERSONALITY", "人格法益損害賠償（研究候選）",
            ["PERSONALITY_INJURY", "PERSONALITY_SERIOUS", "PERSONALITY_NONPECUNIARY", "TORT_CAUSATION"]),
        ("CIVIL_DELAY_NO_FAULT", "不可歸責之給付不能（研究候選）",
            ["CIVIL_OBLIGATION", "CIVIL_DELAY_NO_FAULT"]),
        ("CIVIL_IMPOSSIBILITY_ATTRIBUTABLE", "可歸責給付不能損害賠償（研究候選）",
            ["CIVIL_OBLIGATION", "CIVIL_IMPOSSIBILITY_ATTRIBUTABLE"]),
        ("CIVIL_DEFECTIVE_PERFORMANCE", "不完全給付（研究候選）",
            ["CIVIL_OBLIGATION", "CIVIL_DEFECTIVE_PERFORMANCE"]),
        ("CIVIL_BREACH_PERSONALITY", "債務不履行侵害人格權（研究候選）",
            ["CIVIL_OBLIGATION", "CIVIL_BREACH_PERSONALITY", "PERSONALITY_INJURY"]),
        ("CIVIL_PENALTY", "違約金酌減（研究候選）",
            ["CIVIL_OBLIGATION", "CIVIL_NON_PERFORMANCE", "CIVIL_PENALTY"]),
        ("CIVIL_UNJUST_ENRICHMENT", "不當得利返還（研究候選）",
            ["CIVIL_UNJUST_ENRICHMENT"]),
        ("CIVIL_AGENCY", "無權代理效力（研究候選）",
            ["CIVIL_AGENCY"]),
        ("CIVIL_JOINT_OBLIGATION", "連帶債務（研究候選）",
            ["CIVIL_JOINT_OBLIGATION"]),
        ("SEXUAL_HARASSMENT", "乘機性騷擾（研究候選）",
            ["SEXUAL_INTENT", "SEXUAL_CONTACT_COMPLETED", "SEXUAL_PRIVATE_PART", "SEXUAL_RESISTANCE",
             "SEXUAL_COMPLAINT"]),
        ("SEXUAL_HARASSMENT_AUTHORITY", "權勢性騷擾（研究候選）",
            ["SEXUAL_INTENT", "SEXUAL_CONTACT_COMPLETED", "SEXUAL_PRIVATE_PART", "SEXUAL_RESISTANCE",
             "SEXUAL_AUTHORITY", "SEXUAL_COMPLAINT"]),
        ("FORCED_INDECENCY", "強制猥褻（研究候選）",
            ["FORCED_METHOD", "FORCED_AUTONOMY", "SEXUAL_CONTACT_COMPLETED", "SEXUAL_PRIVATE_PART"]),
        ("STALKING", "跟蹤騷擾（研究候選）",
            ["STALK_TARGET", "STALK_METHOD", "STALK_REPETITION", "STALK_REFUSAL", "STALK_GENDER_LINK",
             "STALK_FEAR", "STALK_COMPLAINT"]),
        ("STALKING_RELATED_PERSON", "對特定關係人跟蹤騷擾（研究候選）",
            ["STALK_TARGET", "STALK_METHOD", "STALK_REPETITION", "STALK_REFUSAL", "STALK_RELATION",
             "STALK_FEAR", "STALK_COMPLAINT"]),
        ("STALKING_ORDER_VIOLATION", "違反保護令（研究候選）",
            ["STALK_ORDER_ISSUED", "STALK_ORDER_KNOWN", "STALK_ORDER_VIOLATION"]),
        ("BODILY_HARM", "傷害（研究候選）",
            ["HARM_ACT", "HARM_INJURY"]),
        ("THREATEN_SAFETY", "恐嚇危害安全（研究候選）",
            ["THREAT_CONTENT", "THREAT_FEAR"]),
        ("THEFT", "竊盜（研究候選）",
            ["THEFT_OBJECT", "THEFT_TAKING", "THEFT_INTENT"]),
        ("EMBEZZLEMENT_LOST_PROPERTY", "侵占遺失物（研究候選）",
            ["EMBEZZLEMENT_LOST_OBJECT", "EMBEZZLEMENT_LOST_TAKING", "EMBEZZLEMENT_LOST_INTENT"]),
        ("SERIOUS_HARM", "重傷（研究候選）",
            ["HARM_ACT", "SERIOUS_HARM_RESULT", "HARM_CAUSATION"]),
        ("PROPERTY_DAMAGE", "毀損（研究候選）",
            ["DAMAGE_OBJECT", "DAMAGE_ACT", "DAMAGE_RESULT"]),
        ("PUBLIC_INSULT", "公然侮辱（研究候選）",
            ["INSULT_PUBLIC", "INSULT_DEGRADING"]),
        ("DEFAMATION", "誹謗（研究候選）",
            ["DEFAMATION_INTENT", "DEFAMATION_STATEMENT", "DEFAMATION_REPUTATION"]),
        ("DRUG_USE", "施用第一二級毒品（研究候選）",
            ["DRUG_OBJECT", "DRUG_CLASSIFICATION", "DRUG_USE"]),
        ("DRUG_POSSESSION", "持有毒品（研究候選）",
            ["DRUG_OBJECT", "DRUG_CLASSIFICATION", "DRUG_POSSESSION", "DRUG_WEIGHT"]),
        ("DRUG_MANUFACTURE", "製造毒品（研究候選）",
            ["DRUG_OBJECT", "DRUG_CLASSIFICATION", "DRUG_MANUFACTURE"]),
        ("DRUG_TRANSPORT", "運輸毒品（研究候選）",
            ["DRUG_OBJECT", "DRUG_CLASSIFICATION", "DRUG_TRANSPORT"]),
        ("DRUG_SALE", "販賣毒品（研究候選）",
            ["DRUG_OBJECT", "DRUG_CLASSIFICATION", "DRUG_SALE"]),
        ("SEARCH_WITH_WARRANT", "有票搜索程序（研究候選）",
            ["SEARCH_TARGET_NECESSITY", "SEARCH_WARRANT", "SEARCH_WARRANT_SCOPE"]),
        ("SEARCH_WITHOUT_WARRANT", "無票搜索法定事由（研究候選）",
            ["SEARCH_INCIDENT_ARREST", "SEARCH_EMERGENCY", "SEARCH_CONSENT"]),
        ("SEIZURE", "扣押程序（研究候選）",
            ["SEIZURE_OBJECT", "SEIZURE_AUTHORITY", "SEIZURE_RECEIPT", "SEIZURE_CUSTODY", "SEIZURE_RETURN"])
    ];

    public static FraudDebtAnalysis Analyze(SyntheticFraudDebtCase input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.CaseId) || !input.CaseId.StartsWith("TEST-", StringComparison.Ordinal))
            throw new LegalAnalysisException("SYNTHETIC_CASE_ID_REQUIRED");

        Dictionary<string, SyntheticFact> facts = ValidateFacts(input.Facts);
        Dictionary<string, SyntheticEvidence> evidence = ValidateEvidence(input.Evidence, facts);

        var relatedFacts = OffenseCatalog.All.ToDictionary(
            element => element.Id,
            _ => new List<string>(),
            StringComparer.Ordinal);
        foreach (SyntheticFact fact in input.Facts)
        {
            foreach (string elementId in fact.ElementIds)
                relatedFacts[elementId].Add(fact.Id);
        }

        var support = OffenseCatalog.All.ToDictionary(
            element => element.Id, _ => new List<string>(), StringComparer.Ordinal);
        var oppose = OffenseCatalog.All.ToDictionary(
            element => element.Id, _ => new List<string>(), StringComparer.Ordinal);
        var relations = new List<EvidenceRelation>();
        foreach (SyntheticEvidence item in input.Evidence)
        {
            foreach ((string elementId, string direction) in item.ElementDirections)
            {
                relations.Add(new EvidenceRelation(item.Id, elementId, direction, CallerAsserted));
                if (direction == Supported)
                    support[elementId].Add(item.Id);
                else if (direction == Opposed)
                    oppose[elementId].Add(item.Id);
            }
        }

        var findings = new List<ElementFinding>();
        var gaps = new List<EvidenceGap>();
        foreach (LegalElementDefinition definition in OffenseCatalog.All)
        {
            findings.Add(new ElementFinding(
                definition.Id, definition.Name, definition.Statute, definition.SourceIds, NotDetermined,
                support[definition.Id].AsReadOnly(), oppose[definition.Id].AsReadOnly(),
                relatedFacts[definition.Id].AsReadOnly(), definition.Requirement));
            if (support[definition.Id].Count == 0)
            {
                gaps.Add(new EvidenceGap(
                    "GAP-" + definition.Id, GapCategory(definition.Id), definition.Requirement, [definition.Id]));
            }
        }

        var candidates = new List<CandidateOffenseDraft>();
        foreach ((string id, string offense, string[] elementIds) in CandidateDefinitions)
        {
            string[] sources = elementIds
                .Select(elementId => OffenseCatalog.Find(elementId))
                .SelectMany(element => element.SourceIds)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToArray();
            candidates.Add(new CandidateOffenseDraft(id, offense, Withheld, elementIds, sources));
        }

        var draft = new FraudDebtDraft(
            input.CaseId, NotLegallyReviewed, Withheld, false, false, false, true, NotVerified,
            findings.AsReadOnly(), relations.AsReadOnly(), gaps.AsReadOnly(), candidates.AsReadOnly());
        return new FraudDebtAnalysis(draft, TraceGraph.Build(input, draft));
    }

    public static ElementFinding FindElement(FraudDebtDraft draft, string elementId) =>
        draft.Elements.FirstOrDefault(element => element.ElementId == elementId)
        ?? throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");

    private static Dictionary<string, SyntheticFact> ValidateFacts(IReadOnlyList<SyntheticFact> facts)
    {
        var index = new Dictionary<string, SyntheticFact>(StringComparer.Ordinal);
        foreach (SyntheticFact fact in facts)
        {
            if (string.IsNullOrWhiteSpace(fact.Id) || string.IsNullOrWhiteSpace(fact.PersonId) ||
                string.IsNullOrWhiteSpace(fact.Text) || !index.TryAdd(fact.Id, fact))
                throw new LegalAnalysisException("INVALID_SYNTHETIC_FACT");
            foreach (string elementId in fact.ElementIds)
            {
                if (!OffenseCatalog.TryFind(elementId, out _))
                    throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
            }
        }
        return index;
    }

    private static Dictionary<string, SyntheticEvidence> ValidateEvidence(
        IReadOnlyList<SyntheticEvidence> evidence, Dictionary<string, SyntheticFact> facts)
    {
        var index = new Dictionary<string, SyntheticEvidence>(StringComparer.Ordinal);
        foreach (SyntheticEvidence item in evidence)
        {
            if (string.IsNullOrWhiteSpace(item.Id) || string.IsNullOrWhiteSpace(item.Description) ||
                !index.TryAdd(item.Id, item))
                throw new LegalAnalysisException("INVALID_SYNTHETIC_EVIDENCE");
            foreach (string factId in item.FactIds)
            {
                if (!facts.ContainsKey(factId))
                    throw new LegalAnalysisException("EVIDENCE_FACT_NOT_FOUND");
            }
            foreach ((string elementId, string direction) in item.ElementDirections)
            {
                if (!OffenseCatalog.TryFind(elementId, out _))
                    throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");
                if (!Directions.Contains(direction, StringComparer.Ordinal))
                    throw new LegalAnalysisException("INVALID_EVIDENCE_DIRECTION");
            }
        }
        return index;
    }

    private static string GapCategory(string elementId) => elementId switch
    {
        "FRAUD_KNOWLEDGE" or "FRAUD_INTENT" or "FRAUD_BENEFIT_INTENT" => "SubjectiveEvidence",
        "CIVIL_DUE_DATE" => "ProcedureCheck",
        _ => "ObjectiveTrace"
    };
}
