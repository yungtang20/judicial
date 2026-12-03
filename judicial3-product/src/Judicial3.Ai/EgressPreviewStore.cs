using System.Collections.Concurrent;

namespace Judicial3.Ai;

/// <summary>
/// 一次已預覽、待人工確認後送出的出站準備（RAM 只在，不落盤、不跨行程）。
/// <see cref="Prepared"/> 是預覽當下算出的同一份假名化載荷與還原資料；送出時必須複用它
/// （token 每次假名化隨機產生，重建載荷會得到不同雜湊而與已確認票據失配）。
/// </summary>
public sealed record EgressPreparedEntry(
    Guid PreviewId,
    string CaseId,
    long SourceRevision,
    PreparedEgress Prepared,
    string DataClass,
    string Provider,
    string ParticipantDigest,
    IReadOnlyDictionary<string, Guid> Targets,
    DateTimeOffset PreparedAt);

/// <summary>
/// 出站預覽一次性憑證儲存（SEC-DEC-20261114-01：取消／逾時／換案／內容變動須阻止 HTTP 出站）。
/// 純記憶體：預覽以 <see cref="Register"/> 建立；確認送出以 <see cref="Claim"/> 原子取得（同時移除，
/// 重放／二次確認即失敗）；TTL 到期即失效。任何失敗路徑都不會觸及 provider。
/// </summary>
public sealed class EgressPreviewStore
{
    private readonly TimeSpan ttl;
    private readonly TimeProvider timeProvider;
    private readonly ConcurrentDictionary<Guid, EgressPreparedEntry> entries = new();

    public EgressPreviewStore(TimeSpan? ttl = null, TimeProvider? timeProvider = null)
    {
        this.ttl = ttl ?? TimeSpan.FromMinutes(10);
        this.timeProvider = timeProvider ?? TimeProvider.System;
        if (ttl is { TotalSeconds: <= 0 }) throw new ArgumentOutOfRangeException(nameof(ttl), "TTL must be positive.");
    }

    /// <summary>目前未過期的預覽數（僅供測試／顯示）。</summary>
    public int PendingCount
    {
        get
        {
            DateTimeOffset now = timeProvider.GetUtcNow();
            int count = 0;
            foreach (var entry in entries.Values)
                if (now - entry.PreparedAt < ttl) count++;
            return count;
        }
    }

    /// <summary>登記一次預覽（純本機，不呼叫 provider）；回傳預覽 id 供確認步驟使用。</summary>
    public Guid Register(string caseId, long sourceRevision, PreparedEgress prepared, string dataClass, string provider, string participantDigest, IReadOnlyDictionary<string, Guid> targets)
    {
        if (string.IsNullOrWhiteSpace(caseId)) throw new ArgumentException("Case id is required.", nameof(caseId));
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        ArgumentNullException.ThrowIfNull(prepared);
        if (string.IsNullOrWhiteSpace(dataClass)) throw new ArgumentException("Data class is required.", nameof(dataClass));
        ArgumentException.ThrowIfNullOrWhiteSpace(provider);
        ArgumentException.ThrowIfNullOrWhiteSpace(participantDigest);
        ArgumentNullException.ThrowIfNull(targets);
        SweepExpired();
        var previewId = Guid.NewGuid();
        entries[previewId] = new EgressPreparedEntry(previewId, caseId, sourceRevision, prepared, dataClass, provider, participantDigest, new Dictionary<string, Guid>(targets, StringComparer.Ordinal), timeProvider.GetUtcNow());
        return previewId;
    }

    /// <summary>
    /// 原子取得一次預備送出：核對案件／版本／載荷雜湊／對照表雜湊全數相符後**移除**該預覽（一次性），
    /// 回傳該 entry 供 Desktop 複用同一份 prepared 載荷並鑄 <see cref="EgressTicket"/>。
    /// 任一不符或已過期／已被取走，丟 <see cref="AiUnavailableException"/>（此時尚未呼叫 provider）。
    /// </summary>
    public EgressPreparedEntry Claim(string caseId, long sourceRevision, Guid previewId,
        string payloadSha256, string mappingSha256, string dataClass, string provider, string model, string participantDigest)
    {
        SweepExpired();
        if (!entries.TryRemove(previewId, out var entry))
            throw new AiUnavailableException("預覽不存在、已過期或已被使用；請重新預覽並確認。");
        if (!string.Equals(entry.CaseId, caseId, StringComparison.Ordinal))
            throw new AiUnavailableException("預覽與案件不符；請重新預覽並確認。");
        if (entry.SourceRevision != sourceRevision)
            throw new AiUnavailableException("預覽版本與目前案情版本不符；請重新預覽並確認。");
        if (entry.Prepared.Preview.PayloadSha256 != payloadSha256)
            throw new AiUnavailableException("確認內容與預覽載荷雜湊不符；請重新預覽並確認。");
        if (entry.Prepared.Context.MappingSha256 != mappingSha256)
            throw new AiUnavailableException("確認內容與假名對照表雜湊不符；請重新預覽並確認。");
        if (entry.DataClass != dataClass)
            throw new AiUnavailableException("確認類別與預覽類別不符；請重新預覽並確認。");
        if (entry.Provider != provider || entry.Prepared.Model != model || entry.ParticipantDigest != participantDigest)
            throw new AiUnavailableException("供應商、模型或參與者已變更；請重新預覽並確認。");
        return entry;
    }

    public void Cancel(string caseId, Guid previewId)
    {
        if (entries.TryGetValue(previewId, out var entry) && entry.CaseId == caseId)
            entries.TryRemove(previewId, out _);
    }

    private void SweepExpired()
    {
        DateTimeOffset now = timeProvider.GetUtcNow();
        foreach (var entry in entries.Values)
            if (now - entry.PreparedAt >= ttl)
                entries.TryRemove(entry.PreviewId, out _);
    }
}
