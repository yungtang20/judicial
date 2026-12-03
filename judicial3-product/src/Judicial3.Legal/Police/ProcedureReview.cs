using System.Text.Json.Serialization;

namespace Judicial3.Legal.Police;

public sealed class PoliceContractException : Exception
{
    public string Code { get; }

    public PoliceContractException(string code) : base(code) => Code = code;
}

public sealed record ProcedureCheckpoint(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("source_ids")] IReadOnlyList<string> SourceIds);

public sealed record ProcedureReviewResult(
    [property: JsonPropertyName("status")] string Status,
    [property: JsonPropertyName("legal_assessment")] string LegalAssessment,
    [property: JsonPropertyName("product_field_use")] string ProductFieldUse,
    [property: JsonPropertyName("internal_sop")] string InternalSop,
    [property: JsonPropertyName("event_date_applicability")] string EventDateApplicability,
    [property: JsonPropertyName("checkpoints")] IReadOnlyList<ProcedureCheckpoint> Checkpoints);

/// <summary>
/// Research-only intake screen. It names procedure checkpoints for human review and never
/// decides validity, field action or the applicable law at the event date.
/// </summary>
public static class ProcedureReview
{
    public const string ResearchOnly = "RESEARCH_ONLY";
    public const string LegalAssessmentNotDetermined = "HUMAN_REVIEW_REQUIRED";
    public const string ProductFieldUseNotPermitted = "NOT_PERMITTED";
    public const string InternalSopUnknown = "UNKNOWN";
    public const string EventDateNotVerified = "NOT_VERIFIED";
    public const string HumanReviewRequired = "HUMAN_REVIEW_REQUIRED";
    public const string InvalidStateCode = "INVALID_PROCEDURE_STATE";

    private static readonly Dictionary<string, string[]> Allowed = new(StringComparer.Ordinal)
    {
        ["intake"] = ["REPORT", "COMPLAINT", "DENUNCIATION", "UNKNOWN"],
        ["intake_form"] = ["ORAL", "WRITTEN", "UNKNOWN"],
        ["criminal_suspicion"] = ["YES", "NO", "UNKNOWN"],
        ["complaint_required"] = ["YES", "NO", "UNKNOWN"],
        ["role"] = ["SUSPECT", "WITNESS", "VICTIM", "REPORTER", "UNKNOWN"],
        ["role_change_pending"] = ["YES", "NO", "UNKNOWN"],
        ["rights_expression"] = ["YES", "NO", "UNKNOWN"],
        ["victim_protection_scope"] = ["YES", "NO", "UNKNOWN"],
        ["voluntary_material_received"] = ["YES", "NO", "UNKNOWN"]
    };

    private static readonly Dictionary<string, string[]> References = new(StringComparer.Ordinal)
    {
        ["CLASSIFY_INTAKE"] = ["C0010001:242"],
        ["REVIEW_ORAL_RECORD"] = ["C0010001:242"],
        ["VERIFY_COMPLAINT_REQUIREMENT"] = ["C0010001:242"],
        ["VERIFY_COMPLAINT_STANDING"] =
        [
            "C0010001:232", "C0010001:233", "C0010001:234", "C0010001:235", "C0010001:236", "C0010001:236-1"
        ],
        ["VERIFY_COMPLAINT_PERIOD"] = ["C0010001:237"],
        ["VERIFY_REPORTING_CHANNEL"] = ["C0010001:230", "C0010001:231"],
        ["VERIFY_CRIMINAL_SUSPICION"] = ["C0010001:230", "C0010001:231"],
        ["PAUSE_INTERVIEW"] = ["C0010001:95", "C0010001:100-2", "C0010001:196-1"],
        ["VERIFY_SUSPECT_NOTICE"] = ["C0010001:95", "C0010001:100-2"],
        ["VERIFY_WITNESS_SCOPE"] = ["C0010001:196-1"],
        ["VERIFY_VICTIM_PROTECTION_NOTICE"] = ["I0050005:3", "I0050005:12"],
        ["REVIEW_VOLUNTARY_MATERIAL_INVENTORY"] = []
    };

    public static ProcedureReviewResult Review(IReadOnlyDictionary<string, string?> data)
    {
        ArgumentNullException.ThrowIfNull(data);
        foreach ((string key, string? value) in data)
        {
            if (!Allowed.TryGetValue(key, out string[]? allowed) || value is null || !allowed.Contains(value, StringComparer.Ordinal))
                throw new PoliceContractException(InvalidStateCode);
        }

        string State(string key) => data.TryGetValue(key, out string? value) ? value! : "UNKNOWN";

        string intake = State("intake");
        string intakeForm = State("intake_form");
        string complaintRequired = State("complaint_required");
        string criminalSuspicion = State("criminal_suspicion");
        string role = State("role");
        string roleChangePending = State("role_change_pending");
        string rightsExpression = State("rights_expression");
        string victimProtectionScope = State("victim_protection_scope");
        string voluntaryMaterialReceived = State("voluntary_material_received");

        var checkpoints = new List<ProcedureCheckpoint>();
        void Add(string code) => checkpoints.Add(new ProcedureCheckpoint(code, HumanReviewRequired, References[code]));

        if (intake is "REPORT" or "UNKNOWN")
            Add("CLASSIFY_INTAKE");
        else if (intakeForm != "WRITTEN")
            Add("REVIEW_ORAL_RECORD");

        if (complaintRequired == "UNKNOWN" || (complaintRequired == "YES" && intake != "COMPLAINT"))
            Add("VERIFY_COMPLAINT_REQUIREMENT");
        if (intake == "COMPLAINT" || complaintRequired == "YES")
            Add("VERIFY_COMPLAINT_STANDING");
        if (complaintRequired == "YES")
            Add("VERIFY_COMPLAINT_PERIOD");

        if (criminalSuspicion == "YES")
            Add("VERIFY_REPORTING_CHANNEL");
        else if (criminalSuspicion == "UNKNOWN")
            Add("VERIFY_CRIMINAL_SUSPICION");

        if (rightsExpression != "NO" || roleChangePending != "NO" || role == "UNKNOWN")
            Add("PAUSE_INTERVIEW");
        else if (role == "SUSPECT")
            Add("VERIFY_SUSPECT_NOTICE");
        else if (role == "WITNESS")
            Add("VERIFY_WITNESS_SCOPE");

        if (victimProtectionScope != "NO" && (role == "VICTIM" || victimProtectionScope == "YES"))
            Add("VERIFY_VICTIM_PROTECTION_NOTICE");
        if (voluntaryMaterialReceived == "YES")
            Add("REVIEW_VOLUNTARY_MATERIAL_INVENTORY");

        return new ProcedureReviewResult(
            ResearchOnly, LegalAssessmentNotDetermined, ProductFieldUseNotPermitted,
            InternalSopUnknown, EventDateNotVerified, checkpoints.AsReadOnly());
    }
}
