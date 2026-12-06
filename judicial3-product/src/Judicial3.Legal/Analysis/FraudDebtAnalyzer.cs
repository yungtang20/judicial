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
    IReadOnlyDictionary<string, string> ElementDirections,
    IReadOnlyList<string>? DisclosedTo = null);

public sealed record TemporalContext(
    string EventDateStatus,
    DateTimeOffset? EventAt,
    string ProcedureDateStatus,
    DateTimeOffset? ProcedureAt,
    string AnalysisDateStatus,
    DateTimeOffset? AnalysisAt,
    string TemporalRuleStatus)
{
    public const string Provided = "PROVIDED";
    public const string Unknown = "UNKNOWN";
    public const string NotVerified = "NOT_VERIFIED";

    public static TemporalContext ForAnalysis(
        DateTimeOffset? eventAt, DateTimeOffset? procedureAt, DateTimeOffset? analysisAt) =>
        new(eventAt.HasValue ? Provided : Unknown, eventAt,
            procedureAt.HasValue ? Provided : Unknown, procedureAt,
            analysisAt.HasValue ? Provided : Unknown, analysisAt, NotVerified);

    public static TemporalContext Unspecified() => ForAnalysis(null, null, null);
}

public sealed record SyntheticFraudDebtCase(
    string CaseId,
    IReadOnlyList<SyntheticFact> Facts,
    IReadOnlyList<SyntheticEvidence> Evidence,
    IReadOnlyList<string>? CandidateIds = null,
    TemporalContext? Temporal = null);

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
    string DirectionStatus,
    string AdmissibilityStatus = "ADMISSIBILITY_UNKNOWN",
    string ProbativeValueStatus = "PROBATIVE_VALUE_UNDETERMINED");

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
    IReadOnlyList<CandidateOffenseDraft> CandidateOffenses,
    TemporalContext? Temporal = null);

public sealed record FraudDebtAnalysis(FraudDebtDraft Draft, TraceGraphResult Trace);

/// <summary>
/// Deterministic analysis over caller-supplied synthetic facts and evidence. Caller-asserted
/// directions never become satisfied elements: every element stays NOT_DETERMINED and the legal
/// conclusion stays WITHHELD. Missing support is reported as an evidence gap, not filled in.
/// </summary>
public static class FraudDebtAnalyzer
{
    public const string NotDetermined = "NOT_DETERMINED";
    public const string Supports = "SUPPORTS";
    public const string Contradicts = "CONTRADICTS";
    public const string Insufficient = "INSUFFICIENT";
    public const string Withdrawn = "WITHDRAWN";
    public const string AdmissibilityUnknown = "ADMISSIBILITY_UNKNOWN";
    public const string ProbativeValueUndetermined = "PROBATIVE_VALUE_UNDETERMINED";
    public const string Withheld = "WITHHELD";
    public const string NotLegallyReviewed = "ANALYSIS_NOT_LEGALLY_REVIEWED";
    public const string NotVerified = "NOT_VERIFIED";
    public const string CallerAsserted = "CALLER_ASSERTED_UNVERIFIED";

    private static readonly string[] Directions = [Supports, Contradicts, Insufficient, Withdrawn];

