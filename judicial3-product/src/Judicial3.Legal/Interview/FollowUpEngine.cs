using System.Security.Cryptography;
using System.Text;

namespace Judicial3.Legal.Interview;

public static class FollowUpAnswerClassifier
{
    private static readonly string[] UncertainTerms = ["不知道", "不清楚", "不確定", "不記得", "沒說"];
    private static readonly string[] DenialTerms = ["沒有", "不是", "未", "否認", "不會"];

    public static FollowUpAnswerClass Classify(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return FollowUpAnswerClass.Empty;
        bool hasVisibleContent = false;
        foreach (char character in text.AsSpan())
        {
            if (!char.IsWhiteSpace(character) && character is not ('\u200b' or '\u200c' or '\u200d' or '\ufeff'))
            {
                hasVisibleContent = true;
                break;
            }
        }
        if (!hasVisibleContent) return FollowUpAnswerClass.Empty;
        if (RightsGuard.PossibleRightsExercise(text)) return FollowUpAnswerClass.RightsExercise;
        foreach (string term in UncertainTerms)
        {
            if (ContainsTerm(text, term)) return FollowUpAnswerClass.Uncertain;
        }
        foreach (string term in DenialTerms)
        {
            if (ContainsTerm(text, term)) return FollowUpAnswerClass.Denial;
        }
        return FollowUpAnswerClass.ClearStatement;
    }

    private static bool ContainsTerm(string text, string term)
    {
        ReadOnlySpan<char> input = text.AsSpan();
        for (int start = 0; start < input.Length; start++)
        {
            if (input[start] != term[0]) continue;
            int matched = 1;
            for (int index = start + 1; index < input.Length && matched < term.Length; index++)
            {
                char character = input[index];
                if (char.IsWhiteSpace(character) || character is '\u200b' or '\u200c' or '\u200d' or '\ufeff')
                    continue;
                if (character != term[matched]) break;
                matched++;
            }
            if (matched == term.Length) return true;
        }
        return false;
    }
}

