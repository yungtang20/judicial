using System.Collections.Frozen;
using Judicial3.Privacy;

namespace Judicial3.Ai;

/// <summary>
/// 對外模型 Provider 的出站 seam（GLOSSARY：AI Gateway 的 provider adapter）。
/// 現行真 adapter：<see cref="GeminiClient"/>、<see cref="NvidiaClient"/>、<see cref="AgnesClient"/>、<see cref="LightVelaClient"/>；
/// 測試以 Fake 實作；正式 adapter 走同一個出站 seam。
/// <para>
/// <see cref="ProviderName"/> 是核准與逐次確認比對供應商範圍的唯一識別（<see cref="EgressProviders"/>），
/// 不得為空：無法識別供應商時一律視為不在授權範圍。
/// </para>
/// </summary>
public interface IAiClient
{
    /// <summary>供應商名稱（<see cref="EgressProviders"/> 的合法值）。</summary>
    string ProviderName { get; }

    Task<AiResult> GenerateAnalysisAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken);

    Task<AiResult> GenerateQuestionsAsync(string model, SanitizedPayload payload, string systemPrompt, CancellationToken cancellationToken);
}

/// <summary>
/// 出站完成且還原成功的草稿：只含還原後的文字、本機預覽用假名化文字與摘要；
/// provider 失敗時不產生此物件（gateway 上拋例外，呼叫端拿不到任何不完整草稿）。
/// </summary>
public sealed record EgressDraft(
    string RestoredDraft,
    string Model,
    string InputSha256,
    string OutputSha256,
    int? PromptTokens,
    int? CompletionTokens,
    string SanitizedText,
    string MappingSha256);

/// <summary>
/// 預覽後待送出的單次出站（本機 RAM 暫存，不落盤）：<see cref="Preview"/> 供人工確認 UI，
/// <see cref="Payload"/>／<see cref="Context"/> 是 prepare 當下算出的同一份假名化載荷與還原資料，
/// 送出時必須複用這兩者（token 每次假名化隨機產生，重建載荷必然失配於已確認的雜湊）。
/// <see cref="Preview"/> 的 <see cref="EgressPreview.Scope"/> 是本次出站要被核對的實際範圍。
/// </summary>
public sealed record PreparedEgress(
    EgressPreview Preview,
    SanitizedPayload Payload,
    PseudonymizationContext Context,
    string Model,
    string SystemPrompt);

/// <summary>
/// 出站稽核摘要（PRIV-008／GOAL：不保存未去敏個資）：只帶雜湊、範圍與限制聲明，
/// <b>不含</b>載荷文字、system prompt、token 對照或任何還原資料。
/// 稽核（ai_operation 快照、JSONL audit）應改存此摘要，而非 <c>PreparedEgress.Payload.Text</c>。
/// </summary>
public sealed record EgressAuditSummary(
    string CaseId,
    string Purpose,
    string Provider,
    string Model,
    EgressStance Stance,
    IReadOnlySet<string> DataClasses,
    string PayloadSha256,
    string MappingSha256,
    string SystemPromptSha256,
    string ScopeSha256,
    PolicyDecision Decision,
    IReadOnlyList<string> PendingApprovalFields,
    IReadOnlyList<string> Limitations)
{
    /// <summary>由已預覽的載荷與 gateway 立場組出稽核摘要；不含任何明文。</summary>
    public static EgressAuditSummary From(PreparedEgress prepared, string caseId, EgressStance stance)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        ArgumentException.ThrowIfNullOrWhiteSpace(caseId);
        EgressPreview preview = prepared.Preview;
        return new EgressAuditSummary(
            caseId,
            preview.Scope.Purpose,
            preview.Scope.Provider,
            prepared.Model,
            stance,
            preview.Scope.DataClasses,
            preview.PayloadSha256,
            prepared.Context.MappingSha256,
            PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt),
            EgressTicket.ComputeScopeSha256(preview.Scope),
            preview.Decision,
            preview.PendingApprovalFields,
            preview.Limitations);
    }
}

/// <summary>
/// AI 出站唯一協調入口（GLOSSARY：AI Gateway）：取密（IAiKeyProvider）→ 假名化與政策
/// 判定（Privacy Gateway）→ provider 呼叫（IAiClient）→ 本機還原。不含草稿入庫
/// （入庫由 Desktop 命令層負責，Q6）。
/// <para>
/// 出站性質由建構時的 <c>syntheticOnly</c> 集中決定（Q7）：預設 <c>false</c>＝真實案件立場，
/// 必須有未過期核准基線且本次宣告範圍落在核准範圍內，否則在 provider 呼叫前擋下；
/// <c>true</c> 只代表本 gateway 僅執行虛構測試出站，<b>不構成真實案件的放行依據，也不免除逐次確認</b>
/// （SECURITY §1／§6：不得用 <c>isSynthetic</c> 假裝去識別化或強制放行 UNKNOWN 資料）。
/// </para>
/// <para>
/// SEC-DEC-20261114-01 逐次確認：每一次外傳——虛構或真實——都只有一條路徑：
/// <see cref="PrepareAnalysis"/>／<see cref="PrepareQuestions"/> 預覽 → 人工確認 →
/// <see cref="SendAnalysisAsync"/>／<see cref="SendQuestionsAsync"/> 並附上對應該份載荷的
/// <see cref="EgressTicket"/>（綁案件／用途／供應商／模型／立場／載荷雜湊／對照表雜湊）。
/// 沒有免除預覽的一步到位方法，也沒有「同案同類別曾確認即放行」的記帳。
/// </para>
/// </summary>
public sealed class AiGateway
{
    private static readonly IReadOnlySet<string> NoDeclaredDataClasses = new HashSet<string>(StringComparer.Ordinal);

