using Judicial3.Privacy;

namespace Judicial3.Ai;

public enum PolicyDecision { AllowSynthetic, AllowApproved, ReviewRequired, Block }

/// <summary>
/// Formal state of an <see cref="ApprovalBaseline"/>.
/// <see cref="FormalPendingFields"/> replaces the PROVISIONAL marker documented in
/// `evaluation/round0/APPROVAL_RECORD_2026-11-10.md`: the agency approval itself is confirmed
/// (business owner, 2026-11-11, see `APPROVAL_RECORD_2026-11-11.md`); only the fields reported by
/// <see cref="ApprovalBaseline.MissingFields"/> are still outstanding.
/// </summary>
public enum ApprovalBaselineStatus { FormalPendingFields, Formal }

/// <summary>
/// Agency approval baseline for sending real (non-synthetic) case text to the approved model.
/// Approval, allowed data classes and expiry are in force as soon as the baseline is non-null and
/// unexpired; the approving document's number, conditions and terms hash are supplied later by the
/// business owner and are reported through <see cref="MissingFields"/> meanwhile.
/// </summary>
public sealed record ApprovalBaseline(
    string DocumentNumber,
    string Approver,
    IReadOnlySet<string> AllowedDataClasses,
    string TermsVersion,
    string TermsSha256,
    DateOnly ExpiresOn,
    string ApprovalConditions = "")
{
    /// <summary>Sentinel written into a field the approving document has not supplied yet.</summary>
    public const string PendingPlaceholder = "PENDING";

    /// <summary>Fields the business owner must still supply; everything else is already in force.</summary>
    public static readonly IReadOnlyList<string> PendingFieldNames =
    [
        nameof(DocumentNumber),
        nameof(ApprovalConditions),
        nameof(TermsVersion),
        nameof(TermsSha256),
    ];

    public static bool IsPendingValue(string? value) =>
        string.IsNullOrWhiteSpace(value) || string.Equals(value, PendingPlaceholder, StringComparison.Ordinal);

    /// <summary>Empty once the approving document has been supplied in full.</summary>
    public IReadOnlyList<string> MissingFields =>
        [.. PendingFieldNames.Where(name => IsPendingValue(FieldValue(name)))];

    public ApprovalBaselineStatus Status =>
        MissingFields.Count == 0 ? ApprovalBaselineStatus.Formal : ApprovalBaselineStatus.FormalPendingFields;

    public bool IsExpired(DateOnly today) => today > ExpiresOn;

    /// <summary>
    /// 2026-11-11 skeleton: the business owner confirmed that AI egress (Gemini) has formal agency
    /// approval, but the approving document has not been supplied. Real cases pass the policy gate;
    /// what is still owed is exactly <see cref="MissingFields"/>.
    /// </summary>
    public static ApprovalBaseline AgencyApprovedSkeleton(DateOnly expiresOn, IReadOnlySet<string>? allowedDataClasses = null) => new(
        PendingPlaceholder,
        "機關正式核准（業務所有者 2026-11-11 確認，文號待補）",
        allowedDataClasses ?? new HashSet<string>(StringComparer.Ordinal),
        PendingPlaceholder,
        PendingPlaceholder,
        expiresOn,
        PendingPlaceholder);

    private string FieldValue(string name) => name switch
    {
        nameof(DocumentNumber) => DocumentNumber,
        nameof(ApprovalConditions) => ApprovalConditions,
        nameof(TermsVersion) => TermsVersion,
        nameof(TermsSha256) => TermsSha256,
        _ => throw new ArgumentOutOfRangeException(nameof(name), name, "Not a pending baseline field."),
    };
}

public static class PolicyEngine
{
    public static PolicyDecision Decide(ApprovalBaseline? baseline, bool isSynthetic, SanitizedPayload payload, DateOnly today)
    {
        if (isSynthetic) return PolicyDecision.AllowSynthetic;
        if (baseline is null) return PolicyDecision.Block;
        // T01（P0）：真實案件出站須「核准完整」——待補欄位（FormalPendingFields）＝未核准，不可出站。
        if (baseline.Status is not ApprovalBaselineStatus.Formal) return PolicyDecision.Block;
        // 核准必須明列允許的資料類別；無允許類別＝無可外傳內容。
        if (baseline.AllowedDataClasses.Count == 0) return PolicyDecision.Block;
        if (baseline.IsExpired(today)) return PolicyDecision.Block;
        return PolicyDecision.AllowApproved;
    }
}