public static class FollowUpEngine
{
    public static FollowUpDecision Decide(
        FollowUpState state,
        FollowUpAnswer answer,
        IReadOnlyList<FollowUpElementState> elements)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsEnded)
            throw new FollowUpContractException("SESSION_ENDED", "追問工作階段已結束，不得再處理回答。");
        if (answer is null)
            throw new FollowUpContractException("INVALID_ANSWER", "缺少回答。");
        if (elements is null)
            throw new FollowUpContractException("INVALID_ELEMENTS", "缺少要件清單。");

        FollowUpOccurrence occurrence = state.FindOccurrence(answer.QuestionId)
            ?? throw new FollowUpContractException("TARGET_QUESTION_NOT_FOUND", "回答所指問句不在追問歷史中。");
        if (occurrence.Disposition is not (FollowUpDisposition.Accepted or FollowUpDisposition.Modified))
            throw new FollowUpContractException("QUESTION_NOT_ACCEPTED", "問句尚未經人工接受或修改，不得回答。");
        if (state.HasAnswered(answer.QuestionId))
            throw new FollowUpContractException("QUESTION_ALREADY_ANSWERED", "同一問句不得重複回答。");
        if (answer.TargetId == Guid.Empty || occurrence.TargetId != answer.TargetId)
            throw new FollowUpContractException("TARGET_MISMATCH", "回答對象與問句對象不一致。");
        if (!string.Equals(occurrence.ElementKey, answer.ElementKey, StringComparison.OrdinalIgnoreCase))
            throw new FollowUpContractException("ELEMENT_MISMATCH", "回答要件與問句要件不一致。");

        IReadOnlyList<FollowUpElementState> validated = ValidateElements(elements);
        FollowUpElementState focus = validated.FirstOrDefault(e =>
            string.Equals(e.ElementKey, answer.ElementKey, StringComparison.OrdinalIgnoreCase))
            ?? throw new FollowUpContractException("ELEMENT_NOT_FOUND", "回答所指要件不在目前要件清單中。");

        FollowUpAnswerClass answerClass = FollowUpAnswerClassifier.Classify(answer.AnswerText);
        var answerEvent = new FollowUpEvent(
            FollowUpEventKind.AnswerRecorded,
            occurrence.FollowUpRound,
            answer.QuestionId,
            Array.Empty<Guid>(),
            $"回答分類為 {answerClass}；僅保留為未驗證陳述，不作成事實。",
            answer.RecordedAt);

        if (answerClass == FollowUpAnswerClass.RightsExercise)
        {
            return Stop(
                state, answer, answerClass, answerEvent, FollowUpStopReason.RightsExercised,
                "回答出現可能行使權利之表達；停止追問並交人工確認，不視為不利證據。",
                rightsExercised: true);
        }
        if (answerClass == FollowUpAnswerClass.Empty)
        {
            return Stop(
                state, answer, answerClass, answerEvent, FollowUpStopReason.EmptyAnswer,
                "回答為空；停止自動追問並交人工確認。");
        }

        List<FollowUpElementState> open = validated
            .Where(e => e.Status is FollowUpElementStatus.Unknown or FollowUpElementStatus.Disputed)
            .OrderBy(e => e.Priority)
            .ThenBy(e => e.ElementKey, StringComparer.Ordinal)
            .ToList();
        if (open.Count == 0)
        {
            return Stop(
                state, answer, answerClass, answerEvent, FollowUpStopReason.NoOpenElements,
                "所有要件均已非待查狀態；停止追問。");
        }

        int nextRound = state.FollowUpRound + 1;
        if (nextRound > state.Policy.MaxFollowUpRounds)
        {
            return Stop(
                state, answer, answerClass, answerEvent, FollowUpStopReason.RoundLimitReached,
                $"已達追問輪次上限 {state.Policy.MaxFollowUpRounds}；停止追問。");
        }

        var candidates = new List<(FollowUpElementState Element, FollowUpIntent Intent)>();
        if (focus.Status is FollowUpElementStatus.Unknown or FollowUpElementStatus.Disputed)
        {
            if (answerClass == FollowUpAnswerClass.Uncertain)
                candidates.Add((focus, FollowUpIntent.Clarify));
            else if (answerClass == FollowUpAnswerClass.Denial)
                candidates.Add((focus, FollowUpIntent.Corroborate));
        }
        foreach (FollowUpElementState element in open)
        {
            if (string.Equals(element.ElementKey, focus.ElementKey, StringComparison.OrdinalIgnoreCase))
                continue;
            candidates.Add((element, FollowUpIntent.FillGap));
        }

        var selected = new List<(FollowUpElementState Element, FollowUpIntent Intent)>();
        foreach (var candidate in candidates)
        {
            if (selected.Count >= state.Policy.MaxQuestionsPerRound) break;
            string key = OccurrenceKey(candidate.Element.ElementKey, candidate.Element.EvidenceGap, candidate.Intent);
            if (state.Occurrences.Any(o => OccurrenceKey(o.ElementKey, o.EvidenceGap, o.Intent) == key))
                continue;
            if (selected.Any(s => OccurrenceKey(s.Element.ElementKey, s.Element.EvidenceGap, s.Intent) == key))
                continue;
            selected.Add(candidate);
        }
        if (selected.Count == 0)
        {
            return Stop(
                state, answer, answerClass, answerEvent, FollowUpStopReason.DuplicateQuestion,
                "所有可用追問均已提出（要件、缺口與意圖重複）；停止追問以避免循環。");
        }

        var drafts = selected
            .Select(candidate => BuildDraft(
                state,
                answer.TargetId,
                answer.QuestionId,
                candidate.Element,
                candidate.Intent,
                nextRound,
                answerClass,
                ReasonFor(candidate.Element, candidate.Intent, answerClass)))
            .ToList();
        var occurrences = drafts
            .Select(draft => new FollowUpOccurrence(
                draft.QuestionId,
                draft.TargetId,
                draft.FollowUpRound,
                draft.ElementKey,
                draft.EvidenceGap,
                draft.Text,
                ComputeQuestionHash(draft.Text),
                draft.Disposition,
                draft.Intent,
                draft.LegalBasis))
            .ToList();
        var decisionEvent = new FollowUpEvent(
            FollowUpEventKind.QuestionsProposed,
            nextRound,
            null,
            drafts.Select(d => d.QuestionId).ToArray(),
            $"產生第 {nextRound} 輪追問草稿 {drafts.Count} 題；全部待人工審查。",
            answer.RecordedAt);
        FollowUpState nextState = state.RecordDecision(nextRound, false, occurrences, answerEvent, decisionEvent);
        string reason =
            $"依 {answerClass} 回答與要件缺口產生第 {nextRound} 輪追問草稿；回答仍為未驗證陳述，須人工審查。";
        return new FollowUpDecision(
            FollowUpAction.AskFollowUp,
            FollowUpStopReason.None,
            reason,
            answerClass,
            FollowUpContract.AnswerStatusUnverified,
            answer.QuestionId,
            nextRound,
            drafts.AsReadOnly(),
            nextState);
    }

    /// <summary>沒有回答可依據時，依要件缺口產生第 1 輪追問草稿；草稿仍全部待人工審查。</summary>
    public static FollowUpDecision Propose(
        FollowUpState state,
        Guid targetId,
        IReadOnlyList<FollowUpElementState> elements,
        DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsEnded)
            throw new FollowUpContractException("SESSION_ENDED", "追問工作階段已結束，不得再產生追問。");
        if (targetId == Guid.Empty)
            throw new FollowUpContractException("INVALID_TARGET", "缺少詢問對象。");
        if (elements is null)
            throw new FollowUpContractException("INVALID_ELEMENTS", "缺少要件清單。");

        IReadOnlyList<FollowUpElementState> validated = ValidateElements(elements);
        List<FollowUpElementState> open = validated
            .Where(e => e.Status is FollowUpElementStatus.Unknown or FollowUpElementStatus.Disputed)
            .OrderBy(e => e.Priority)
            .ThenBy(e => e.ElementKey, StringComparer.Ordinal)
            .ToList();
        if (open.Count == 0)
        {
            return StopProposal(
                state, recordedAt, FollowUpStopReason.NoOpenElements,
                "所有要件均已非待查狀態；不產生追問。");
        }

        int nextRound = state.FollowUpRound + 1;
        if (nextRound > state.Policy.MaxFollowUpRounds)
        {
            return StopProposal(
                state, recordedAt, FollowUpStopReason.RoundLimitReached,
                $"已達追問輪次上限 {state.Policy.MaxFollowUpRounds}；停止追問。");
        }

        var selected = new List<FollowUpElementState>();
        foreach (FollowUpElementState element in open)
        {
            if (selected.Count >= state.Policy.MaxQuestionsPerRound) break;
            string key = OccurrenceKey(element.ElementKey, element.EvidenceGap, FollowUpIntent.FillGap);
            if (state.Occurrences.Any(o => OccurrenceKey(o.ElementKey, o.EvidenceGap, o.Intent) == key))
                continue;
            selected.Add(element);
        }
        if (selected.Count == 0)
        {
            return StopProposal(
                state, recordedAt, FollowUpStopReason.DuplicateQuestion,
                "所有可用追問均已提出（要件、缺口與意圖重複）；停止追問以避免循環。");
        }

        var drafts = selected
            .Select(element => BuildDraft(
                state,
                targetId,
                Guid.Empty,
                element,
                FollowUpIntent.FillGap,
                nextRound,
                FollowUpAnswerClass.None,
                $"要件「{element.ElementName}」狀態為 {element.Status}，缺口為「{element.EvidenceGap}」；" +
                "尚未取得回答，先依缺口產生追問草稿，待人工審查。"))
            .ToList();
        var occurrences = drafts
            .Select(draft => new FollowUpOccurrence(
                draft.QuestionId,
                draft.TargetId,
                draft.FollowUpRound,
                draft.ElementKey,
                draft.EvidenceGap,
                draft.Text,
                ComputeQuestionHash(draft.Text),
                draft.Disposition,
                draft.Intent,
                draft.LegalBasis))
            .ToList();
        var proposedEvent = new FollowUpEvent(
            FollowUpEventKind.QuestionsProposed,
            nextRound,
            null,
            drafts.Select(d => d.QuestionId).ToArray(),
            $"產生第 {nextRound} 輪追問草稿 {drafts.Count} 題；由要件缺口產生，尚未經回答；全部待人工審查。",
            recordedAt);
        FollowUpState nextState = state.RecordProposal(nextRound, occurrences, proposedEvent);
        return new FollowUpDecision(
            FollowUpAction.AskFollowUp,
            FollowUpStopReason.None,
            $"依要件缺口產生第 {nextRound} 輪追問草稿；尚未取得回答，須人工審查。",
            FollowUpAnswerClass.None,
            FollowUpContract.AnswerStatusNotRecorded,
            Guid.Empty,
            nextRound,
            drafts.AsReadOnly(),
            nextState);
    }

    private static FollowUpDecision StopProposal(
        FollowUpState state,
        DateTimeOffset recordedAt,
        FollowUpStopReason stopReason,
        string detail)
    {
        var stopEvent = new FollowUpEvent(
            FollowUpEventKind.FollowUpStopped,
            state.FollowUpRound,
            null,
            Array.Empty<Guid>(),
            detail,
            recordedAt);
        FollowUpState nextState = state.RecordProposal(state.FollowUpRound, Array.Empty<FollowUpOccurrence>(), stopEvent);
        return new FollowUpDecision(
            FollowUpAction.Stop,
            stopReason,
            detail,
            FollowUpAnswerClass.None,
            FollowUpContract.AnswerStatusNotRecorded,
            Guid.Empty,
            0,
            Array.Empty<FollowUpQuestionDraft>(),
            nextState);
    }

    internal static void ValidatePriorQuestion(FollowUpQuestionRef? question)
    {
        if (question is null)
            throw new FollowUpContractException("INVALID_PRIOR_QUESTION", "既有問句不得為 null。");
        if (question.QuestionId == Guid.Empty)
            throw new FollowUpContractException("INVALID_QUESTION_ID", "既有問句 ID 不得為空。");
        if (question.TargetId == Guid.Empty)
            throw new FollowUpContractException("INVALID_PRIOR_QUESTION", "既有問句對象不得為空。");
        if (string.IsNullOrWhiteSpace(question.ElementKey) ||
            string.IsNullOrWhiteSpace(question.EvidenceGap) ||
            string.IsNullOrWhiteSpace(question.Text))
            throw new FollowUpContractException("INVALID_PRIOR_QUESTION", "既有問句的要件、缺口與文字不得為空。");
    }

    public static string ComputeQuestionHash(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(NormalizeForComparison(text)));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static FollowUpDecision Stop(
        FollowUpState state,
        FollowUpAnswer answer,
        FollowUpAnswerClass answerClass,
        FollowUpEvent answerEvent,
        FollowUpStopReason stopReason,
        string detail,
        bool rightsExercised = false)
    {
        var stopEvent = new FollowUpEvent(
            FollowUpEventKind.FollowUpStopped,
            state.FollowUpRound,
            answer.QuestionId,
            Array.Empty<Guid>(),
            detail,
            answer.RecordedAt);
        FollowUpState nextState = state.RecordDecision(
            state.FollowUpRound, rightsExercised, Array.Empty<FollowUpOccurrence>(), answerEvent, stopEvent);
        return new FollowUpDecision(
            FollowUpAction.Stop,
            stopReason,
            detail,
            answerClass,
            FollowUpContract.AnswerStatusUnverified,
            answer.QuestionId,
            0,
            Array.Empty<FollowUpQuestionDraft>(),
            nextState);
    }

    private static FollowUpQuestionDraft BuildDraft(
        FollowUpState state,
        Guid targetId,
        Guid sourceQuestionId,
        FollowUpElementState element,
        FollowUpIntent intent,
        int followUpRound,
        FollowUpAnswerClass triggerAnswerClass,
        string reason)
    {
        string basisStatus = string.IsNullOrWhiteSpace(element.LegalBasis)
            ? FollowUpContract.BasisNotProvided
            : FollowUpContract.BasisProvided;
        return new FollowUpQuestionDraft(
            CreateQuestionId(state, sourceQuestionId, targetId, element, intent, followUpRound),
            targetId,
            followUpRound,
            element.ElementKey,
            element.ElementName,
            element.LegalBasis,
            basisStatus,
            element.EvidenceGap,
            PurposeFor(element, intent),
            TextFor(element, intent),
            reason,
            intent,
            triggerAnswerClass,
            sourceQuestionId,
            FollowUpDisposition.PendingReview,
            RequiresHumanReview: true,
            FieldUsePermitted: false,
            LegalConclusion: FollowUpContract.LegalConclusionWithheld,
            Status: FollowUpContract.ResearchDraftStatus);
    }

    private static string PurposeFor(FollowUpElementState element, FollowUpIntent intent) => intent switch
    {
        FollowUpIntent.Clarify => "釐清回答中不確定部分，避免將陳述當成已證實事實",
        FollowUpIntent.Corroborate => "查證可核對的紀錄或在場人員，不預設回答真偽",
        _ => $"釐清「{element.ElementName}」之待查事實與證據缺口",
    };

    private static string TextFor(FollowUpElementState element, FollowUpIntent intent)
    {
        return intent switch
        {
            FollowUpIntent.Clarify =>
                $"就「{element.ElementName}」目前尚待查明的事項（{element.EvidenceGap}），" +
                "請區分您親身見聞與推測，說明能確認的部分。",
            FollowUpIntent.Corroborate =>
                $"就「{element.ElementName}」目前尚待查明的事項（{element.EvidenceGap}），" +
                "請說明有無可供核對的紀錄或其他在場人員。",
            _ when element.Status == FollowUpElementStatus.Disputed =>
                $"就「{element.ElementName}」目前出現不同說法（{element.EvidenceGap}），" +
                "請依親身見聞說明您能確認的部分。",
            _ =>
                $"就「{element.ElementName}」目前尚待查明的事項（{element.EvidenceGap}），" +
                "請依親身見聞說明。",
        };
    }

    private static string ReasonFor(
        FollowUpElementState element,
        FollowUpIntent intent,
        FollowUpAnswerClass answerClass) =>
        $"回答分類為 {answerClass}；要件「{element.ElementName}」狀態為 {element.Status}，" +
        $"缺口為「{element.EvidenceGap}」；以 {intent} 意圖產生追問草稿，尚未經人工審查。";

    private static IReadOnlyList<FollowUpElementState> ValidateElements(
        IReadOnlyList<FollowUpElementState> elements)
    {
        var validated = new List<FollowUpElementState>(elements.Count);
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (FollowUpElementState? element in elements)
        {
            if (element is null)
                throw new FollowUpContractException("INVALID_ELEMENT", "要件不得為 null。");
            if (string.IsNullOrWhiteSpace(element.ElementKey) ||
                string.IsNullOrWhiteSpace(element.ElementName) ||
                string.IsNullOrWhiteSpace(element.EvidenceGap))
                throw new FollowUpContractException("INVALID_ELEMENT", "要件的鍵、名稱與證據缺口不得為空。");
            if (!Enum.IsDefined(typeof(FollowUpElementStatus), element.Status))
                throw new FollowUpContractException("INVALID_ELEMENT", "要件狀態不在允許範圍。");
            if (!keys.Add(element.ElementKey))
                throw new FollowUpContractException("DUPLICATE_ELEMENT", $"要件鍵重複：{element.ElementKey}。");
            validated.Add(element);
        }
        return validated.AsReadOnly();
    }

    private static string OccurrenceKey(string elementKey, string evidenceGap, FollowUpIntent intent) =>
        NormalizeForComparison(elementKey) + "\u001f" +
        NormalizeForComparison(evidenceGap) + "\u001f" +
        intent.ToString();

    private static Guid CreateQuestionId(
        FollowUpState state,
        Guid sourceQuestionId,
        Guid targetId,
        FollowUpElementState element,
        FollowUpIntent intent,
        int followUpRound)
    {
        string seed = string.Join(
            '\u001f',
            state.FollowUpRound.ToString(),
            followUpRound.ToString(),
            sourceQuestionId == Guid.Empty ? "PROPOSE" : "ANSWER",
            sourceQuestionId.ToString("D"),
            targetId.ToString("D"),
            element.ElementKey,
            element.EvidenceGap,
            intent.ToString());
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        Guid id = new(hash.AsSpan(0, 16));
        return id == Guid.Empty ? new Guid(hash.AsSpan(16, 16)) : id;
    }

    private static string NormalizeForComparison(string value)
    {
        string formKc = value.Normalize(NormalizationForm.FormKC).Trim();
        var builder = new StringBuilder(formKc.Length);
        bool pendingSpace = false;
        foreach (char character in formKc)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }
            if (pendingSpace)
            {
                builder.Append(' ');
                pendingSpace = false;
            }
            builder.Append(char.ToLowerInvariant(character));
        }
        return builder.ToString();
    }
}

