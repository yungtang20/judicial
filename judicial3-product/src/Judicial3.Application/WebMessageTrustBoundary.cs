using System.Text.Json;

namespace Judicial3.Application;

public enum WebMessageRejection
{
    None,
    TooLarge,
    Malformed,
    WrongVersion,
    BadRequestId,
    DuplicateRequest,
    UnknownCommand,
    UnexpectedFields,
    UnsafeFieldValue
}

public sealed record CommandContract(IReadOnlyList<string> RequiredKeys, IReadOnlyList<string> OptionalKeys)
{
    public bool Accepts(IReadOnlySet<string> keys) =>
        RequiredKeys.All(keys.Contains) && keys.All(key => RequiredKeys.Contains(key) || OptionalKeys.Contains(key));
}

public sealed class WebMessageRequest : IDisposable
{
    private readonly JsonDocument document;

    internal WebMessageRequest(JsonDocument document, Guid requestId, string action)
    {
        this.document = document;
        RequestId = requestId;
        Action = action;
    }

    public Guid RequestId { get; }
    public string Action { get; }
    public JsonElement Root => document.RootElement;
    public bool Has(string key) => Root.TryGetProperty(key, out _);
    public void Dispose() => document.Dispose();
}

public sealed record WebMessageInspection(WebMessageRejection Rejection, Guid RequestId, WebMessageRequest? Request);

/// <summary>
/// Desktop 命令通道的信任邊界（v8 §3.4）：來源文件、協定版本、請求 ID 去重、JSON 形狀與大小、
/// 命令白名單與精確欄位集合、路徑欄位不得為檔案路徑。所有拒絕都在派送命令之前發生。
/// </summary>
public static class WebMessageTrustBoundary
{
    public const string Origin = "https://judicial3-dev.local/";
    public const string ExpectedSource = Origin + "index.html";
    public const int ProtocolVersion = 1;
    public const int MaxJsonLength = 100_000;
    public const int MaxJsonDepth = 4;
    public const int MaxTrackedRequestIds = 10_000;
    public const int MaxFileNameLength = 200;

    private static readonly string[] BaseKeys = ["version", "requestId", "command"];

    private static readonly char[] UnsafeFileNameCharacters = ['/', '\\', ':', '*', '?', '"', '<', '>', '|', '\0'];

