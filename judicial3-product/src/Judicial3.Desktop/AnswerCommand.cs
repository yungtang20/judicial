using System.Text.Json;
using Judicial3.Application;
using Judicial3.Domain;

namespace Judicial3.Desktop;

/// <summary>
/// answer.add 命令的單一入口：Desktop IPC 派送與 UI 路徑端到端測試共用同一段程式。
///
/// 契約（app.js -> Desktop -> Application -> Storage）：
/// <list type="bullet">
/// <item><c>caseId</c>：案件。</item>
/// <item><c>questionId</c>：被回答的問句。</item>
/// <item><c>text</c>：實際回答內容，非空白且不超過 <see cref="MaxTextLength"/>。</item>
/// <item><c>targetId</c>：本次回答的受詢人（即儲存層的 respondentId）。與問句自身的
/// target（問句對象）是不同概念；未帶時為 null，交由儲存層決定是否可接受。</item>
/// </list>
///
/// 歷史缺陷：Program.AddAnswer 曾完全忽略 targetId，導致 respondentId 永遠為 null、
/// 跨角色防線失效。把解析集中在這裡，讓測試能直接證明「UI 送出的 targetId 會落庫」。
/// </summary>
public static class AnswerCommand
{
    public const int MaxTextLength = 50_000;

    public static AnswerRecord Record(CaseApplication cases, JsonElement root)
    {
        ArgumentNullException.ThrowIfNull(cases);

        string content = ReadAnswerText(root, out Guid questionId);
        ParticipantId? respondentId = ReadRespondentId(root);
        return cases.RecordAnswer(ReadCaseId(root), new QuestionId(questionId), content, DateTimeOffset.Now, respondentId);
    }

    public static CaseId ReadCaseId(JsonElement root)
    {
        var element = root.GetProperty("caseId");
        if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var id) || id == Guid.Empty)
            throw new ArgumentException("caseId must be a non-empty GUID.", nameof(root));
        return new CaseId(id);
    }

    public static string ReadAnswerText(JsonElement root, out Guid questionId)
    {
        var question = root.GetProperty("questionId");
        if (question.ValueKind != JsonValueKind.String || !Guid.TryParse(question.GetString(), out questionId) || questionId == Guid.Empty)
            throw new ArgumentException("questionId must be a non-empty GUID.", nameof(root));

        var text = root.GetProperty("text");
        if (text.ValueKind != JsonValueKind.String)
            throw new ArgumentException("text must be a string.", nameof(root));

        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > MaxTextLength)
            throw new ArgumentException("text must be non-empty and at most 50000 characters.", nameof(root));
        return content;
    }

    /// <summary>解析可選的 participant ID 欄位（例如 question.add 的 createdById）。缺欄位或空白為 null；格式錯誤則拒絕。</summary>
    public static ParticipantId? ReadOptionalParticipantId(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var element)) return null;
        if (element.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (element.ValueKind != JsonValueKind.String)
            throw new ArgumentException(name + " must be a GUID string when supplied.", nameof(root));
        string? raw = element.GetString();
        if (string.IsNullOrWhiteSpace(raw)) return null;
        if (!Guid.TryParse(raw, out var parsed) || parsed == Guid.Empty)
            throw new ArgumentException(name + " must be a non-empty GUID when supplied.", nameof(root));
        return new ParticipantId(parsed);
    }

    /// <summary>解析可選的 targetId。缺欄位或空白視為 null；格式錯誤則拒絕（不默默忽略）。</summary>
    public static ParticipantId? ReadRespondentId(JsonElement root)
    {
        if (!root.TryGetProperty("targetId", out var target)) return null;
        if (target.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined) return null;
        if (target.ValueKind != JsonValueKind.String)
            throw new ArgumentException("targetId must be a GUID string when supplied.", nameof(root));
        string? raw = target.GetString();
        if (string.IsNullOrWhiteSpace(raw) || !Guid.TryParse(raw, out var parsed) || parsed == Guid.Empty)
            throw new ArgumentException("targetId must be a non-empty GUID when supplied.", nameof(root));
        return new ParticipantId(parsed);
    }
}
