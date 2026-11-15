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
    string? RestoredBy);
