using Judicial3.Privacy;

namespace Judicial3.Ai;

public enum PolicyDecision { AllowSynthetic, AllowApproved, ReviewRequired, Block }

/// <summary>政策判定結果與不含個資的原因分類（逐次預覽與稽核用）。</summary>
public sealed record PolicyOutcome(PolicyDecision Decision, string Reason);

/// <summary>
/// Formal state of an <see cref="ApprovalBaseline"/>.
/// <see cref="FormalPendingFields"/> replaces the PROVISIONAL marker documented in
/// `evaluation/round0/APPROVAL_RECORD_2026-11-10.md`: the agency approval itself is confirmed
/// (business owner, 2026-11-11, see `APPROVAL_RECORD_2026-11-11.md`); only the fields reported by
/// <see cref="ApprovalBaseline.MissingFields"/> are still outstanding.
/// SEC-DEC-20261114-01：待補欄位不再單獨構成出站硬閘，但必須在逐次預覽中揭露。
/// </summary>
public enum ApprovalBaselineStatus { FormalPendingFields, Formal }

/// <summary>
/// Agency approval baseline for sending real (non-synthetic) case text to the approved model.
/// Approval, allowed scope (purposes, providers, data classes) and expiry are in force as soon as the
/// baseline is non-null and unexpired; the approving document's number, conditions and terms hash are
/// supplied later by the business owner and are reported through <see cref="MissingFields"/> meanwhile.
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

    /// <summary>
    /// 核准的用途白名單（<see cref="EgressDataClasses"/>）。空＝未核准任何用途；未知用途一律 Block。
    /// </summary>
    public IReadOnlySet<string> AllowedPurposes { get; init; } = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>
    /// 核准的供應商白名單（<see cref="EgressProviders"/>）。空＝未核准任何供應商；未列名者一律 Block
    /// （SECURITY §2：不得默認 NVIDIA 或其他服務也獲授權）。
    /// </summary>
    public IReadOnlySet<string> AllowedProviders { get; init; } = new HashSet<string>(StringComparer.Ordinal);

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
    /// approval, but the approving document has not been supplied. Real cases pass the policy gate
    /// only within the declared scope; what is still owed is exactly <see cref="MissingFields"/>.
    /// 未提供 <paramref name="allowedPurposes"/>／<paramref name="allowedProviders"/> 時，
    /// 骨架不含任何用途與供應商，真實案件一律 Block（未知授權保守阻擋）。
    /// </summary>
    public static ApprovalBaseline AgencyApprovedSkeleton(
        DateOnly expiresOn,
        IReadOnlySet<string>? allowedDataClasses = null,
        IReadOnlySet<string>? allowedPurposes = null,
        IReadOnlySet<string>? allowedProviders = null) => new(
        PendingPlaceholder,
        "機關正式核准（業務所有者 2026-11-11 確認，文號待補）",
        allowedDataClasses ?? new HashSet<string>(StringComparer.Ordinal),
        PendingPlaceholder,
        PendingPlaceholder,
        expiresOn,
        PendingPlaceholder)
    {
        AllowedPurposes = allowedPurposes ?? new HashSet<string>(StringComparer.Ordinal),
        AllowedProviders = allowedProviders ?? new HashSet<string>(StringComparer.Ordinal),
    };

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
    /// <summary>
    /// 逐項核對「已證實核准範圍」後才放行（SEC-T02／PRIV-002）。
    /// <para>
    /// 核准必須<b>明列</b>用途、供應商與資料類別，且本次出站的宣告範圍全部落在其內；
    /// 只要有一項不在範圍內、未宣告（分類未知）或核准已過期，即 Block（fail-closed）。
    /// 文號／條款雜湊待補（FormalPendingFields）不單獨硬擋，缺件由逐次預覽揭露。
    /// </para>
    /// <para>
    /// 虛構立場同樣不得跳過供應商檢查與資料類別宣告：只允許測試 Provider 白名單（PRIV-006），
    /// 未宣告資料類別的虛構載荷一律 Block，且不得靠 <c>isSynthetic</c> 讓未知或未授權範圍通過。
    /// </para>
    /// </summary>
    public static PolicyOutcome Evaluate(ApprovalBaseline? baseline, bool isSynthetic, SanitizedPayload payload, DateOnly today, EgressScope scope)
    {
        ArgumentNullException.ThrowIfNull(payload);
        ArgumentNullException.ThrowIfNull(scope);
        if (string.IsNullOrWhiteSpace(payload.Text))
            return new PolicyOutcome(PolicyDecision.Block, "外送載荷為空。");
        if (scope.Purpose is not (EgressDataClasses.Analysis or EgressDataClasses.Questions))
            return new PolicyOutcome(PolicyDecision.Block, "未知出站用途。");
        if (isSynthetic)
        {
            // I-03：虛構立場同樣不得跳過資料類別宣告（分類未知一律 Block）；
            // baseline 核准不要求，但本次載荷的資料類別必須明列，杜絕以 synthetic 偽裝未分類真實文本。
            if (scope.DataClasses.Count == 0)
                return new PolicyOutcome(PolicyDecision.Block, "虛構測試立場未宣告資料類別；分類未知不得外送。");
            return EgressProviders.SyntheticTestAllowlist.Contains(scope.Provider)
                ? new PolicyOutcome(PolicyDecision.AllowSynthetic, "虛構測試立場，供應商在測試白名單內。")
                : new PolicyOutcome(PolicyDecision.Block, $"虛構測試立場，但供應商（{scope.Provider}）不在測試 Provider 白名單內。");
        }
        if (baseline is null)
            return new PolicyOutcome(PolicyDecision.Block, "無核准基線；真實案件不得出站。");
        if (baseline.IsExpired(today))
            return new PolicyOutcome(PolicyDecision.Block, "核准已逾期。");
        if (baseline.AllowedDataClasses.Count == 0)
            return new PolicyOutcome(PolicyDecision.Block, "核准未明列任何允許資料類別。");
        if (!baseline.AllowedPurposes.Contains(scope.Purpose))
            return new PolicyOutcome(PolicyDecision.Block, $"用途（{scope.Purpose}）不在核准範圍內。");
        if (!baseline.AllowedProviders.Contains(scope.Provider))
            return new PolicyOutcome(PolicyDecision.Block, $"供應商（{scope.Provider}）不在核准範圍內。");
        if (scope.DataClasses.Count == 0)
            return new PolicyOutcome(PolicyDecision.Block, "本次出站未宣告資料類別；分類未知不得外送。");
        if (!scope.DataClasses.IsSubsetOf(baseline.AllowedDataClasses))
            return new PolicyOutcome(PolicyDecision.Block, "本次出站宣告的資料類別超出核准範圍。");
        return new PolicyOutcome(PolicyDecision.AllowApproved, "在已核准的用途、供應商與資料類別範圍內。");
    }

    /// <summary>僅取判定結果（逐次預覽與測試用）；原因見 <see cref="Evaluate"/>。</summary>
    public static PolicyDecision Decide(ApprovalBaseline? baseline, bool isSynthetic, SanitizedPayload payload, DateOnly today, EgressScope scope) =>
        Evaluate(baseline, isSynthetic, payload, today, scope).Decision;
}
