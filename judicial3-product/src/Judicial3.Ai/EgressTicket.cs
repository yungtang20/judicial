using System.Collections.Frozen;

namespace Judicial3.Ai;

/// <summary>
/// 出站資料類別（用途）：與 <c>case:&lt;caseId&gt;:egress-auth</c> 時代相同的兩個類別名，
/// 是 <see cref="EgressTicket.DataClass"/> 與 <see cref="EgressScope.Purpose"/> 的唯一合法值。
/// </summary>
public static class EgressDataClasses
{
    public const string Analysis = "analysis";
    public const string Questions = "questions";
}

/// <summary>
/// 出站立場。<see cref="Synthetic"/>＝僅虛構測試資料；<see cref="Real"/>＝真實案件，須通過核准範圍
/// 與逐次確認。立場由 <see cref="AiGateway"/> 建構時決定，並逐張寫進 <see cref="EgressTicket"/>；
/// 立場不符即拒送，避免用虛構確認放行真實案件（或反之）。
/// </summary>
public enum EgressStance { Synthetic, Real }

/// <summary>
/// 已實作 provider adapter 的名稱（＝<see cref="IAiClient.ProviderName"/>），
/// 也是 <see cref="EgressScope.Provider"/> 與 <see cref="ApprovalBaseline.AllowedProviders"/> 的詞彙。
/// </summary>
public static class EgressProviders
{
    public const string Gemini = "Gemini";
    public const string Nvidia = "NVIDIA";
    public const string Agnes = "Agnes";
    public const string LightVela = "LightVela";

    /// <summary>
    /// 虛構測試可用的 provider 白名單（PRIV-006：測試用虛構資料另有限定的 Provider 白名單）。
    /// <b>不是機關授予真實案件的供應商範圍</b>：真實案件只認核准基線的
    /// <see cref="ApprovalBaseline.AllowedProviders"/>（SECURITY §2：不得默認 NVIDIA 或其他服務也獲授權）。
    /// 新增 adapter 時必須在此與核准基線分別明示，不得預設繼承。
    /// </summary>
    public static readonly IReadOnlySet<string> SyntheticTestAllowlist =
        new[] { Gemini, Nvidia, Agnes, LightVela }.ToFrozenSet(StringComparer.Ordinal);
}

/// <summary>
/// 一次出站的宣告範圍：用途（<see cref="EgressDataClasses"/>）、供應商（<see cref="EgressProviders"/>）
/// 與呼叫端宣告的實際資料分類（例如「姓名」「案情」）。
/// <para>
/// 核准基線必須逐項涵蓋三者（用途、供應商、分類），否則 <see cref="PolicyEngine"/> 一律回
/// <see cref="PolicyDecision.Block"/>。分類未宣告（空集合）視為未知，同樣 Block——不因為
/// <c>AllowedDataClasses</c> 非空就當成通用放行。
/// </para>
/// </summary>
public sealed record EgressScope(string Purpose, string Provider, IReadOnlySet<string> DataClasses);

/// <summary>
/// 一次性出站確認票據（SEC-DEC-20261114-01 逐次確認）。
/// <para>
/// 人工在預覽（<see cref="EgressPreview"/>）確認後才可鑄票；票據綁定案件、用途（資料類別）、供應商、
/// 模型、出站立場、假名化載荷雜湊與 token 對照表雜湊。<see cref="Consume"/> 於 provider 呼叫前執行，
/// 失敗不返還（fail-closed）：每一次外傳——含虛構立場——都必須重新預覽並確認，
/// 沒有「同案同類別免再確認」的記帳，也沒有「虛構立場免確認」的旁路。
/// </para>
/// </summary>
public sealed class EgressTicket
{
    /// <summary>案件 GUID，<c>"D"</c> 格式（與 <c>AiGateway</c> 建構時的 caseId 相同）。</summary>
    public required string CaseId { get; init; }

    /// <summary><see cref="EgressDataClasses.Analysis"/> 或 <see cref="EgressDataClasses.Questions"/>。</summary>
    public required string DataClass { get; init; }

    /// <summary>供應商（＝<see cref="IAiClient.ProviderName"/>）；與實際 adapter 不符即拒送（供應商錯配）。</summary>
    public required string Provider { get; init; }

    /// <summary>模型名稱；與本次預覽載荷所用的模型不符即拒送。</summary>
    public required string Model { get; init; }

    /// <summary>確認當時的出站立場；與 gateway 立場不符即拒送。</summary>
    public required EgressStance Stance { get; init; }

    /// <summary>大寫十六進位 SHA-256(UTF8 假名化載荷文字)（= <see cref="EgressPreview.PayloadSha256"/>）。</summary>
    public required string PayloadSha256 { get; init; }

    /// <summary>大寫十六進位 token 對照表雜湊（= <c>PseudonymizationContext.MappingSha256</c>；無 token 時為空表定數）。</summary>
    public required string MappingSha256 { get; init; }

    /// <summary>確認時的系統指令雜湊。</summary>
    public required string SystemPromptSha256 { get; init; }

    /// <summary>確認時的用途、供應商及資料分類雜湊。</summary>
    public required string ScopeSha256 { get; init; }

    public static string ComputeScopeSha256(EgressScope scope) =>
        PrivacyGateway.ComputePayloadSha256(System.Text.Json.JsonSerializer.Serialize(new
        {
            scope.Purpose,
            scope.Provider,
            DataClasses = scope.DataClasses.OrderBy(value => value, StringComparer.Ordinal).ToArray()
        }));

    /// <summary>人工確認時間（稽核用；不參與有效性判定）。</summary>
    public DateTimeOffset ConfirmedAt { get; init; }

    private int consumed;

    public bool IsConsumed => Volatile.Read(ref consumed) != 0;

    /// <summary>讓票據失效；重複使用會丟例外（每次外傳都要重新確認）。</summary>
    public void Consume()
    {
        if (Interlocked.Exchange(ref consumed, 1) != 0)
            throw new InvalidOperationException("出站確認票據只能使用一次；請重新預覽並確認。");
    }
}
