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

public sealed record Brief(BriefId Id, CaseId CaseId, DocumentSlot Slot, IReadOnlyList<BriefSection> Sections, DraftState State, long SourceRevision)
{
    /// <summary>未經人工確認的條陳不得成為正式文件（v8 §3.6、F-2）。</summary>
    public Brief RequireConfirmed() => State == DraftState.Confirmed
        ? this
        : throw new InvalidOperationException("只有已人工確認的條陳才能匯出 Word。");
}

public sealed record DocumentVersion(DocumentVersionId Id, CaseId CaseId, DocumentSlot Slot, string FileName, string Sha256, long Bytes, DateTimeOffset StoredAt, bool IsActive, int VersionNumber);