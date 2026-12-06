using Judicial3.Domain;
using Judicial3.Legal.Interview;

namespace Judicial3.Application.FollowUp;

public sealed class FollowUpException : Exception
{
    public FollowUpException(string code, string message) : base(message) => Code = code;

    public string Code { get; }
}

public sealed record FollowUpElementView(
    string ElementKey,
    string ElementName,
    string? LegalBasis,
    string EvidenceGap,
    string Status,
    int Priority);

public sealed record FollowUpDraftView(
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
    string Intent,
    string TriggerAnswerClass,
    Guid SourceQuestionId,
    string Disposition,
    bool RequiresHumanReview,
    bool FieldUsePermitted,
    string LegalConclusion,
    string Status);

public sealed record FollowUpAnswerView(Guid QuestionId, string AnswerClass, string Text, DateTimeOffset RecordedAt);

public sealed record FollowUpEventView(string Kind, int FollowUpRound, Guid? QuestionId, string Detail, DateTimeOffset RecordedAt);

public sealed record FollowUpSessionView(
    Guid CaseId,
    Guid TargetId,
    int FollowUpRound,
    bool RightsExercised,
    bool HumanEnded,
    int MaxFollowUpRounds,
    int MaxQuestionsPerRound,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<FollowUpElementView> Elements,
    IReadOnlyList<FollowUpDraftView> Drafts,
    IReadOnlyList<FollowUpAnswerView> Answers,
    IReadOnlyList<FollowUpEventView> Events);

public sealed record FollowUpDecisionView(
    string Action,
    string StopReason,
    string Reason,
    string AnswerClass,
    string AnswerStatus,
    int NextFollowUpRound,
    IReadOnlyList<FollowUpDraftView> Drafts);

/// <summary>
/// 追問工作階段與持久化的整合；草稿固定為未核准研究草稿，回答只記為未驗證陳述。
/// 任何落庫或還原不一致都 fail closed，不自行修補。
/// </summary>
public sealed class FollowUpApplication(ICaseStore store)
{
    public FollowUpSessionView? Read(CaseId caseId) => ReadSession(caseId);

    public FollowUpSessionView Start(
        CaseId caseId,
        Guid targetId,
        Guid runId,
        int? maxFollowUpRounds,
        int? maxQuestionsPerRound,
        DateTimeOffset now)
    {
        if (caseId.Value == Guid.Empty) throw new FollowUpException("INVALID_CASE", "缺少案件。");
        if (targetId == Guid.Empty) throw new FollowUpException("INVALID_TARGET", "缺少詢問對象。");

        FollowUpSessionRecord? existing = store.ReadFollowUpSession(caseId);
        if (existing is not null)
        {
            if (existing.HumanEnded || existing.RightsExercised)
                throw new FollowUpException("SESSION_ENDED", "追問工作階段已結束，不得重新開始。");
            if (existing.TargetId.Value != targetId)
                throw new FollowUpException("TARGET_MISMATCH", "此案件已有其他對象的追問工作階段。");
            return ReadSession(caseId)!;
        }

        if (!store.ListParticipants(caseId).Any(p => p.Id.Value == targetId))
            throw new FollowUpException("TARGET_NOT_FOUND", "詢問對象不在本案參與者中。");

        AnalysisRunView run = store.ListAnalysisRuns(caseId).FirstOrDefault(r => r.Run.RunId == runId)
            ?? throw new FollowUpException("RUN_NOT_FOUND", "找不到指定的分析 run。");
        if (run.Run.CompletionStatus != AnalysisCompletionStatus.Complete)
            throw new FollowUpException("RUN_INCOMPLETE", "分析 run 未完成，不得據以追問。");
        if (run.IsStale)
            throw new FollowUpException("RUN_STALE", "分析 run 已因來源修訂過期，不得據以追問。");
        if (run.Elements.Count == 0)
            throw new FollowUpException("NO_ELEMENTS", "分析 run 沒有要件，無法建立追問。");

        FollowUpPolicy policy;
        try
        {
            policy = maxFollowUpRounds is null && maxQuestionsPerRound is null
                ? FollowUpPolicy.Default
                : new FollowUpPolicy(maxFollowUpRounds ?? 3, maxQuestionsPerRound ?? 2);
        }
        catch (FollowUpContractException ex)
        {
            throw new FollowUpException(ex.Code, ex.Message);
        }

        var elements = new List<FollowUpElementRecord>();
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (AnalysisElementRecord element in run.Elements)
        {
            string key = element.Offense.Trim() + "#" + element.Element.Trim();
            if (!keys.Add(key))
                throw new FollowUpException("DUPLICATE_ELEMENT", $"要件鍵重複：{key}。");
            string status = element.Status switch
            {
                ElementStatus.Unknown => "Unknown",
                ElementStatus.Disputed => "Disputed",
                _ => "Resolved",
            };
            string? basis = element.VerificationStatus == LegalVerificationStatus.Verified &&
                !string.IsNullOrWhiteSpace(element.ArticleKey) &&
                element.ArticleKey != AnalysisElementInput.UnspecifiedArticleKey
                ? element.ArticleKey
                : null;
            elements.Add(new FollowUpElementRecord(
                key,
                element.Offense.Trim() + "｜" + element.Element.Trim(),
                basis,
                GapFor(status),
                status,
                elements.Count + 1));
        }

        FollowUpState initial = FollowUpState.Start(policy);
        FollowUpDecision proposal;
        try
        {
            proposal = FollowUpEngine.Propose(initial, targetId, ToElementStates(elements), now);
        }
        catch (FollowUpContractException ex)
        {
            throw new FollowUpException(ex.Code, ex.Message);
        }

        List<FollowUpDraftRecord> drafts = proposal.Questions.Select(d => ToRecord(caseId, d, now)).ToList();
        List<FollowUpEventWrite> events = proposal.State.History
            .Skip(initial.History.Count)
            .Select(e => new FollowUpEventWrite(e.Kind.ToString(), e.FollowUpRound, e.QuestionId, e.Detail, e.RecordedAt))
            .ToList();

        var session = new FollowUpSessionRecord(
            caseId,
            new ParticipantId(targetId),
            proposal.State.FollowUpRound,
            proposal.State.RightsExercised,
            proposal.State.HumanEnded,
            policy.MaxFollowUpRounds,
            policy.MaxQuestionsPerRound,
            now);
        store.CommitFollowUpStart(caseId, session, elements, drafts, events);
        return ReadSession(caseId)!;
    }