public static class FollowUpReview
{
    public static FollowUpState Accept(
        FollowUpState state,
        Guid questionId,
        string reviewer,
        DateTimeOffset recordedAt)
    {
        FollowUpOccurrence occurrence = RequirePending(state, questionId, reviewer);
        var reviewEvent = new FollowUpEvent(
            FollowUpEventKind.HumanReviewRecorded,
            occurrence.FollowUpRound,
            questionId,
            Array.Empty<Guid>(),
            $"已接受追問草稿；審查者：{reviewer.Trim()}。",
            recordedAt);
        return state.UpdateOccurrence(questionId, FollowUpDisposition.Accepted, null, reviewEvent);
    }

    public static FollowUpState Modify(
        FollowUpState state,
        Guid questionId,
        string newText,
        string reviewer,
        DateTimeOffset recordedAt)
    {
        FollowUpOccurrence occurrence = RequirePending(state, questionId, reviewer);
        if (string.IsNullOrWhiteSpace(newText))
            throw new FollowUpContractException("INVALID_QUESTION_TEXT", "修改後的追問文字不得為空。");
        string newHash = FollowUpEngine.ComputeQuestionHash(newText);
        if (state.Occurrences.Any(o => o.QuestionId != questionId && o.QuestionHash == newHash))
            throw new FollowUpContractException("DUPLICATE_QUESTION_TEXT", "修改後的追問文字與既有問句重複。");
        var reviewEvent = new FollowUpEvent(
            FollowUpEventKind.HumanReviewRecorded,
            occurrence.FollowUpRound,
            questionId,
            Array.Empty<Guid>(),
            $"已修改追問文字；審查者：{reviewer.Trim()}。",
            recordedAt);
        return state.UpdateOccurrence(questionId, FollowUpDisposition.Modified, newText.Trim(), reviewEvent);
    }