    private static readonly Dictionary<string, CommandContract> Contracts = new(StringComparer.Ordinal)
    {
        ["case.list"] = new(BaseKeys, []),
        ["case.create"] = new(BaseKeys, ["name"]),
        ["case.scan_files"] = new([.. BaseKeys, "caseId"], []),
        ["case.open_folder"] = new([.. BaseKeys, "caseId"], []),
        ["case.rename"] = new([.. BaseKeys, "caseId", "name"], []),
        ["case.name_history"] = new([.. BaseKeys, "caseId"], []),
        ["case.archive"] = new([.. BaseKeys, "caseId"], []),
        ["photo.scan"] = new([.. BaseKeys, "caseId"], []),
        ["photo.export"] = new([.. BaseKeys, "caseId"], []),
        ["source.list"] = new([.. BaseKeys, "caseId"], []),
        ["source.append"] = new([.. BaseKeys, "caseId", "revision", "text"], []),
        ["analysis.list"] = new([.. BaseKeys, "caseId"], []),
        ["analysis.add"] = new([.. BaseKeys, "caseId", "revision", "text"], []),
        ["analysis.review"] = new([.. BaseKeys, "caseId", "draftId", "approve"], []),
        ["participant.list"] = new([.. BaseKeys, "caseId"], []),
        ["participant.add"] = new([.. BaseKeys, "caseId", "name", "role", "aliases"], []),
        ["fact.list"] = new([.. BaseKeys, "caseId"], []),
        // fact.add 的 kind 為選填：未知時由儲存層沿用 Unknown，不讓命令層自選「已知事實」。
        ["fact.add"] = new([.. BaseKeys, "caseId", "text", "confidence", "sources"], ["kind"]),
        ["evidence.element.list"] = new([.. BaseKeys, "caseId"], []),
        ["evidence.event.list"] = new([.. BaseKeys, "caseId"], []),
        ["evidence.event.add"] = new([.. BaseKeys, "caseId", "evidenceId", "kind", "elementIds"], ["note"]),
        ["reporter.list"] = new([.. BaseKeys, "caseId"], []),
        ["reporter.add"] = new([.. BaseKeys, "caseId", "participantId", "offenseText", "source"], []),
        ["candidate.list"] = new([.. BaseKeys, "caseId"], []),
        ["candidate.decide"] = new([.. BaseKeys, "caseId", "candidateId", "decision", "decidedBy", "reason"], []),
        ["candidate.history"] = new([.. BaseKeys, "caseId"], []),
        ["issue.list"] = new([.. BaseKeys, "caseId"], []),
        ["issue.add"] = new([.. BaseKeys, "caseId", "kind", "text", "elementIds", "candidateOffenseIds", "sources"], ["runId"]),
        ["issue.status"] = new([.. BaseKeys, "caseId", "issueId", "status", "basis", "recordedBy"], []),
        ["issue.confirm"] = new([.. BaseKeys, "caseId", "issueId", "confirmedBy"], ["supersededBy"]),
        ["gap.list"] = new([.. BaseKeys, "caseId"], []),
        ["gap.add"] = new([.. BaseKeys, "caseId", "category", "text", "issueIds", "elementIds"], ["runId"]),
        ["gap.status"] = new([.. BaseKeys, "caseId", "gapId", "status", "basis", "recordedBy"], []),
        ["question.list"] = new([.. BaseKeys, "caseId"], []),
        ["question.add"] = new([.. BaseKeys, "caseId", "targetId", "text", "purpose", "sources"], ["createdById"]),
        ["question.add_opening"] = new([.. BaseKeys, "caseId", "targetId"], ["text", "purpose", "sources", "createdById"]),
        ["question.mark_asked"] = new([.. BaseKeys, "caseId", "questionId", "targetId"], []),
        ["question.review"] = new([.. BaseKeys, "caseId", "questionId", "approve"], []),
        ["answer.list"] = new([.. BaseKeys, "caseId"], []),
        ["answer.add"] = new([.. BaseKeys, "caseId", "questionId", "text", "targetId"], []),
        ["followup.list"] = new([.. BaseKeys, "caseId"], []),
        ["followup.start"] = new([.. BaseKeys, "caseId", "targetId", "runId"], ["maxFollowUpRounds", "maxQuestionsPerRound"]),
        ["followup.answer"] = new([.. BaseKeys, "caseId", "questionId", "text"], []),
        ["followup.review"] = new([.. BaseKeys, "caseId", "questionId", "action", "reviewer"], ["text"]),
        ["followup.end"] = new([.. BaseKeys, "caseId", "reviewer"], []),
        ["settings.get"] = new([.. BaseKeys, "key"], []),
        ["case.field.get"] = new([.. BaseKeys, "caseId", "field"], []),
        ["case.field.set"] = new([.. BaseKeys, "caseId", "field", "value"], []),
        ["settings.list"] = new(BaseKeys, []),
        ["settings.set"] = new([.. BaseKeys, "key", "value"], []),
        ["brief.list"] = new([.. BaseKeys, "caseId"], []),
        ["brief.add"] = new([.. BaseKeys, "caseId", "slot", "revision", "sections"], []),
        ["brief.review"] = new([.. BaseKeys, "caseId", "briefId", "approve"], []),
        ["document.list"] = new([.. BaseKeys, "caseId"], []),
        ["backup.create"] = new(BaseKeys, []),
        ["backup.list"] = new(BaseKeys, []),
        ["backup.restore"] = new([.. BaseKeys, "backupFile"], []),
        ["backup.restore_from_file"] = new(BaseKeys, []),
        ["document.register_transfer"] = new([.. BaseKeys, "caseId", "fileName"], []),
        ["ai.get_settings"] = new(BaseKeys, []),
        ["ai.save_settings"] = new([.. BaseKeys, "name", "provider", "model", "baseUrl", "apiKey", "isDefault"], []),
        ["ai.clear_key"] = new(BaseKeys, []),
        ["ai.delete_config"] = new([.. BaseKeys, "name"], []),
        ["ai.set_default"] = new([.. BaseKeys, "name"], []),
        ["ai.prepare_connection"] = new(BaseKeys, []),
        ["ai.test_connection"] = new([.. BaseKeys, "caseId", "revision", "previewId", "payloadSha256", "mappingSha256", "dataClass", "confirmed"], []),
        // SEC-DEC-20261114-01：AI 出站採「預覽＋逐次確認」兩步（一次性票據），取代一鍵直送。
        ["ai.prepare"] = new([.. BaseKeys, "caseId", "revision", "kind"], []),
        ["ai.send"] = new([.. BaseKeys, "caseId", "revision", "previewId", "payloadSha256", "mappingSha256", "dataClass", "confirmed"], []),
        ["ai.cancel"] = new([.. BaseKeys, "caseId", "previewId"], []),
        ["analysis.runs"] = new([.. BaseKeys, "caseId"], []),
        ["research.run"] = new([.. BaseKeys, "caseId", "revision", "targetId"], []),
        // GAP-030：程序檢查／警權篩檢唯讀研究命令；不落庫、不外傳，輸入形狀由引擎在派送後 fail closed 驗證。
        ["procedure.review"] = new(BaseKeys, ["state"]),
        ["police-powers.review"] = new([.. BaseKeys], ["checks", "published_version"]),
    };