    public FollowUpDecisionView Answer(CaseId caseId, Guid questionId, string answerText, DateTimeOffset now)
    {
        FollowUpSessionRecord session = RequireActiveSession(caseId);
        IReadOnlyList<FollowUpDraftRecord> drafts = store.ReadFollowUpDrafts(caseId);
        FollowUpState state = RestoreState(session, drafts, store.ReadFollowUpEvents(caseId));
        FollowUpDraftRecord draft = drafts.FirstOrDefault(d => d.QuestionId == questionId)
            ?? throw new FollowUpException("QUESTION_NOT_FOUND", "找不到追問草稿。");

        FollowUpDecision decision;
        try
        {
            decision = FollowUpEngine.Decide(
                state,
                new FollowUpAnswer(draft.TargetId.Value, questionId, draft.ElementKey, answerText ?? string.Empty, now),
                ToElementStates(store.ReadFollowUpElements(caseId)));
        }
        catch (FollowUpContractException ex)
        {
            throw new FollowUpException(ex.Code, ex.Message);
        }

        var newDrafts = decision.Questions.Select(d => ToRecord(caseId, d, now)).ToList();
        IReadOnlyList<FollowUpEvent> newEvents = decision.State.History.Skip(state.History.Count).ToList();
        var sessionAfter = new FollowUpSessionRecord(
            caseId,
            session.TargetId,
            decision.State.FollowUpRound,
            decision.State.RightsExercised,
            decision.State.HumanEnded,
            session.MaxFollowUpRounds,
            session.MaxQuestionsPerRound,
            now);
        store.CommitFollowUpDecision(
            caseId,
            sessionAfter,
            new FollowUpAnswerRecord(questionId, caseId, decision.AnswerClass.ToString(), answerText ?? string.Empty, now),
            newDrafts,
            newEvents.Select(e => new FollowUpEventWrite(e.Kind.ToString(), e.FollowUpRound, e.QuestionId, e.Detail, e.RecordedAt)).ToList());

        return new FollowUpDecisionView(
            decision.Action.ToString(),
            decision.StopReason.ToString(),
            decision.Reason,
            decision.AnswerClass.ToString(),
            decision.AnswerStatus,
            decision.NextFollowUpRound,
            newDrafts.Select(ToView).ToList());
    }

