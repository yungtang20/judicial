using System.Collections.ObjectModel;

namespace Judicial3.Legal.Interview;

public enum FollowUpElementStatus { Unknown, Disputed, Resolved }

public enum FollowUpAnswerClass { Empty, RightsExercise, Uncertain, Denial, ClearStatement, None }

public enum FollowUpAction { AskFollowUp, Stop }

public enum FollowUpStopReason
{
    None,
    RightsExercised,
    EmptyAnswer,
    NoOpenElements,
    RoundLimitReached,
    DuplicateQuestion,
}

public enum FollowUpIntent { FillGap, Clarify, Corroborate }

public enum FollowUpDisposition { PendingReview, Accepted, Modified, Rejected }

public enum FollowUpEventKind
{
    PriorQuestionsRegistered,
    AnswerRecorded,
    QuestionsProposed,
    FollowUpStopped,
    HumanReviewRecorded,
    EndedByHuman,
}

public static class FollowUpContract
{
    public const string ResearchDraftStatus = "UNAPPROVED_RESEARCH_DRAFT";
    public const string AnswerStatusUnverified = "UNVERIFIED_STATEMENT";
    public const string AnswerStatusNotRecorded = "NO_ANSWER_RECORDED";
    public const string LegalConclusionWithheld = "WITHHELD";
    public const string BasisProvided = "PROVIDED";
    public const string BasisNotProvided = "NOT_PROVIDED";
}

public sealed class FollowUpContractException : Exception
{
    public FollowUpContractException(string code, string message) : base(code + ": " + message) => Code = code;

    public string Code { get; }
}

public sealed class FollowUpPolicy
{
    public static FollowUpPolicy Default { get; } = new();

    public FollowUpPolicy(int maxFollowUpRounds = 3, int maxQuestionsPerRound = 2)
    {
        if (maxFollowUpRounds is < 1 or > 10)
            throw new FollowUpContractException("INVALID_POLICY", "maxFollowUpRounds 必須介於 1 與 10。");
        if (maxQuestionsPerRound is < 1 or > 12)
            throw new FollowUpContractException("INVALID_POLICY", "maxQuestionsPerRound 必須介於 1 與 12。");
        MaxFollowUpRounds = maxFollowUpRounds;
        MaxQuestionsPerRound = maxQuestionsPerRound;
    }

    public int MaxFollowUpRounds { get; }
    public int MaxQuestionsPerRound { get; }
}

public sealed record FollowUpElementState(
    string ElementKey,
    string ElementName,
    string? LegalBasis,
    string EvidenceGap,
    FollowUpElementStatus Status,
    int Priority = 100);

public sealed record FollowUpQuestionRef(
    Guid QuestionId,
    Guid TargetId,
    string ElementKey,
    string EvidenceGap,
    string Text,
    FollowUpIntent Intent = FollowUpIntent.FillGap);

public sealed record FollowUpAnswer(
    Guid TargetId,
    Guid QuestionId,
    string ElementKey,
    string AnswerText,
    DateTimeOffset RecordedAt);

public sealed record FollowUpOccurrence(
    Guid QuestionId,
    Guid TargetId,
    int FollowUpRound,
    string ElementKey,
    string EvidenceGap,
    string Text,
    string QuestionHash,
    FollowUpDisposition Disposition,
    FollowUpIntent Intent,
    string? LegalBasis);

public sealed record FollowUpEvent(
    FollowUpEventKind Kind,
    int FollowUpRound,
    Guid? QuestionId,
    IReadOnlyList<Guid> QuestionIds,
    string Detail,
    DateTimeOffset RecordedAt);

public sealed record FollowUpQuestionDraft(
    Guid QuestionId,
    Guid TargetId,
    int FollowUpRound,
    string ElementKey,
    string ElementName,
    string? LegalBasis,
    string BasisStatus,
    string EvidenceGap,
    string Purpose,
    string Text,
    string Reason,
    FollowUpIntent Intent,
    FollowUpAnswerClass TriggerAnswerClass,
    Guid SourceQuestionId,
    FollowUpDisposition Disposition,
    bool RequiresHumanReview,
    bool FieldUsePermitted,
    string LegalConclusion,
    string Status);

