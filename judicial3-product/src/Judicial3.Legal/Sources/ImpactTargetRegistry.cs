namespace Judicial3.Legal.Sources;

/// <summary>
/// Target → statute mapping used only to route statutory changes to human review.
/// Data mirrors the Python research modules' source lists (generated 2026-11-28);
/// it is not a legal conclusion and must be reconciled with each ported module.
/// </summary>
public static class ImpactTargetRegistry
{
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Default { get; } =
        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
        {
            ["element:FRAUD_KNOWLEDGE"] = new[] { "C0000001:13" },
            ["element:FRAUD_INTENT"] = new[] { "C0000001:339" },
            ["element:FRAUD_DECEPTION"] = new[] { "C0000001:339" },
            ["element:FRAUD_ERROR"] = new[] { "C0000001:339", "TPSM,115,台上,3231,20260924,1" },
            ["element:FRAUD_DISPOSITION"] = new[] { "C0000001:339" },
            ["element:FRAUD_DAMAGE"] = new[] { "C0000001:339", "TPSM,115,台上,3231,20260924,1" },
            ["element:FRAUD_BENEFIT_INTENT"] = new[] { "C0000001:339" },
            ["element:FRAUD_BENEFIT_DISPOSITION"] = new[] { "C0000001:339" },
            ["element:FRAUD_CAUSATION"] = new[] { "C0000001:339", "TPSM,115,台上,3231,20260924,1" },
            ["element:FRAUD_BENEFIT_GAIN"] = new[] { "C0000001:339" },
            ["element:FRAUD_ATTEMPT"] = new[] { "C0000001:25", "C0000001:339" },
            ["element:FRAUD_AGG_PUBLIC_AUTHORITY"] = new[] { "C0000001:339-4" },
            ["element:FRAUD_AGG_JOINT_ACTORS"] = new[] { "C0000001:339-4" },
            ["element:FRAUD_AGG_PUBLIC_DISSEMINATION"] = new[] { "C0000001:339-4" },
            ["element:FRAUD_AGG_TECH_FABRICATION"] = new[] { "C0000001:339-4" },
            ["element:FRAUD_ACT_CROSS_BORDER"] = new[] { "D0080226:44" },
            ["element:FRAUD_ACT_PARTICIPANT_CIRCUMSTANCE"] = new[] { "D0080226:44" },
            ["element:FRAUD_ACT_ORGANIZATION_LEADERSHIP"] = new[] { "D0080226:44" },
            ["element:CIVIL_OBLIGATION"] = new[] { "B0000001:229" },
            ["element:CIVIL_DUE_DATE"] = new[] { "B0000001:229" },
            ["element:CIVIL_NON_PERFORMANCE"] = new[] { "B0000001:229" },
            ["element:CIVIL_NO_ATTRIUTABLE_CAUSE"] = new[] { "B0000001:230" },
            ["element:CIVIL_DELAY_DAMAGE"] = new[] { "B0000001:231" },
            ["criminal_review:unlawfulness"] = new[] { "C0000001:23", "C0000001:24" },
            ["criminal_review:culpability"] = new[] { "C0000001:16", "C0000001:19" },
            ["special_fraud:amount_review"] = new[] { "D0080226:43", "C0000001:339-4", "C0000001:2" },
            ["special_fraud:confession_review"] = new[] { "D0080226:47", "D0080226:2", "D0080226:58", "C0000001:2" },
            ["special_fraud:joint_trial_procedure"] = new[] { "D0080226:44", "C0010001:284-1" },
            ["police_procedure:SUSPECT"] = new[]
            {
                "C0010001:95", "C0010001:96", "C0010001:98", "C0010001:100-1",
                "C0010001:100-2", "C0010001:100-3", "C0010001:156"
            },
            ["police_procedure:WITNESS"] = new[] { "C0010001:196-1" },
            ["police_procedure:VICTIM"] = new[] { "C0010001:242" },
            ["police_review:CLASSIFY_INTAKE"] = new[] { "C0010001:242" },
            ["police_review:REVIEW_ORAL_RECORD"] = new[] { "C0010001:242" },
            ["police_review:VERIFY_COMPLAINT_REQUIREMENT"] = new[] { "C0010001:242" },
            ["police_review:VERIFY_COMPLAINT_STANDING"] = new[]
            {
                "C0010001:232", "C0010001:233", "C0010001:234",
                "C0010001:235", "C0010001:236", "C0010001:236-1"
            },
            ["police_review:VERIFY_COMPLAINT_PERIOD"] = new[] { "C0010001:237" },
            ["police_review:VERIFY_REPORTING_CHANNEL"] = new[] { "C0010001:230", "C0010001:231" },
            ["police_review:VERIFY_CRIMINAL_SUSPICION"] = new[] { "C0010001:230", "C0010001:231" },
            ["police_review:PAUSE_INTERVIEW"] = new[] { "C0010001:95", "C0010001:100-2", "C0010001:196-1" },
            ["police_review:VERIFY_SUSPECT_NOTICE"] = new[] { "C0010001:95", "C0010001:100-2" },
            ["police_review:VERIFY_WITNESS_SCOPE"] = new[] { "C0010001:196-1" },
            ["police_review:VERIFY_VICTIM_PROTECTION_NOTICE"] = new[] { "I0050005:3", "I0050005:12" },
            ["police_review:REVIEW_VOLUNTARY_MATERIAL_INVENTORY"] = Array.Empty<string>(),
            ["police_powers:VERIFY_ARTICLE_6_GROUND"] = new[] { "D0080145:6" },
            ["police_powers:VERIFY_DESIGNATED_SITE_AUTHORITY"] = new[] { "D0080145:6" },
            ["police_powers:VERIFY_ARTICLE_7_MEASURE"] = new[] { "D0080145:7" },
            ["police_powers:VERIFY_BODY_INSPECTION_FACT"] = new[] { "D0080145:7" },
            ["police_powers:VERIFY_DUTY_POST_DETENTION"] = new[] { "D0080145:7" },
            ["police_powers:REVIEW_OBJECTION_HANDLING"] = new[] { "D0080145:29" }
        };
}