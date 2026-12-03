namespace Judicial3.Ai;

public sealed record PreparedQuestionPrompt(string Text, IReadOnlyDictionary<string, Guid> Targets);

/// <summary>
/// A catalog-derived element or evidence gap to cover. It is a coverage hint only and must not
/// be rendered as an established fact.
/// </summary>
public sealed record QuestionFocus(
    string TargetId,
    string ElementId,
    string ElementName,
    string FactToVerify,
    string? GapId = null);

public static class QuestionPrompt
{
    private const int MaxFocusFieldLength = 200;

    public static PreparedQuestionPrompt Prepare(PrivacyGateway privacy, IReadOnlyList<ParticipantHint> participants) =>
        Prepare(privacy, participants, []);

    public static PreparedQuestionPrompt Prepare(
        PrivacyGateway privacy,
        IReadOnlyList<ParticipantHint> participants,
        IReadOnlyList<QuestionFocus> focuses)
    {
        ArgumentNullException.ThrowIfNull(privacy);
        ArgumentNullException.ThrowIfNull(participants);
        ArgumentNullException.ThrowIfNull(focuses);
        var targets = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var lines = new List<string>(participants.Count);
        foreach (ParticipantHint participant in participants)
        {
            string token = Guid.NewGuid().ToString("D");
            targets.Add(token, participant.ParticipantId);
            lines.Add($"- id: {token}, 身分: {participant.Role}, 假名: {privacy.PseudonymizeParticipant(participant.Name, participant.ParticipantId)}");
        }
        string roleLines = string.Join("\n", lines);
        string focusLines = RenderFocuses(participants, targets, focuses);
        string focusSection = focusLines.Length == 0
            ? ""
            : $"""
               本案應涵蓋的要件與待查缺口（僅作覆蓋清單，不得視為已證實事實，也不得改寫成問句前提）：
               {focusLines}
               """;
        string text = $$$$"""
            你是協助台灣司法警察的詢問問句草稿助手。輸入是已假名化的案件來源文字（人名已替換為 [P-XXX] 記號）。
            本案參與者清單（id 與身分）：
            {{{{roleLines}}}}
            {{{{focusSection}}}}
            為上述【每一位】參與者，依其身分產生 2 至 4 題中立問句草稿：
            - 被害人（Victim）：釐清經歷、資訊來源、行為與損害；不得誘導指認特定人。
            - 涉嫌人（Suspect）：中立查證行程與解釋，不預設犯罪成立，保留反向可能。
            - 證人（Witness）：區分親眼看見、聽到與推測；查證在場與時序。
            - 其他（Other）：僅限事實與證據調查方向，不得生成對特定人之嫌疑問句。
            只根據輸入文字設計問句，不得引入輸入以外的事實、不得捏造案情。
            回覆 JSON：{"requiresHumanReview":true,"questions":[{"targetId":"參與者 id","text":"問句本文","purpose":"釐清事實|矛盾|反證|證據取得 之一","basisQuotes":["必須是輸入文字的逐字片段"]}]}
            basisQuotes 必須逐字複製輸入文字的連續片段（保留括號、標點、引號原樣），不得改寫；每題 1 至 3 個。全部問句合計最多 12 題。
            問句不得含未經證實的前提、暗示或誘導語句；不得在無涉嫌人身分時產生嫌疑問句。
            """;
        return new PreparedQuestionPrompt(text, targets);
    }

    private static string RenderFocuses(
        IReadOnlyList<ParticipantHint> participants,
        IReadOnlyDictionary<string, Guid> targets,
        IReadOnlyList<QuestionFocus> focuses)
    {
        if (focuses.Count == 0)
            return "";
        var lines = new List<string>(focuses.Count);
        foreach (QuestionFocus focus in focuses)
        {
            if (!participants.Any(participant => participant.ParticipantId == Guid.Parse(focus.TargetId)))
                throw new ArgumentException("Question focus must reference a listed participant.", nameof(focuses));
            foreach (string value in new[] { focus.ElementId, focus.ElementName, focus.FactToVerify, focus.GapId ?? "" })
                ValidateField(value);
            string token = targets.Single(pair => pair.Value == Guid.Parse(focus.TargetId)).Key;
            string gap = string.IsNullOrEmpty(focus.GapId) ? "" : $", 缺口: {focus.GapId}";
            lines.Add($"- id: {token}, 要件: {focus.ElementId}（{focus.ElementName}）, 待查: {focus.FactToVerify}{gap}");
        }
        return string.Join("\n", lines);
    }

    private static void ValidateField(string value)
    {
        if (value.Length > MaxFocusFieldLength || value.Any(char.IsControl))
            throw new ArgumentException("Question focus fields must be short single-line text.");
    }
}
