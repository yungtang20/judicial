using Judicial3.Privacy;

namespace Judicial3.Ai;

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
        SanitizedPayload payload = pseudonymizer.Sanitize(text, spans);
        return (payload, pseudonymizer.BuildContext());
    }

    /// <summary>出站政策判定。未核准（真實案件無 baseline／過期）回 <see cref="PolicyDecision.Block"/>，不丟例外。</summary>
    public PolicyDecision CheckPolicy(SanitizedPayload payload, bool isSynthetic, DateOnly? today = null)
    {
        DateOnly day = today ?? DateOnly.FromDateTime(DateTime.Now.Date);
        return PolicyEngine.Decide(baseline, isSynthetic, payload, day);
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