    private readonly IAiKeyProvider keys;
    private readonly PrivacyGateway privacy;
    private readonly IAiClient client;
    private readonly bool syntheticOnly;
    private readonly string caseId;

    public AiGateway(IAiKeyProvider keys, PrivacyGateway privacy, IAiClient client, string caseId, bool syntheticOnly = false)
    {
        this.keys = keys ?? throw new ArgumentNullException(nameof(keys));
        this.privacy = privacy ?? throw new ArgumentNullException(nameof(privacy));
        this.client = client ?? throw new ArgumentNullException(nameof(client));
        this.caseId = !string.IsNullOrWhiteSpace(caseId) ? caseId : throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (string.IsNullOrWhiteSpace(client.ProviderName))
            throw new ArgumentException("Provider name is required on the AI client; an unidentifiable provider cannot be checked against the approved scope.", nameof(client));
        this.syntheticOnly = syntheticOnly;
    }

    /// <summary>本 gateway 使用的核准基線（null＝未核准，真實案件出站一律 Block）。</summary>
    public ApprovalBaseline? PrivacyBaseline => privacy.Baseline;

    /// <summary>出站假名化與政策邊界；呼叫端以它產出 prompt 內的假名化角色清單。</summary>
    public PrivacyGateway Privacy => privacy;

    /// <summary>本次出站的供應商（＝adapter 名稱）；稽核與逐次確認比對用。</summary>
    public string Provider => client.ProviderName;

    /// <summary>本 gateway 的出站立場；與確認票據的立場不符即拒送。</summary>
    public EgressStance Stance => syntheticOnly ? EgressStance.Synthetic : EgressStance.Real;

    // --- 逐次確認：prepare（純本機） → 人工確認 → send -------------------------

    /// <summary>
    /// 準備一次分析出站（純本機，不呼叫 provider）。<paramref name="declaredDataClasses"/> 是本次載荷
    /// 所含的資料分類宣告（例如「姓名」「案情」）；未宣告視為分類未知，真實案件一律 Block。
    /// </summary>
    public PreparedEgress PrepareAnalysis(string model, string rawCaseText, IReadOnlyList<ParticipantHint> participants, string systemPrompt,
        IReadOnlySet<string>? declaredDataClasses = null) =>
        Prepare(model, rawCaseText, participants, systemPrompt, EgressDataClasses.Analysis, declaredDataClasses);

    /// <summary>準備一次問句生成出站（純本機，不呼叫 provider）；宣告規則同 <see cref="PrepareAnalysis"/>。</summary>
    public PreparedEgress PrepareQuestions(string model, string rawCaseText, IReadOnlyList<ParticipantHint> participants, string systemPrompt,
        IReadOnlySet<string>? declaredDataClasses = null) =>
        Prepare(model, rawCaseText, participants, systemPrompt, EgressDataClasses.Questions, declaredDataClasses);

    /// <summary>出站（分析）；<paramref name="ticket"/> 為人工對 <paramref name="prepared"/> 預覽確認後的票據，缺件一律拒送。</summary>
    public Task<EgressDraft> SendAnalysisAsync(PreparedEgress prepared, EgressTicket? ticket, CancellationToken cancellationToken = default) =>
        SendAsync(prepared, ticket, EgressDataClasses.Analysis,
            (model, payload, systemPrompt, ct) => client.GenerateAnalysisAsync(model, payload, systemPrompt, ct), cancellationToken);

    /// <summary>出站（問句生成）；與分析同樣逐次確認。</summary>
    public Task<EgressDraft> SendQuestionsAsync(PreparedEgress prepared, EgressTicket? ticket, CancellationToken cancellationToken = default) =>
        SendAsync(prepared, ticket, EgressDataClasses.Questions,
            (model, payload, systemPrompt, ct) => client.GenerateQuestionsAsync(model, payload, systemPrompt, ct), cancellationToken);