    public FollowUpSessionView Review(
        CaseId caseId,
        Guid questionId,
        string action,
        string? newText,
        string reviewer,
        DateTimeOffset now)
    {
        FollowUpSessionRecord session = RequireActiveSession(caseId);
        FollowUpState state = RestoreState(session, store.ReadFollowUpDrafts(caseId), store.ReadFollowUpEvents(caseId));
        FollowUpState reviewed;
        try
        {
            reviewed = action.ToLowerInvariant() switch
            {
                "accept" => FollowUpReview.Accept(state, questionId, reviewer, now),
                "modify" => FollowUpReview.Modify(state, questionId, newText ?? string.Empty, reviewer, now),
                "reject" => FollowUpReview.Reject(state, questionId, reviewer, now),
                _ => throw new FollowUpException("INVALID_REVIEW_ACTION", "審查動作必須是 accept、modify 或 reject。"),
            };
        }
        catch (FollowUpContractException ex)
        {
            throw new FollowUpException(ex.Code, ex.Message);
        }

        FollowUpOccurrence occurrence = reviewed.Occurrences.FirstOrDefault(o => o.QuestionId == questionId)
            ?? throw new FollowUpException("QUESTION_NOT_FOUND", "找不到追問草稿。");
        FollowUpEvent reviewEvent = reviewed.History[^1];
        store.CommitFollowUpReview(
            caseId,
            questionId,
            occurrence.Disposition.ToString(),
            occurrence.Text,
            new FollowUpEventWrite(reviewEvent.Kind.ToString(), reviewEvent.FollowUpRound, reviewEvent.QuestionId, reviewEvent.Detail, reviewEvent.RecordedAt));
        return ReadSession(caseId)!;
    }

    public FollowUpSessionView End(CaseId caseId, string reviewer, DateTimeOffset now)
    {
        FollowUpSessionRecord session = RequireActiveSession(caseId);
        FollowUpState state = RestoreState(session, store.ReadFollowUpDrafts(caseId), store.ReadFollowUpEvents(caseId));
        FollowUpState ended;
        try
        {
            ended = FollowUpReview.End(state, reviewer, now);
        }
        catch (FollowUpContractException ex)
        {
            throw new FollowUpException(ex.Code, ex.Message);
        }
        FollowUpEvent endEvent = ended.History[^1];
        var sessionAfter = session with { HumanEnded = true, UpdatedAt = now };
        store.CommitFollowUpEnd(
            caseId,
            sessionAfter,
            new FollowUpEventWrite(endEvent.Kind.ToString(), endEvent.FollowUpRound, endEvent.QuestionId, endEvent.Detail, endEvent.RecordedAt));
        return ReadSession(caseId)!;
    }

    private FollowUpSessionView? ReadSession(CaseId caseId)
    {
        FollowUpSessionRecord? session = store.ReadFollowUpSession(caseId);
        if (session is null) return null;
        return new FollowUpSessionView(
            caseId.Value,
            session.TargetId.Value,
            session.FollowUpRound,
            session.RightsExercised,
            session.HumanEnded,
            session.MaxFollowUpRounds,
            session.MaxQuestionsPerRound,
            session.UpdatedAt,
            store.ReadFollowUpElements(caseId).Select(e => new FollowUpElementView(
                e.ElementKey, e.ElementName, e.LegalBasis, e.EvidenceGap, e.Status, e.Priority)).ToList(),
            store.ReadFollowUpDrafts(caseId).Select(ToView).ToList(),
            store.ReadFollowUpAnswers(caseId).Select(a => new FollowUpAnswerView(a.QuestionId, a.AnswerClass, a.Text, a.RecordedAt)).ToList(),
            store.ReadFollowUpEvents(caseId).Select(e => new FollowUpEventView(e.Kind, e.FollowUpRound, e.QuestionId, e.Detail, e.RecordedAt)).ToList());
    }

    private FollowUpSessionRecord RequireActiveSession(CaseId caseId)
    {
        FollowUpSessionRecord session = store.ReadFollowUpSession(caseId)
            ?? throw new FollowUpException("SESSION_NOT_FOUND", "尚未建立追問工作階段。");
        if (session.HumanEnded || session.RightsExercised)
            throw new FollowUpException("SESSION_ENDED", "追問工作階段已結束。");
        return session;
    }

