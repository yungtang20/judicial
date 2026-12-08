namespace Judicial3.Domain;

public enum EvidenceEventKind
{
    Added,
    Withdrawn,
    Modified
}

public sealed record EvidenceEventRecord(
    Guid EventId,
    CaseId CaseId,
    string EvidenceId,
    EvidenceEventKind Kind,
    IReadOnlyList<string> ElementIds,
    string? Note,
    IReadOnlyList<Guid> UnassessedRunIds,
    DateTimeOffset RecordedAt);

public sealed record EvidenceRunImpact(
    Guid EventId,
    Guid RunId,
    string ElementId,
    IReadOnlyList<string> CandidateIds,
    IReadOnlyList<string> Reasons);

public sealed record EvidenceEventView(
    EvidenceEventRecord Event,
    IReadOnlyList<EvidenceRunImpact> RunImpacts,
    IReadOnlyList<Guid> QuestionIds);
