namespace Judicial3.Domain;

public enum DocumentSlot { Acceptance, Solved, Transfer }

public readonly record struct BriefId
{
    public Guid Value { get; }
    public BriefId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Brief ID is required.", nameof(value));
    public static BriefId New() => new(Guid.NewGuid());
}

public readonly record struct DocumentVersionId
{
    public Guid Value { get; }
    public DocumentVersionId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Document version ID is required.", nameof(value));
    public static DocumentVersionId New() => new(Guid.NewGuid());
}

public sealed record BriefSection(int Order, string Heading, string Text, IReadOnlyList<SourceReference> Sources);

public sealed record Brief(BriefId Id, CaseId CaseId, DocumentSlot Slot, IReadOnlyList<BriefSection> Sections, DraftState State, long SourceRevision);

public sealed record DocumentVersion(DocumentVersionId Id, CaseId CaseId, DocumentSlot Slot, string FileName, string Sha256, long Bytes, DateTimeOffset StoredAt, bool IsActive, int VersionNumber);