    private static FollowUpState RestoreState(
        FollowUpSessionRecord session,
        IReadOnlyList<FollowUpDraftRecord> drafts,
        IReadOnlyList<FollowUpEventRecord> events)
    {
        var occurrences = new List<FollowUpOccurrence>(drafts.Count);
        foreach (FollowUpDraftRecord draft in drafts)
        {
            if (!Enum.TryParse(draft.Disposition, out FollowUpDisposition disposition) ||
                !Enum.TryParse(draft.Intent, out FollowUpIntent intent))
                throw new FollowUpException("INVALID_SESSION_STATE", "追問草稿的處置或意圖無法辨識。");
            occurrences.Add(new FollowUpOccurrence(
                draft.QuestionId,
                draft.TargetId.Value,
                draft.FollowUpRound,
                draft.ElementKey,
                draft.EvidenceGap,
                draft.Text,
                FollowUpEngine.ComputeQuestionHash(draft.Text),
                disposition,
                intent,
                draft.LegalBasis));
        }
        var history = new List<FollowUpEvent>(events.Count);
        foreach (FollowUpEventRecord item in events)
        {
            if (!Enum.TryParse(item.Kind, out FollowUpEventKind kind))
                throw new FollowUpException("INVALID_SESSION_STATE", $"未知的追問事件種類：{item.Kind}。");
            history.Add(new FollowUpEvent(kind, item.FollowUpRound, item.QuestionId, [], item.Detail, item.RecordedAt));
        }
        try
        {
            return FollowUpState.Restore(
                new FollowUpPolicy(session.MaxFollowUpRounds, session.MaxQuestionsPerRound),
                session.FollowUpRound,
                session.RightsExercised,
                session.HumanEnded,
                occurrences,
                history);
        }
        catch (FollowUpContractException ex)
        {
            throw new FollowUpException(ex.Code, ex.Message);
        }
    }

    private static IReadOnlyList<FollowUpElementState> ToElementStates(IReadOnlyList<FollowUpElementRecord> elements) =>
        elements.Select(e => new FollowUpElementState(
            e.ElementKey,
            e.ElementName,
            e.LegalBasis,
            e.EvidenceGap,
            Enum.TryParse(e.Status, out FollowUpElementStatus status)
                ? status
                : throw new FollowUpException("INVALID_SESSION_STATE", $"要件狀態無法辨識：{e.Status}。"),
            e.Priority)).ToList();

    private static FollowUpDraftRecord ToRecord(CaseId caseId, FollowUpQuestionDraft draft, DateTimeOffset now) => new(
        draft.QuestionId,
        caseId,
        new ParticipantId(draft.TargetId),
        draft.FollowUpRound,
        draft.ElementKey,
        draft.ElementName,
        draft.LegalBasis,
        draft.BasisStatus,
        draft.EvidenceGap,
        draft.Purpose,
        draft.Text,
        draft.Reason,
        draft.Intent.ToString(),
        draft.TriggerAnswerClass.ToString(),
        draft.SourceQuestionId,
        draft.Disposition.ToString(),
        now);

    private static FollowUpDraftView ToView(FollowUpDraftRecord d) => new(
        d.QuestionId,
        d.TargetId.Value,
        d.FollowUpRound,
        d.ElementKey,
        d.ElementName,
        d.LegalBasis,
        d.BasisStatus,
        d.EvidenceGap,
        d.Purpose,
        d.Text,
        d.Reason,
        d.Intent,
        d.TriggerAnswerClass,
        d.SourceQuestionId,
        d.Disposition,
        RequiresHumanReview: true,
        FieldUsePermitted: false,
        LegalConclusion: FollowUpContract.LegalConclusionWithheld,
        Status: FollowUpContract.ResearchDraftStatus);

    private static FollowUpDraftView ToView(FollowUpQuestionDraft d) => new(
        d.QuestionId,
        d.TargetId,
        d.FollowUpRound,
        d.ElementKey,
        d.ElementName,
        d.LegalBasis,
        d.BasisStatus,
        d.EvidenceGap,
        d.Purpose,
        d.Text,
        d.Reason,
        d.Intent.ToString(),
        d.TriggerAnswerClass.ToString(),
        d.SourceQuestionId,
        d.Disposition.ToString(),
        d.RequiresHumanReview,
        d.FieldUsePermitted,
        d.LegalConclusion,
        d.Status);

    private static string GapFor(string status) => status switch
    {
        "Unknown" => "分析未載明支持或反對依據，待查明具體事實",
        "Disputed" => "分析顯示支持與反對並存，待查明可核對之事實",
        _ => "分析已載明狀態，非追問對象",
    };
}