    private static readonly Dictionary<string, string[]> PathFields = new(StringComparer.Ordinal)
    {
        ["document.register_transfer"] = ["fileName"],
        // 備份還原只接受檔名（解析到 backups/ 內的產品備份）；外部檔案一律由桌面程式的檔案對話框選擇。
        ["backup.restore"] = ["backupFile"],
    };

    public static IReadOnlyDictionary<string, CommandContract> CommandContracts => Contracts;

    public static bool IsExpectedSource(string? source) => string.Equals(source, ExpectedSource, StringComparison.Ordinal);

    public static bool IsPlainFileName(string? value) =>
        !string.IsNullOrWhiteSpace(value) &&
        value.Length <= MaxFileNameLength &&
        value is not ("." or "..") &&
        value.IndexOfAny(UnsafeFileNameCharacters) < 0 &&
        !value.Any(char.IsControl) &&
        Path.GetFileName(value) == value;

    public static WebMessageInspection Inspect(string? json, ISet<Guid> seenRequestIds)
    {
        ArgumentNullException.ThrowIfNull(seenRequestIds);
        if (string.IsNullOrEmpty(json))
            return new WebMessageInspection(WebMessageRejection.Malformed, Guid.Empty, null);
        if (json.Length > MaxJsonLength)
            return new WebMessageInspection(WebMessageRejection.TooLarge, Guid.Empty, null);
        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = MaxJsonDepth });
        }
        catch (JsonException)
        {
            return new WebMessageInspection(WebMessageRejection.Malformed, Guid.Empty, null);
        }

        WebMessageInspection Reject(WebMessageRejection rejection, Guid requestId)
        {
            document.Dispose();
            return new WebMessageInspection(rejection, requestId, null);
        }

        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return Reject(WebMessageRejection.Malformed, Guid.Empty);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
            if (!keys.Add(property.Name)) return Reject(WebMessageRejection.Malformed, Guid.Empty);
        if (!root.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number ||
            !version.TryGetInt32(out int number) || number != ProtocolVersion)
            return Reject(WebMessageRejection.WrongVersion, Guid.Empty);
        if (!root.TryGetProperty("requestId", out var candidate) || candidate.ValueKind != JsonValueKind.String ||
            !Guid.TryParse(candidate.GetString(), out Guid requestId) || requestId == Guid.Empty)
            return Reject(WebMessageRejection.BadRequestId, Guid.Empty);
        if (seenRequestIds.Contains(requestId))
            return Reject(WebMessageRejection.DuplicateRequest, requestId);
        // 有界防重放視窗：達上限時淘汰任一舊 id 再登記新 id。舊行為（滿載直接拒絕所有新請求）
        // 會使長工作階段在累積 10,000 則訊息後通道永久失效（I-11 活性缺陷）；淘汰以列舉順序任一筆取代。
        if (seenRequestIds.Count >= MaxTrackedRequestIds)
            seenRequestIds.Remove(seenRequestIds.First());
        seenRequestIds.Add(requestId);
        if (!root.TryGetProperty("command", out var command) || command.ValueKind != JsonValueKind.String ||
            command.GetString() is not { } action || !Contracts.TryGetValue(action, out var contract))
            return Reject(WebMessageRejection.UnknownCommand, requestId);
        if (!contract.Accepts(keys)) return Reject(WebMessageRejection.UnexpectedFields, requestId);
        if (PathFields.TryGetValue(action, out var pathFields))
        {
            foreach (string field in pathFields)
            {
                if (!root.TryGetProperty(field, out var value) || value.ValueKind != JsonValueKind.String || !IsPlainFileName(value.GetString()))
                    return Reject(WebMessageRejection.UnsafeFieldValue, requestId);
            }
        }
        return new WebMessageInspection(WebMessageRejection.None, requestId, new WebMessageRequest(document, requestId, action));
    }
}