    private PreparedEgress Prepare(string model, string rawCaseText, IReadOnlyList<ParticipantHint> participants, string systemPrompt,
        string purpose, IReadOnlySet<string>? declaredDataClasses)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(model);
        ArgumentException.ThrowIfNullOrWhiteSpace(systemPrompt);
        var scope = new EgressScope(purpose, client.ProviderName, (declaredDataClasses ?? NoDeclaredDataClasses).ToFrozenSet(StringComparer.Ordinal));
        var (preview, payload, context) = privacy.PrepareEgress(rawCaseText, participants, scope);
        // Privacy Gateway 不帶立場：政策結論由本 gateway 的 syntheticOnly 複核，與 CheckPolicy 同義。
        return new PreparedEgress(preview with { Decision = privacy.CheckPolicy(payload, scope, syntheticOnly) }, payload, context, model, systemPrompt);
    }

    private async Task<EgressDraft> SendAsync(
        PreparedEgress prepared,
        EgressTicket? ticket,
        string dataClass,
        Func<string, SanitizedPayload, string, CancellationToken, Task<AiResult>> call,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(prepared);
        EnsureApiKey();

        EgressScope scope = prepared.Preview.Scope;
        if (!string.Equals(scope.Purpose, dataClass, StringComparison.Ordinal) ||
            !string.Equals(scope.Provider, client.ProviderName, StringComparison.Ordinal))
            throw new AiUnavailableException("預覽範圍與本次出站用途或供應商不符；請重新預覽並確認。");
        PolicyOutcome outcome = privacy.EvaluatePolicy(prepared.Payload, scope, syntheticOnly);
        if (outcome.Decision is not (PolicyDecision.AllowSynthetic or PolicyDecision.AllowApproved))
            throw new AiUnavailableException("政策不允許出站：" + outcome.Reason);

        RequireTicket(ticket, prepared, dataClass, Stance);

        AiResult result = await call(prepared.Model, prepared.Payload, prepared.SystemPrompt, cancellationToken);

        string restored = privacy.Restore(result.DraftJson, prepared.Context);
        return new EgressDraft(restored, result.Model, result.InputSha256, result.OutputSha256, result.PromptTokens, result.CompletionTokens, prepared.Payload.Text, prepared.Context.MappingSha256);
    }

    private void EnsureApiKey()
    {
        if (string.IsNullOrEmpty(keys.Load("ai-api-key")))
            throw new AiUnavailableException("尚未設定 API Key；請先在 AI 設定儲存 Key。");
    }

    /// <summary>
    /// SEC-DEC-20261114-01：每一次外傳——虛構或真實——都要有針對「這一份載荷」的人工確認票據。
    /// 逐項比對立場、案件、用途（類別）、供應商、模型、載荷雜湊與對照表雜湊，通過後立刻
    /// <see cref="EgressTicket.Consume"/>（provider 呼叫前失效，失敗不返還）。
    /// </summary>
    private void RequireTicket(EgressTicket? ticket, PreparedEgress prepared, string dataClass, EgressStance stance)
    {
        if (ticket is null)
            throw new AiUnavailableException("每次外傳都必須先預覽並由人工確認（虛構立場亦同）。");
        if (ticket.Stance != stance)
            throw new AiUnavailableException($"出站確認票據的立場（{ticket.Stance}）與本次出站立場（{stance}）不符；請重新預覽並確認。");
        if (!string.Equals(ticket.CaseId, caseId, StringComparison.Ordinal))
            throw new AiUnavailableException("出站確認票據的 CaseId 與本次出站案件不符；請重新預覽並確認。");
        if (!string.Equals(ticket.DataClass, dataClass, StringComparison.Ordinal))
            throw new AiUnavailableException($"出站確認票據的 DataClass 與本次出站類別（{dataClass}）不符；請重新預覽並確認。");
        if (!string.Equals(ticket.Provider, client.ProviderName, StringComparison.Ordinal))
            throw new AiUnavailableException($"出站確認票據的 Provider 與本次出站供應商（{client.ProviderName}）不符；請重新預覽並確認。");
        if (!string.Equals(ticket.Model, prepared.Model, StringComparison.Ordinal))
            throw new AiUnavailableException("出站確認票據的 Model 與本次出站模型不符；請重新預覽並確認。");
        if (!string.Equals(ticket.SystemPromptSha256, PrivacyGateway.ComputePayloadSha256(prepared.SystemPrompt), StringComparison.Ordinal))
            throw new AiUnavailableException("出站系統指令已變更；請重新預覽並確認。");
        if (!string.Equals(ticket.ScopeSha256, EgressTicket.ComputeScopeSha256(prepared.Preview.Scope), StringComparison.Ordinal))
            throw new AiUnavailableException("出站資料範圍已變更；請重新預覽並確認。");
        if (!string.Equals(ticket.PayloadSha256, PrivacyGateway.ComputePayloadSha256(prepared.Payload.Text), StringComparison.Ordinal))
            throw new AiUnavailableException("出站確認票據的 PayloadSha256 與本次送出的假名化載荷不符；內容可能已變更，請重新預覽並確認。");
        if (!string.Equals(ticket.MappingSha256, prepared.Context.MappingSha256, StringComparison.Ordinal))
            throw new AiUnavailableException("出站確認票據的 MappingSha256 與本次送出的假名化載荷不符；請重新預覽並確認。");
        ticket.Consume();
    }
}
