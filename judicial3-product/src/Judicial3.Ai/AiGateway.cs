using Judicial3.Privacy;

namespace Judicial3.Ai;

/// <summary>
/// 對外模型 Provider 的出站 seam（GLOSSARY：AI Gateway 的 provider adapter）。
/// 現行兩支真 adapter：<see cref="GeminiClient"/>、<see cref="NvidiaClient"/>；
/// 測試以 Fake 實作。兩 adapter ＝ 真 seam。
/// </summary>
public interface IAiClient
{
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
/// AI 出站唯一協調入口（GLOSSARY：AI Gateway）：取密（IAiKeyProvider）→ 假名化與政策
/// 判定（Privacy Gateway）→ provider 呼叫（IAiClient）→ 本機還原。不含草稿入庫
/// （入庫由 Desktop 命令層負責，Q6）。
/// <para>
/// 出站性質由建構時的 <c>syntheticOnly</c> 集中決定（Q7）：預設 true＝僅限虛構資料，
/// 不把 true 當成真實案件通過出站審查的依據；真實案件（syntheticOnly=false）必須有
/// 未過期核准 baseline，否則在 provider 呼叫前擋下。未來依 wayfinder #16 調整 stance
/// 來源；本次重構維持現有行為。
/// </para>
/// </summary>
public sealed class AiGateway
{
    private readonly IAiKeyProvider keys;
    private readonly PrivacyGateway privacy;
    private readonly IAiClient client;
    private readonly bool syntheticOnly;
    private readonly string caseId;
    private readonly IEgressAuthorizationStore? authorizations;

    public AiGateway(IAiKeyProvider keys, PrivacyGateway privacy, IAiClient client, string caseId, bool syntheticOnly = true, IEgressAuthorizationStore? authorizations = null)
    {
        this.keys = keys ?? throw new ArgumentNullException(nameof(keys));
        this.privacy = privacy ?? throw new ArgumentNullException(nameof(privacy));
        this.client = client ?? throw new ArgumentNullException(nameof(client));
        this.caseId = !string.IsNullOrWhiteSpace(caseId) ? caseId : throw new ArgumentException("Case ID is required.", nameof(caseId));
        this.syntheticOnly = syntheticOnly;
        this.authorizations = authorizations;
    }

    /// <summary>本 gateway 使用的核准基線（null＝未核准，真實案件出站一律 Block）。</summary>
    public ApprovalBaseline? PrivacyBaseline => privacy.Baseline;

    /// <summary>出站假名化與政策邊界；呼叫端以它產出 prompt 內的假名化角色清單。</summary>
    public PrivacyGateway Privacy => privacy;

    /// <summary>此案件此資料類別是否已有一次性出站授權（T11 記帳查詢）。</summary>
    public bool IsEgressAuthorized(string dataClass) =>
        authorizations is not null && authorizations.IsClassAuthorized(caseId, dataClass);

    /// <summary>記錄一次性出站授權（T11 記帳寫入；確認 UI 由 T11 票負責）。</summary>
    public void RecordEgressAuthorization(string dataClass, DateTimeOffset approvedAt) =>
        authorizations?.RecordAuthorization(caseId, dataClass, approvedAt);

    public async Task<EgressDraft> GenerateAnalysisAsync(string model, string rawCaseText, IReadOnlyList<ParticipantHint> participants, string systemPrompt, CancellationToken cancellationToken = default)
    {
        string? apiKey = keys.Load("ai-api-key");
        if (string.IsNullOrEmpty(apiKey))
            throw new AiUnavailableException("尚未設定 API Key；請先在 AI 設定儲存 Key。");

        var (payload, context) = privacy.BuildPayload(rawCaseText, participants);

        PolicyDecision decision = privacy.CheckPolicy(payload, syntheticOnly);
        if (decision is not (PolicyDecision.AllowSynthetic or PolicyDecision.AllowApproved))
            throw new AiUnavailableException("政策不允許出站。");

        RequireEgressAuthorization("analysis");

        AiResult result = await client.GenerateAnalysisAsync(model, payload, systemPrompt, cancellationToken);

        string restored = privacy.Restore(result.DraftJson, context);
        return new EgressDraft(restored, result.Model, result.InputSha256, result.OutputSha256, result.PromptTokens, result.CompletionTokens, payload.Text, context.MappingSha256);
    }

    public async Task<EgressDraft> GenerateQuestionsAsync(string model, string rawCaseText, IReadOnlyList<ParticipantHint> participants, string systemPrompt, CancellationToken cancellationToken = default)
    {
        string? apiKey = keys.Load("ai-api-key");
        if (string.IsNullOrEmpty(apiKey))
            throw new AiUnavailableException("尚未設定 API Key；請先在 AI 設定儲存 Key。");

        var (payload, context) = privacy.BuildPayload(rawCaseText, participants);

        PolicyDecision decision = privacy.CheckPolicy(payload, syntheticOnly);
        if (decision is not (PolicyDecision.AllowSynthetic or PolicyDecision.AllowApproved))
            throw new AiUnavailableException("政策不允許出站。");

        RequireEgressAuthorization("questions");

        AiResult result = await client.GenerateQuestionsAsync(model, payload, systemPrompt, cancellationToken);

        string restored = privacy.Restore(result.DraftJson, context);
        return new EgressDraft(restored, result.Model, result.InputSha256, result.OutputSha256, result.PromptTokens, result.CompletionTokens, payload.Text, context.MappingSha256);
    }

    /// <summary>
    /// T11：真實案件出站前若未記錄過同案同類別的一次性授權則擋下。
    /// 虛構資料（syntheticOnly 且判為 AllowSynthetic）不受此限制；無記帳 store 時維持舊行為
    /// （不擋），記帳由上層決定是否裝上。
    /// </summary>
    private void RequireEgressAuthorization(string dataClass)
    {
        if (authorizations is null || syntheticOnly) return; // 無記帳或虛構單獨演練：沿用舊行為
        if (!authorizations.IsClassAuthorized(caseId, dataClass))
            throw new AiUnavailableException("此案件此分類尚未取得出站授權；請先完成一次性人工確認。");
    }
}
