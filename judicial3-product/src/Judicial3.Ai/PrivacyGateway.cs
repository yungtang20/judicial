using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Judicial3.Privacy;

namespace Judicial3.Ai;

/// <summary>
/// 本機自動處理範圍的如實聲明，隨逐次預覽揭露（SECURITY §2；PRIV-005／016／017）：
/// 目前只替換「已登錄參與者姓名」，其餘可識別資訊仍在自動遮蔽範圍之外。
/// 核准管線與驗收不得因此宣稱已完成完整去識別化。
/// </summary>
public static class EgressLimitations
{
    public const string RegisteredNamesOnly =
        "本機將已登錄參與者姓名與自動偵測的電話、電子郵件、身分證字號、車牌、案號、含路名或行政區（市/縣＋區/鄉/鎮/市）地址、上下文帳號及長碼數字格式替換為 [P-…] 記號；未登錄的姓名、暱稱、無路名且無行政區的地址（如「某處附近」）、無上下文短帳號及其他可識別資訊不在自動遮蔽範圍，可能仍留在送出的載荷中。自動偵測僅依格式召回，不保證全部命中。確認前請自行檢視載荷全文。";

    /// <summary>本次出站適用的限制聲明（逐次預覽與稽核皆須揭露）。</summary>
    public static IReadOnlyList<string> Current { get; } = Array.AsReadOnly(new[] { RegisteredNamesOnly });
}

/// <summary>
/// 出站人工確認用的預覽（SEC-DEC-20261114-01 逐次確認）：
/// <see cref="SanitizedText"/> 為實際會外傳的假名化文字，<see cref="Tokens"/> 供人核對
/// 「哪個記號對應誰」，<see cref="PendingApprovalFields"/> 揭露核准文件的缺件，
/// <see cref="Scope"/> 揭露本次將被核對的用途／供應商／宣告資料類別，
/// <see cref="Limitations"/> 揭露本機自動遮蔽的極限，
/// <see cref="PayloadSha256"/>／<c>PseudonymizationContext.MappingSha256</c> 一起綁定
/// <see cref="EgressTicket"/>。
/// </summary>
public sealed record EgressPreview(
    string SanitizedText,
    IReadOnlyList<(string Token, string Original)> Tokens,
    PolicyDecision Decision,
    IReadOnlyList<string> PendingApprovalFields,
    string PayloadSha256,
    EgressScope Scope,
    IReadOnlyList<string> Limitations);

/// <summary>
/// 參與者假名化提示：本名、身分（Victim/Suspect/Witness/Other）與穩定 participant ID（T02）。
/// entity id 以 participant GUID 決定：同人多次出現得同一記號；同名不同人（不同 GUID）
/// 於同一文字位置被兩身分宣稱時，由 Pseudonymizer 的 span 衝突檢查 fail-closed 拒合併。
/// </summary>
public sealed record ParticipantHint(string Name, string Role, Guid ParticipantId);

/// <summary>
/// 假名化與資料外傳政策的唯一執行邊界（GLOSSARY：Privacy Gateway）：
/// 唯一建構對外出站載荷 <see cref="SanitizedPayload"/> 的地方；token 對照與案件識別
/// 封裝在本機 <see cref="PseudonymizationContext"/>，不隨載荷對外。
/// </summary>
public sealed class PrivacyGateway
{
    private readonly Pseudonymizer pseudonymizer;
    private readonly ApprovalBaseline? baseline;

    public PrivacyGateway(Guid caseId, ApprovalBaseline? baseline = null)
    {
        this.pseudonymizer = new Pseudonymizer(caseId);
        this.baseline = baseline;
    }

    /// <summary>本 gateway 出站使用的核准基線；null＝未核准真實案件，僅虛構資料可出站。</summary>
    public ApprovalBaseline? Baseline => baseline;

    /// <summary>假名化案件文字：參與者姓名替換為 [P-XXX] 記號；回對外載荷與本機還原資料。
    /// entity id 以 participant GUID 決定（T02）：同人多次出現得同一記號；同名不同人
    /// 在同一位置被兩身分宣稱時 fail-closed 拒合併。</summary>
    public (SanitizedPayload Payload, PseudonymizationContext Context) BuildPayload(
        string text, IReadOnlyList<ParticipantHint> participants)
    {
        var spans = new List<SensitiveSpan>();
        foreach (ParticipantHint participant in participants)
        {
            if (string.IsNullOrWhiteSpace(participant.Name)) continue;
            string entityId = participant.ParticipantId.ToString("N");
            int index = 0;
            while ((index = text.IndexOf(participant.Name, index, StringComparison.Ordinal)) >= 0)
            {
                spans.Add(new SensitiveSpan(index, participant.Name.Length, entityId));
                index += participant.Name.Length;
            }
        }
        // I-04（PRIV-005 部分）：自動偵測手機/市話/Email/身分證字號格式並遮蔽；
        // 與參與者 span 重疊時參與者優先，自動 span 彼此去重疊。此為格式召回，非完整去識別化保證。
        spans.AddRange(AutoIdentifierSpans(text, spans));
        SanitizedPayload payload = pseudonymizer.Sanitize(text, spans);
        return (payload, pseudonymizer.BuildContext());
    }