    internal static readonly (string Id, string Offense, string[] Elements)[] CandidateDefinitions =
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
        ("EMBEZZLEMENT_GENERAL", "一般侵占（研究候選）",
            ["EMBEZZLEMENT_HELD_OBJECT", "EMBEZZLEMENT_GENERAL_ACT", "EMBEZZLEMENT_GENERAL_INTENT"]),
        ("STOLEN_PROPERTY", "贓物（研究候選）",
            ["STOLEN_PROPERTY_OBJECT", "STOLEN_PROPERTY_ACT"]),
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
        ("PRIVATE_DOCUMENT_FORGERY", "偽造變造私文書（研究候選）",
            ["PRIVATE_DOCUMENT_OBJECT", "PRIVATE_DOCUMENT_ALTERATION", "PRIVATE_DOCUMENT_DAMAGE_RISK"]),
        ("PUBLIC_DOCUMENT_FORGERY", "偽造變造公文書（研究候選）",
            ["PUBLIC_DOCUMENT_OBJECT", "PUBLIC_DOCUMENT_ALTERATION", "PUBLIC_DOCUMENT_DAMAGE_RISK"]),
        ("EXERCISE_FORGED_DOCUMENT", "行使偽變造等文書（研究候選）",
            ["DOCUMENT_EXERCISE_RANGE", "DOCUMENT_EXERCISE"]),
        ("FORGED_SEAL", "偽造印章印文署押（研究候選）",
            ["SEAL_OBJECT", "SEAL_FORGERY_ACT", "SEAL_DAMAGE_RISK"]),
        ("MISUSED_SEAL", "盜用印章印文署押（研究候選）",
            ["SEAL_OBJECT", "SEAL_MISUSE_ACT", "SEAL_DAMAGE_RISK"]),
        ("UNLAWFUL_DETENTION", "剝奪行動自由（研究候選）",
            ["LIBERTY_ILLEGAL_METHOD", "LIBERTY_DEPRIVATION"]),
        ("COERCION", "強制（研究候選）",
            ["COERCION_METHOD", "COERCION_ACT"]),
        ("DUI_ALCOHOL_THRESHOLD", "酒後駕駛—刑事酒精濃度（研究候選）",
            ["DRIVING_POWERED_VEHICLE", "ALCOHOL_CONCENTRATION_THRESHOLD"]),
        ("DUI_ALCOHOL_UNSAFE", "酒後駕駛—不能安全駕駛（研究候選）",
            ["DRIVING_POWERED_VEHICLE", "ALCOHOL_IMPAIRED_DRIVING"]),
        ("DUI_DRUG_THRESHOLD", "毒後駕駛—公告品項濃度（研究候選）",
            ["DRIVING_POWERED_VEHICLE", "DRUG_CONCENTRATION_THRESHOLD"]),
        ("DUI_DRUG_UNSAFE", "毒後駕駛—不能安全駕駛（研究候選）",
            ["DRIVING_POWERED_VEHICLE", "DRUG_IMPAIRED_DRIVING"]),
        ("ROAD_ADMIN_ALCOHOL_CHECK", "道路酒精行政門檻（研究檢查）",
            ["ROAD_ADMIN_ALCOHOL_LIMIT"]),
        ("SEARCH_WITH_WARRANT", "有票搜索程序（研究候選）",
            ["SEARCH_TARGET_NECESSITY", "SEARCH_WARRANT", "SEARCH_WARRANT_SCOPE"]),
        ("SEARCH_WITHOUT_WARRANT", "無票搜索法定事由（研究候選）",
            ["SEARCH_INCIDENT_ARREST", "SEARCH_EMERGENCY", "SEARCH_CONSENT"]),
        ("SEIZURE", "扣押程序（研究候選）",
            ["SEIZURE_OBJECT", "SEIZURE_AUTHORITY", "SEIZURE_RECEIPT", "SEIZURE_CUSTODY", "SEIZURE_RETURN"]),
        ("HOMICIDE", "殺人（研究候選）",
            ["HOMICIDE_ACT", "HOMICIDE_RESULT"]),
        ("HOMICIDE_ASCENDANT", "殺直系血親尊親屬（研究候選）",
            ["HOMICIDE_ACT", "HOMICIDE_RESULT", "HOMICIDE_ASCENDANT"]),
        ("ABANDONMENT", "遺棄無自救力之人（研究候選）",
            ["ABANDONED_PERSON_HELPLESS", "ABANDONMENT_ACT"]),
        ("DUTY_ABANDONMENT", "違反義務遺棄（研究候選）",
            ["ABANDONED_PERSON_HELPLESS", "DUTY_TO_SUPPORT", "DUTY_ABANDONMENT_ACT"]),
        ("ASSISTED_ABORTION", "受囑託或承諾墮胎（研究候選）",
            ["ABORTION_CONSENT", "ABORTION_ACT"]),
        ("PROFIT_ABORTION", "營利墮胎（研究候選）",
            ["ABORTION_CONSENT", "ABORTION_ACT", "ABORTION_PROFIT"]),
        ("NONCONSENSUAL_ABORTION", "未受囑託或未得承諾墮胎（研究候選）",
            ["ABORTION_NO_CONSENT", "ABORTION_ACT"]),
        ("ABORTION_ADVERTISEMENT", "公開介紹墮胎（研究候選）",
            ["ABORTION_PUBLICITY"]),
        ("DOMESTIC_VIOLENCE_REVIEW", "家庭暴力構成檢查（研究候選）",
            ["DOMESTIC_RELATION", "DOMESTIC_ABUSE"]),
        ("DOMESTIC_ORDER_VIOLATION", "違反保護令罪（研究候選）",
            ["DOMESTIC_ORDER_VALID", "DOMESTIC_ORDER_KNOWN", "DOMESTIC_ORDER_VIOLATION"]),
        ("DOMESTIC_NOTIFICATION_CHECK", "家暴通報程序（研究檢查）",
            ["DOMESTIC_SUSPICION", "DOMESTIC_NOTIFICATION_DUTY"]),
        ("ROBBERY", "強盜（研究候選）",
            ["ROBBERY_METHOD", "ROBBERY_RESISTANCE", "ROBBERY_PROPERTY", "ROBBERY_INTENT"]),
        ("SNATCHING", "搶奪（研究候選）",
            ["SNATCHING_OBJECT", "SNATCHING_ACT", "SNATCHING_INTENT"]),
        ("CONSTRUCTIVE_ROBBERY", "準強盜（研究候選）",
            ["PRECEDING_THEFT_OR_SNATCHING", "IMMEDIATE_COERCION", "COERCION_PURPOSE"]),
        ("VOYEURISM", "妨害秘密窺視竊聽竊錄（研究候選）",
            ["PRIVATE_ACTIVITY", "VOYEURISM_TOOL", "VOYEURISM_NO_CAUSE"]),
        ("SEX_IMAGE_RECORD", "未經同意攝錄性影像（研究候選）",
            ["SEX_IMAGE", "IMAGE_RECORD_NO_CONSENT", "IMAGE_NO_CAUSE"]),
        ("FORCED_SEX_IMAGE_RECORD", "強制攝錄性影像（研究候選）",
            ["SEX_IMAGE", "FORCED_IMAGE_RECORD", "IMAGE_COERCION_METHOD"]),
        ("SEX_IMAGE_DISTRIBUTION", "未經同意散布性影像（研究候選）",
            ["SEX_IMAGE", "IMAGE_DISTRIBUTION_NO_CONSENT", "IMAGE_DISTRIBUTION_ACT", "IMAGE_NO_CAUSE"]),
        ("SYNTHETIC_SEX_IMAGE", "科技合成性影像（研究候選）",
            ["SYNTHETIC_IMAGE", "SYNTHETIC_IMAGE_ACT", "IMAGE_DAMAGE_RISK"]),
        ("FIREARM_SUPPLY", "槍砲製造販賣運輸等（研究候選）",
            ["FIREARM_OBJECT", "FIREARM_SUPPLY_ACT", "FIREARM_NO_PERMISSION"]),
        ("FIREARM_POSSESSION", "槍砲持有寄藏陳列（研究候選）",
            ["FIREARM_OBJECT", "FIREARM_POSSESSION", "FIREARM_NO_PERMISSION"]),
        ("FISH_GUN_OFFENSE", "魚槍供應或持有（研究候選）",
            ["FISH_GUN_OBJECT", "FISH_GUN_ACT", "FISH_GUN_NO_PERMISSION"]),
        ("AMMUNITION_SUPPLY", "子彈製造販賣運輸等（研究候選）",
            ["AMMUNITION_OBJECT", "AMMUNITION_SUPPLY_ACT", "AMMUNITION_NO_PERMISSION"]),
        ("AMMUNITION_POSSESSION", "子彈持有寄藏陳列（研究候選）",
            ["AMMUNITION_OBJECT", "AMMUNITION_POSSESSION", "AMMUNITION_NO_PERMISSION"]),
        ("ORGANIZATION_LEAD", "發起主持操縱指揮犯罪組織（研究候選）",
            ["CRIMINAL_ORGANIZATION", "ORGANIZATION_LEAD_ACT"]),
        ("ORGANIZATION_PARTICIPATION", "參與犯罪組織（研究候選）",
            ["CRIMINAL_ORGANIZATION", "ORGANIZATION_PARTICIPATION_ACT"]),
        ("ORGANIZATION_RECRUIT", "招募犯罪組織成員（研究候選）",
            ["CRIMINAL_ORGANIZATION", "ORGANIZATION_RECRUIT_ACT"]),
        ("ORGANIZATION_FINANCING", "非成員資助犯罪組織（研究候選）",
            ["CRIMINAL_ORGANIZATION", "ORGANIZATION_FINANCING_ACT", "ORGANIZATION_NON_MEMBER"]),
        ("OBSTRUCT_OFFICIAL", "妨害公務強暴脅迫（研究候選）",
            ["OFFICIAL_DUTY", "OFFICIAL_COERCION"]),
        ("OBSTRUCT_OFFICIAL_GROUP", "聚眾妨害公務（研究候選）",
            ["OFFICIAL_DUTY", "PUBLIC_PLACE", "GROUP_THREE", "OFFICIAL_GROUP_ROLE"]),
        ("OFFICIAL_PROPERTY_DAMAGE", "毀損隱匿公務掌管物品（研究候選）",
            ["OFFICIAL_PROPERTY", "OFFICIAL_PROPERTY_ACT"]),
        ("INSULT_OFFICIAL", "侮辱公務員或公務職務（研究候選）",
            ["OFFICIAL_DUTY", "OFFICIAL_INSULT"]),
        ("HARBOR_CRIMINAL", "藏匿犯人或脫逃人（研究候選）",
            ["HARBOR_PERSON", "HARBOR_ACT"]),
        ("EVIDENCE_TAMPERING", "偽變造湮滅隱匿刑事證據（研究候選）",
            ["CRIMINAL_CASE_EVIDENCE", "EVIDENCE_TAMPERING_ACT"]),
        ("PERJURY", "偽證（研究候選）",
            ["PROCEEDING_CONTEXT", "SWORN_STATEMENT", "FALSE_STATEMENT", "MATERIAL_FACT"]),
        ("FALSE_ACCUSATION", "誣告（研究候選）",
            ["FALSE_ACCUSATION_INTENT", "ACCUSATION_TO_AUTHORITY"]),
        ("COMPUTER_INTRUSION", "入侵他人電腦（研究候選）",
            ["COMPUTER_SYSTEM", "COMPUTER_INTRUSION_METHOD", "COMPUTER_NO_CAUSE"]),
        ("DATA_TAMPERING", "取得刪除變更電磁紀錄（研究候選）",
            ["EM_RECORD", "EM_TAMPERING_ACT", "COMPUTER_NO_CAUSE", "EM_DAMAGE"]),
        ("COMPUTER_INTERFERENCE", "干擾他人電腦（研究候選）",
            ["COMPUTER_SYSTEM", "COMPUTER_INTERFERENCE_ACT", "COMPUTER_NO_CAUSE", "EM_DAMAGE"]),
        ("PUBLIC_COMPUTER_AGGRAVATION", "公務機關電腦加重檢查（研究候選）",
            ["PUBLIC_COMPUTER_SYSTEM", "COMPUTER_BASE_OFFENSE"]),
        ("MALWARE_CREATION", "製作專供犯罪電腦程式（研究候選）",
            ["MALWARE_PROGRAM", "MALWARE_USE", "EM_DAMAGE"]),
        ("MONEY_LAUNDERING", "洗錢（研究候選）",
            ["SPECIFIC_CRIME_PROCEEDS", "MONEY_LAUNDERING_ACT", "MONEY_LAUNDERING_VALUE"]),
        ("FORCED_SEXUAL_INTERCOURSE", "強制性交（研究候選）",
            ["SEXUAL_INTERCOURSE", "SEXUAL_COERCION_METHOD"]),
        ("OPPORTUNISTIC_SEXUAL_CONTACT", "乘機性交或猥褻（研究候選）",
            ["SEXUAL_CONTACT_TYPE", "SEXUAL_INCAPACITY"]),
        ("UNDERAGE_SEXUAL_CONTACT", "對未滿16歲者性交或猥褻（研究候選）",
            ["UNDERAGE_AGE", "UNDERAGE_ACT_TYPE"]),
        ("AUTHORITY_SEXUAL_CONTACT", "利用權勢性交或猥褻（研究候選）",
            ["AUTHORITY_RELATION", "AUTHORITY_EXPLOITATION", "AUTHORITY_CONTACT_TYPE"]),
        ("CHILD_PAID_SEXUAL_CONTACT", "與16歲以上未滿18歲者有對價性行為（研究候選）",
            ["PAID_SEXUAL_CONTACT", "CHILD_PAID_AGE_TIER", "CHILD_PAID_ADULT_ACTOR"]),
        ("CHILD_SEXUAL_PROCUREMENT", "使兒少為有對價性行為（研究候選）",
            ["CHILD_AGE", "PAID_SEXUAL_CONTACT", "CHILD_PROCUREMENT_ACT"]),
        ("CHILD_FORCED_PAID_SEXUAL_CONTACT", "強制兒少為有對價性行為（研究候選）",
            ["CHILD_AGE", "PAID_SEXUAL_CONTACT", "CHILD_COERCION_METHOD"]),
        ("CHILD_SEXUAL_PERFORMANCE", "使兒少性行為供人觀覽（研究候選）",
            ["CHILD_AGE", "CHILD_SEXUAL_PERFORMANCE_ACT", "CHILD_AUDIENCE"]),
        ("CHILD_IMAGE_PRODUCTION", "拍攝製造重製兒少性影像（研究候選）",
            ["CHILD_AGE", "CHILD_SEXUAL_IMAGE", "CHILD_IMAGE_PRODUCTION_ACT"]),
        ("CHILD_IMAGE_DISTRIBUTION", "散布交付販賣兒少性影像（研究候選）",
            ["CHILD_AGE", "CHILD_SEXUAL_IMAGE", "CHILD_IMAGE_DISTRIBUTION_ACT"]),
        ("CHILD_IMAGE_POSSESSION", "持有兒少性影像（研究候選）",
            ["CHILD_AGE", "CHILD_SEXUAL_IMAGE", "CHILD_IMAGE_POSSESSION_ACT", "CHILD_NO_JUSTIFICATION"])
    ];

    public static FraudDebtAnalysis Analyze(SyntheticFraudDebtCase input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (string.IsNullOrWhiteSpace(input.CaseId) || !input.CaseId.StartsWith("TEST-", StringComparison.Ordinal))
            throw new LegalAnalysisException("SYNTHETIC_CASE_ID_REQUIRED");

        TemporalContext temporal = input.Temporal ?? TemporalContext.Unspecified();
        ValidateTemporal(temporal);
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
                relations.Add(new EvidenceRelation(item.Id, elementId, direction, CallerAsserted,
                    AdmissibilityUnknown, ProbativeValueUndetermined));
                if (direction == Supports)
                    support[elementId].Add(item.Id);
                else if (direction == Contradicts)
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
            findings.AsReadOnly(), relations.AsReadOnly(), gaps.AsReadOnly(), candidates.AsReadOnly(), temporal);
        return new FraudDebtAnalysis(draft, TraceGraph.Build(input, draft));
    }

    public static ElementFinding FindElement(FraudDebtDraft draft, string elementId) =>
        draft.Elements.FirstOrDefault(element => element.ElementId == elementId)
        ?? throw new LegalAnalysisException("UNKNOWN_ELEMENT_ID");

    private static void ValidateTemporal(TemporalContext temporal)
    {
        bool valid = ValidTemporalPart(temporal.EventDateStatus, temporal.EventAt) &&
            ValidTemporalPart(temporal.ProcedureDateStatus, temporal.ProcedureAt) &&
            ValidTemporalPart(temporal.AnalysisDateStatus, temporal.AnalysisAt) &&
            temporal.TemporalRuleStatus == TemporalContext.NotVerified;
        if (!valid) throw new LegalAnalysisException("INVALID_TEMPORAL_CONTEXT");
    }

    private static bool ValidTemporalPart(string status, DateTimeOffset? value) =>
        status == TemporalContext.Provided ? value.HasValue :
        status == TemporalContext.Unknown ? !value.HasValue : false;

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
