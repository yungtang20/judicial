namespace Judicial3.Domain;

/// <summary>追問工作階段的落庫狀態；一個案件同時只有一個工作階段。</summary>
public sealed record FollowUpSessionRecord(
    CaseId CaseId,
    ParticipantId TargetId,
    int FollowUpRound,
    bool RightsExercised,
    bool HumanEnded,
    int MaxFollowUpRounds,
    int MaxQuestionsPerRound,
    DateTimeOffset UpdatedAt);

/// <summary>工作階段開始時的要件快照；狀態以 Unknown／Disputed／Resolved 落庫，避免與法律涵攝結論混用。</summary>
public sealed record FollowUpElementRecord(
    string ElementKey,
    string ElementName,
    string? LegalBasis,
    string EvidenceGap,
    string Status,
    int Priority);

/// <summary>追問草稿；在研究階段獨立落庫，不是正式問句紀錄。</summary>
public sealed record FollowUpDraftRecord(
    Guid QuestionId,
    CaseId CaseId,
    ParticipantId TargetId,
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
    DateTimeOffset RecordedAt);

/// <summary>回答只保留為未驗證陳述；分類與原文一併落庫供人工核對。</summary>
public sealed record FollowUpAnswerRecord(
    Guid QuestionId,
    CaseId CaseId,
    string AnswerClass,
    string Text,
    DateTimeOffset RecordedAt);

/// <summary>待寫入的追問事件；事件表只追加，不更新、不刪除。</summary>
public sealed record FollowUpEventWrite(
    string Kind,
    int FollowUpRound,
    Guid? QuestionId,
    string Detail,
    DateTimeOffset RecordedAt);

/// <summary>已落庫的追問事件。</summary>
public sealed record FollowUpEventRecord(
    long EventId,
    string Kind,
    int FollowUpRound,
    Guid? QuestionId,
    string Detail,
    DateTimeOffset RecordedAt);