    public static FollowUpState Reject(
        FollowUpState state,
        Guid questionId,
        string reviewer,
        DateTimeOffset recordedAt)
    {
        FollowUpOccurrence occurrence = RequirePending(state, questionId, reviewer);
        var reviewEvent = new FollowUpEvent(
            FollowUpEventKind.HumanReviewRecorded,
            occurrence.FollowUpRound,
            questionId,
            Array.Empty<Guid>(),
            $"已拒絕追問草稿；審查者：{reviewer.Trim()}。",
            recordedAt);
        return state.UpdateOccurrence(questionId, FollowUpDisposition.Rejected, null, reviewEvent);
    }

    public static FollowUpState End(FollowUpState state, string reviewer, DateTimeOffset recordedAt)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsEnded)
            throw new FollowUpContractException("SESSION_ENDED", "追問工作階段已結束。");
        ValidateReviewer(reviewer);
        var endEvent = new FollowUpEvent(
            FollowUpEventKind.EndedByHuman,
            state.FollowUpRound,
            null,
            Array.Empty<Guid>(),
            $"人工結束追問；審查者：{reviewer.Trim()}。",
            recordedAt);
        return state.MarkEnded(endEvent);
    }

    private static FollowUpOccurrence RequirePending(
        FollowUpState state,
        Guid questionId,
        string reviewer)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.IsEnded)
            throw new FollowUpContractException("SESSION_ENDED", "追問工作階段已結束。");
        ValidateReviewer(reviewer);
        FollowUpOccurrence occurrence = state.FindOccurrence(questionId)
            ?? throw new FollowUpContractException("QUESTION_NOT_FOUND", "找不到追問草稿。");
        if (occurrence.Disposition != FollowUpDisposition.PendingReview)
            throw new FollowUpContractException("INVALID_REVIEW_STATE", "只有待審查草稿可接受、修改或拒絕。");
        return occurrence;
    }

    private static void ValidateReviewer(string reviewer)
    {
        if (string.IsNullOrWhiteSpace(reviewer))
            throw new FollowUpContractException("INVALID_REVIEWER", "審查者不得為空。");
    }
}