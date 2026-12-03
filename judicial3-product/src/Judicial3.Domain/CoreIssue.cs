namespace Judicial3.Domain;

/// <summary>核心爭點識別碼（第 4 階段）。</summary>
public readonly record struct IssueId
{
    public Guid Value { get; }
    public IssueId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Issue ID is required.", nameof(value));
    public static IssueId New() => new(Guid.NewGuid());
}

/// <summary>證據缺口識別碼（第 5 階段）。</summary>
public readonly record struct GapId
{
    public Guid Value { get; }
    public GapId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Gap ID is required.", nameof(value));
    public static GapId New() => new(Guid.NewGuid());
}

/// <summary>爭點類型：事實爭點或法律爭點。</summary>
public enum IssueKind { Fact, Law }

/// <summary>爭點狀態四值；狀態變更一律追加歷史列，不覆寫既有列。</summary>
public enum IssueStatus { Uninvestigated, Investigating, Clarified, Conflicting }

/// <summary>缺口狀態三值：待查、已取得、無法取得。關閉缺口不等於要件成立。</summary>
public enum GapStatus { Open, Obtained, Unavailable }

/// <summary>缺口是否已連到爭點。未連者必須明示，不得自動配對。</summary>
public enum GapIssueLinkState { Linked, NeedsIssueLinking }

/// <summary>
/// 爭點狀態移轉規則。只拒絕原地轉移；其餘轉移皆保留歷史，
/// 避免以程式邏輯取代承辦人的調查判斷。
/// </summary>
public static class IssueStatusTransitions
{
    public static bool CanTransition(IssueStatus from, IssueStatus to) => from != to;
}

/// <summary>爭點與要件的多對多關聯；一個爭點可同時涉及多個罪名。</summary>
public sealed record IssueElementLink(Guid ElementId, string Offense, string Element);

/// <summary>
/// 核心爭點（第 4 階段）。<paramref name="SupersededBy"/> 非 null 表示已被人工修正版本取代；
/// 舊列永久保留，不以 UPDATE 改寫文字。
/// </summary>
public sealed record IssueRecord(
    IssueId Id,
    CaseId CaseId,
    Guid? RunId,
    string Text,
    IssueKind Kind,
    IssueStatus Status,
    DateTimeOffset CreatedAt,
    string? ConfirmedBy,
    DateTimeOffset? ConfirmedAt,
    IssueId? SupersededBy,
    IReadOnlyList<Guid> ElementIds,
    IReadOnlyList<string> CandidateOffenseIds,
    IReadOnlyList<SourceReference> BasisQuotes)
{
    public bool IsConfirmed => ConfirmedAt is not null;
    public bool IsCurrent => SupersededBy is null;
}

/// <summary>爭點狀態移轉紀錄（人、時間、依據）。</summary>
public sealed record IssueStatusChange(
    IssueId IssueId,
    IssueStatus Status,
    string Basis,
    string RecordedBy,
    DateTimeOffset RecordedAt);

/// <summary>
/// 證據缺口讀取視圖：查什麼、怎麼查、連到哪些爭點與要件、目前狀態。
/// <see cref="IssueLinkState"/> 為 <see cref="GapIssueLinkState.NeedsIssueLinking"/> 時不得顯示為已覆蓋。
/// </summary>
public sealed record GapRecord(
    GapId Id,
    CaseId CaseId,
    Guid? RunId,
    GapCategory Category,
    string Text,
    GapStatus Status,
    IReadOnlyList<IssueId> IssueIds,
    IReadOnlyList<Guid> ElementIds)
{
    public GapIssueLinkState IssueLinkState => IssueIds.Count == 0
        ? GapIssueLinkState.NeedsIssueLinking
        : GapIssueLinkState.Linked;
}

/// <summary>缺口狀態移轉紀錄；「已取得」須以回答或來源為依據，不得只手動打勾。</summary>
public sealed record GapStatusChange(
    GapId GapId,
    GapStatus Status,
    string Basis,
    string RecordedBy,
    DateTimeOffset RecordedAt);

/// <summary>單一要件的覆蓋狀態；沒有已提出問句時一律是 <see cref="CoverageState.NotAsked"/>。</summary>
public enum CoverageState { Asked, NotAsked }

/// <summary>爭點下單一要件的覆蓋情形（要件狀態、缺口數、問句數）。</summary>
public sealed record IssueElementCoverage(
    Guid ElementId,
    string Offense,
    string Element,
    ElementStatus Status,
    CoverageState Coverage,
    int GapCount,
    int QuestionCount,
    int AskedQuestionCount);

/// <summary>依爭點彙整的覆蓋率視圖。</summary>
public sealed record IssueCoverage(
    IssueId IssueId,
    string Text,
    IssueStatus Status,
    IReadOnlyList<IssueElementCoverage> Elements,
    int GapCount)
{
    public bool IsCovered => Elements.Count > 0 && Elements.All(element => element.Coverage == CoverageState.Asked);
}