public sealed record FollowUpDecision(
    FollowUpAction Action,
    FollowUpStopReason StopReason,
    string Reason,
    FollowUpAnswerClass AnswerClass,
    string AnswerStatus,
    Guid AnsweredQuestionId,
    int NextFollowUpRound,
    IReadOnlyList<FollowUpQuestionDraft> Questions,
    FollowUpState State);

/// <summary>追問工作階段：不可變快照；每次決策或人工審查都產生新快照並保留完整歷史。</summary>
public sealed class FollowUpState
{
    private readonly ReadOnlyCollection<FollowUpOccurrence> occurrences;
    private readonly ReadOnlyCollection<FollowUpEvent> history;

    private FollowUpState(
        FollowUpPolicy policy,
        int followUpRound,
        bool rightsExercised,
        bool humanEnded,
        IEnumerable<FollowUpOccurrence> occurrences,
        IEnumerable<FollowUpEvent> history)
    {
        Policy = policy;
        FollowUpRound = followUpRound;
        RightsExercised = rightsExercised;
        HumanEnded = humanEnded;
        this.occurrences = new ReadOnlyCollection<FollowUpOccurrence>(occurrences.ToArray());
        this.history = new ReadOnlyCollection<FollowUpEvent>(history.ToArray());
    }

    public FollowUpPolicy Policy { get; }
    public int FollowUpRound { get; }
    public bool RightsExercised { get; }
    public bool HumanEnded { get; }
    public bool IsEnded => RightsExercised || HumanEnded;
    public IReadOnlyList<FollowUpOccurrence> Occurrences => occurrences;
    public IReadOnlyList<FollowUpEvent> History => history;

    public static FollowUpState Start(
        FollowUpPolicy? policy = null,
        IEnumerable<FollowUpQuestionRef>? acceptedPriorQuestions = null)
    {
        policy ??= FollowUpPolicy.Default;
        var prior = new List<FollowUpOccurrence>();
        var ids = new List<Guid>();
        foreach (FollowUpQuestionRef question in acceptedPriorQuestions ?? [])
        {
            FollowUpEngine.ValidatePriorQuestion(question);
            if (ids.Contains(question.QuestionId))
                throw new FollowUpContractException("DUPLICATE_QUESTION_ID", "既有問句 ID 重複。");
            ids.Add(question.QuestionId);
            prior.Add(new FollowUpOccurrence(
                question.QuestionId,
                question.TargetId,
                0,
                question.ElementKey,
                question.EvidenceGap,
                question.Text,
                FollowUpEngine.ComputeQuestionHash(question.Text),
                FollowUpDisposition.Accepted,
                question.Intent,
                null));
        }
        var events = new List<FollowUpEvent>();
        if (ids.Count > 0)
        {
            events.Add(new FollowUpEvent(
                FollowUpEventKind.PriorQuestionsRegistered,
                0,
                null,
                ids.AsReadOnly(),
                $"已登錄 {ids.Count} 個既有問句作為追問歷史。",
                DateTimeOffset.UtcNow));
        }
        return new FollowUpState(policy, 0, false, false, prior, events);
    }

    /// <summary>由已落庫的工作階段、草稿與事件還原狀態；任何不一致一律拒絕，不猜測。</summary>
    public static FollowUpState Restore(
        FollowUpPolicy policy,
        int followUpRound,
        bool rightsExercised,
        bool humanEnded,
        IEnumerable<FollowUpOccurrence>? occurrences,
        IEnumerable<FollowUpEvent>? history)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (followUpRound < 0)
            throw new FollowUpContractException("INVALID_SESSION_STATE", "追問輪次不得為負。");

