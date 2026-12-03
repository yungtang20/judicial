namespace Judicial3.Domain;

/// <summary>承辦人對 AI 產出之候選罪名的處分：未採納、已採納、已排除、已恢復。</summary>
public enum OffenseDisposition { Undecided, Adopted, Excluded, Restored }

/// <summary>候選罪名識別碼。</summary>
public readonly record struct CandidateOffenseId
{
    public Guid Value { get; }
    public CandidateOffenseId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Candidate offense ID is required.", nameof(value));
    public static CandidateOffenseId New() => new(Guid.NewGuid());
}

/// <summary>單一候選罪名：罪名、整體成立與否、支持／反向理由、承辦人處分與人工操作痕跡。</summary>
/// <remarks>
/// 候選罪名是「AI 提出／人工新增」的候選，不是成立結論。<see cref="Disposition"/> 由決策歷史最新一筆推得；
/// <see cref="RunId"/>／<see cref="SourceRevision"/>／<see cref="InputDigest"/> 讓候選可回指產生它的分析 run；
/// AI 來源的候選必須同時具備三者與至少一個 <see cref="Sources"/> 座標。
/// </remarks>
public sealed record CandidateOffense(
    Guid Id,
    Guid CaseId,
    string Offense,
    string? Status,
    string? ReasonsFor,
    string? ReasonsAgainst,
    OffenseDisposition Disposition,
    DateTimeOffset CreatedAt,
    DateTimeOffset? AdoptedAt,
    DateTimeOffset? ExcludedAt,
    DateTimeOffset? RestoredAt,
    string? AdoptedBy,
    string? ExcludedBy,
    string? RestoredBy,
    string? RunId = null,
    long? SourceRevision = null,
    string? InputDigest = null,
    string Origin = "Manual",
    string? LastDecisionReason = null,
    IReadOnlyList<SourceReference>? SourceReferences = null);

/// <summary>待落庫的候選罪名輸入（由命令層自分析結果轉出；引文座標已定位）。</summary>
public sealed record CandidateOffenseInput(
    string Offense,
    string? Status,
    string? ReasonsFor,
    string? ReasonsAgainst,
    IReadOnlyList<SourceReference> Sources);

/// <summary>候選罪名的一次人工決策；決策只追加，不覆寫前一筆。</summary>
public sealed record CandidateOffenseDecision(
    Guid Id,
    Guid CaseId,
    Guid CandidateOffenseId,
    OffenseDisposition Decision,
    string DecidedBy,
    DateTimeOffset DecidedAt,
    string Reason,
    Guid? SupersedesDecisionId,
    DateTimeOffset CreatedAt);

/// <summary>報案人主張的提告罪名；與 AI 候選分離，永不互相覆寫。</summary>
public sealed record ReporterClaimedOffense(
    Guid Id,
    CaseId CaseId,
    ParticipantId ParticipantId,
    string OffenseText,
    SourceReference Source,
    DateTimeOffset RecordedAt);