    private static readonly Regex[] AutoPatterns =
    [
        new(@"(?<!\d)09\d{2}-?\d{3}-?\d{3}(?!\d)", RegexOptions.Compiled), // 手機
        new(@"(?<!\d)\(0\d{1,2}\)\d{6,8}(?!\d)", RegexOptions.Compiled), // 市話（括號區碼）
        new(@"(?<!\d)0\d{1,2}-\d{6,7}(?!\d)", RegexOptions.Compiled), // 市話（破折）
        new(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.Compiled), // Email
        new(@"(?<![A-Z0-9])[A-Z][12]\d{8}(?!\d)", RegexOptions.Compiled), // 身分證字號格式
        new(@"(?<![A-Z0-9])[A-Z]{2,3}-?\d{3,4}(?!\d)", RegexOptions.Compiled), // 車牌格式
        new(@"\d{2,3}年度[^\s，。；、]{1,12}字第\d+號", RegexOptions.Compiled), // 案號格式（如 115年度偵字第1234號）
        new(@"[\u4e00-\u9fa5]{2,}(?:路|街|大道)[^\s，。；、]{0,20}號", RegexOptions.Compiled), // 地址（含路名與號）
        new(@"[\u4e00-\u9fa5]{1,3}(?:市|縣)[\u4e00-\u9fa5]{1,3}(?:區|鄉|鎮|市)[^\s，。；、]{0,15}", RegexOptions.Compiled), // 行政區地址（無路名，如「台中市西屯區附近」）
        new(@"(?:帳號|帳戶|帳戶號碼|銀行帳號|匯款帳號)\s*[:：#]?\s*\d{6,16}", RegexOptions.Compiled), // 上下文帳號
        new(@"(?<!\d)\d{11,16}(?!\d)", RegexOptions.Compiled), // 長碼數字（帳號等；至少 11 位以避開電話與短號碼）
    ];

    private static List<SensitiveSpan> AutoIdentifierSpans(string text, List<SensitiveSpan> prioritySpans)
    {
        var accepted = new List<SensitiveSpan>(prioritySpans);
        var result = new List<SensitiveSpan>();
        foreach (var pattern in AutoPatterns)
        {
            foreach (Match match in pattern.Matches(text))
            {
                var span = new SensitiveSpan(match.Index, match.Length, "auto:" + match.Value);
                if (accepted.Any(a => match.Index < a.End && a.Start < match.Index + match.Length)) continue;
                accepted.Add(span);
                result.Add(span);
            }
        }
        return result;
    }

    /// <summary>
    /// 準備一次出站（SEC-DEC-20261114-01 逐次確認）：假名化後回預覽、同一份載荷與本機還原資料。
    /// 呼叫端必須複用回傳的載荷與 context——token 每次假名化隨機產生，重建載荷會得到不同雜湊而失配——
    /// 並以 <see cref="EgressPreview.PayloadSha256"/> 與 <c>Context.MappingSha256</c> 鑄造
    /// <see cref="EgressTicket"/>。本方法不知道出站立場（虛構／真實），
    /// <see cref="EgressPreview.Decision"/> 以真實案件判定，呼叫端須以自身 stance 複核。
    /// </summary>
    public (EgressPreview Preview, SanitizedPayload Payload, PseudonymizationContext Context) PrepareEgress(
        string text, IReadOnlyList<ParticipantHint> participants, EgressScope scope)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(scope);
        var (payload, context) = BuildPayload(text, participants);
        var preview = new EgressPreview(
            payload.Text,
            [.. context.Mapping.OrderBy(entry => entry.Key, StringComparer.Ordinal).Select(entry => (entry.Key, entry.Value.Original))],
            CheckPolicy(payload, scope, isSynthetic: false),
            baseline?.MissingFields ?? [],
            ComputePayloadSha256(payload.Text),
            scope,
            EgressLimitations.Current);
        return (preview, payload, context);
    }

    /// <summary>假名化載荷文字的 SHA-256（大寫十六進位）；出站確認票據的比對基準。</summary>
    public static string ComputePayloadSha256(string sanitizedText)
    {
        ArgumentNullException.ThrowIfNull(sanitizedText);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(sanitizedText)));
    }

    /// <summary>
    /// 出站政策判定：逐項核對 <paramref name="scope"/> 是否落在已核准範圍（用途／供應商／資料類別）內。
    /// 未核准（真實案件無 baseline／過期／範圍不符／分類未知）回 <see cref="PolicyDecision.Block"/>，不丟例外。
    /// </summary>
    public PolicyDecision CheckPolicy(SanitizedPayload payload, EgressScope scope, bool isSynthetic, DateOnly? today = null)
    {
        DateOnly day = today ?? DateOnly.FromDateTime(DateTime.Now.Date);
        return PolicyEngine.Decide(baseline, isSynthetic, payload, day, scope);
    }

    /// <summary>出站政策判定與原因（逐次預覽／拒送訊息用；原因不含載荷文字或個資）。</summary>
    public PolicyOutcome EvaluatePolicy(SanitizedPayload payload, EgressScope scope, bool isSynthetic, DateOnly? today = null)
    {
        DateOnly day = today ?? DateOnly.FromDateTime(DateTime.Now.Date);
        return PolicyEngine.Evaluate(baseline, isSynthetic, payload, day, scope);
    }

    /// <summary>把 Provider 回傳的假名化結果還原為原始文字；還原資料只存在本機 context。</summary>
    public string Restore(string sanitizedText, PseudonymizationContext context) =>
        pseudonymizer.Restore(sanitizedText, context);

    /// <summary>把參與者姓名假名化（同一人跨次呼叫得同一記號）；供 prompt 角色清單使用。
    /// 記號以 participant GUID 決定，與 <see cref="BuildPayload"/> 一致（T02）。</summary>
    public string PseudonymizeParticipant(string name, Guid participantId)
    {
        var span = new SensitiveSpan(0, name.Length, participantId.ToString("N"));
        return pseudonymizer.Sanitize(name, [span]).Text;
    }

    /// <summary>由既有載荷建立本機還原資料；跨 case 還原會被擋。</summary>
    public PseudonymizationContext BuildContext() =>
        pseudonymizer.BuildContext();
}