        var restoredOccurrences = new List<FollowUpOccurrence>();
        var questionIds = new HashSet<Guid>();
        foreach (FollowUpOccurrence? occurrence in occurrences ?? [])
        {
            if (occurrence is null)
                throw new FollowUpContractException("INVALID_SESSION_STATE", "草稿不得為 null。");
            if (occurrence.QuestionId == Guid.Empty || occurrence.TargetId == Guid.Empty)
                throw new FollowUpContractException("INVALID_SESSION_STATE", "草稿的問句或對象 ID 為空。");
            if (occurrence.FollowUpRound < 0)
                throw new FollowUpContractException("INVALID_SESSION_STATE", "草稿的追問輪次不得為負。");
            if (string.IsNullOrWhiteSpace(occurrence.ElementKey) ||
                string.IsNullOrWhiteSpace(occurrence.EvidenceGap) ||
                string.IsNullOrWhiteSpace(occurrence.Text))
                throw new FollowUpContractException("INVALID_SESSION_STATE", "草稿的要件、缺口與文字不得為空。");
            if (!Enum.IsDefined(occurrence.Disposition) || !Enum.IsDefined(occurrence.Intent))
                throw new FollowUpContractException("INVALID_SESSION_STATE", "草稿的處置或意圖不在允許範圍。");
            if (!questionIds.Add(occurrence.QuestionId))
                throw new FollowUpContractException("DUPLICATE_QUESTION_ID", "還原的問句 ID 重複。");
            if (!string.Equals(FollowUpEngine.ComputeQuestionHash(occurrence.Text), occurrence.QuestionHash, StringComparison.Ordinal))
                throw new FollowUpContractException("QUESTION_HASH_MISMATCH", "草稿文字與落庫雜湊不一致。");
            restoredOccurrences.Add(occurrence);
        }

        var restoredHistory = new List<FollowUpEvent>();
        bool endedByHumanRecorded = false;
        foreach (FollowUpEvent? item in history ?? [])
        {
            if (item is null)
                throw new FollowUpContractException("INVALID_SESSION_STATE", "事件不得為 null。");
            if (!Enum.IsDefined(item.Kind))
                throw new FollowUpContractException("INVALID_SESSION_STATE", "事件種類不在允許範圍。");
            if (item.FollowUpRound < 0)
                throw new FollowUpContractException("INVALID_SESSION_STATE", "事件的追問輪次不得為負。");
            if (string.IsNullOrWhiteSpace(item.Detail))
                throw new FollowUpContractException("INVALID_SESSION_STATE", "事件說明不得為空。");
            if (item.Kind == FollowUpEventKind.EndedByHuman) endedByHumanRecorded = true;
            restoredHistory.Add(item);
        }
        if (humanEnded && !endedByHumanRecorded)
            throw new FollowUpContractException("INVALID_SESSION_STATE", "工作階段標記為人工結束，但沒有結束事件。");

        return new FollowUpState(policy, followUpRound, rightsExercised, humanEnded, restoredOccurrences, restoredHistory);
    }

    internal bool HasAnswered(Guid questionId) =>
        history.Any(e => e.Kind == FollowUpEventKind.AnswerRecorded && e.QuestionId == questionId);

    internal FollowUpOccurrence? FindOccurrence(Guid questionId) =>
        occurrences.FirstOrDefault(o => o.QuestionId == questionId);

    internal FollowUpState RecordDecision(
        int followUpRound,
        bool rightsExercised,
        IReadOnlyList<FollowUpOccurrence> added,
        FollowUpEvent answerEvent,
        FollowUpEvent decisionEvent) =>
        new(
            Policy,
            followUpRound,
            RightsExercised || rightsExercised,
            HumanEnded,
            occurrences.Concat(added),
            history.Concat([answerEvent, decisionEvent]));

    internal FollowUpState RecordProposal(
        int followUpRound,
        IReadOnlyList<FollowUpOccurrence> added,
        FollowUpEvent proposedEvent) =>
        new(
            Policy,
            followUpRound,
            RightsExercised,
            HumanEnded,
            occurrences.Concat(added),
            history.Append(proposedEvent));

    internal FollowUpState UpdateOccurrence(
        Guid questionId,
        FollowUpDisposition disposition,
        string? newText,
        FollowUpEvent reviewEvent)
    {
        var updated = occurrences.ToArray();
        int index = Array.FindIndex(updated, o => o.QuestionId == questionId);
        if (index < 0) throw new FollowUpContractException("QUESTION_NOT_FOUND", "找不到追問草稿。");
        FollowUpOccurrence occurrence = updated[index];
        string text = newText ?? occurrence.Text;
        updated[index] = occurrence with
        {
            Disposition = disposition,
            Text = text,
            QuestionHash = FollowUpEngine.ComputeQuestionHash(text),
        };
        return new FollowUpState(
            Policy, FollowUpRound, RightsExercised, HumanEnded, updated, history.Append(reviewEvent));
    }

    internal FollowUpState MarkEnded(FollowUpEvent endEvent) =>
        new(Policy, FollowUpRound, RightsExercised, true, occurrences, history.Append(endEvent));
}