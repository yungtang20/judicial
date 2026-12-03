namespace Judicial3.Domain;

public readonly record struct CaseId
{
    public Guid Value { get; }
    public CaseId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Case ID is required.", nameof(value));
    public static CaseId New() => new(Guid.NewGuid());
}

public readonly record struct SourceId
{
    public Guid Value { get; }
    public SourceId(Guid value) => Value = value != Guid.Empty ? value : throw new ArgumentException("Source ID is required.", nameof(value));
    public static SourceId New() => new(Guid.NewGuid());
}

public enum DraftState { Draft, Confirmed, Rejected, Stale }

public sealed record SourceRecord(SourceId Id, string Text, long Revision, DateTimeOffset RecordedAt, SourceKind Kind = SourceKind.Narrative);

public sealed record AnalysisDraft(Guid Id, string Text, long SourceRevision, DraftState State);

public sealed class CaseRecord
{
    private readonly List<SourceRecord> sources = [];
    private readonly List<AnalysisDraft> drafts = [];

    public CaseId Id { get; }
    public string Name { get; private set; }
    public long Revision { get; private set; }
    public IReadOnlyList<SourceRecord> Sources => sources.ToArray();
    public IReadOnlyList<AnalysisDraft> Drafts => drafts.ToArray();

    public CaseRecord(CaseId id, string initialName)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(initialName);
        Id = id;
        Name = initialName;
    }

    public SourceRecord AppendSource(string text, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var source = new SourceRecord(SourceId.New(), text, checked(Revision + 1), recordedAt);
        sources.Add(source);
        Revision = source.Revision;
        for (int i = 0; i < drafts.Count; i++)
        {
            if (drafts[i].State is DraftState.Draft or DraftState.Confirmed)
                drafts[i] = drafts[i] with { State = DraftState.Stale };
        }
        return source;
    }

    public AnalysisDraft AddAnalysisDraft(string text, long sourceRevision)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        if (sourceRevision <= 0 || sourceRevision != Revision)
            throw new InvalidOperationException("Analysis requires the current source revision.");
        var draft = new AnalysisDraft(Guid.NewGuid(), text, sourceRevision, DraftState.Draft);
        drafts.Add(draft);
        return draft;
    }

    public AnalysisDraft ReviewAnalysis(Guid draftId, bool approve)
    {
        if (draftId == Guid.Empty) throw new ArgumentException("Draft ID is required.", nameof(draftId));
        int index = drafts.FindIndex(x => x.Id == draftId);
        if (index < 0) throw new KeyNotFoundException("Analysis draft not found in this case.");
        var draft = drafts[index];
        if (draft.State != DraftState.Draft || draft.SourceRevision != Revision)
            throw new InvalidOperationException("Only a current draft can be reviewed.");
        draft = draft with { State = approve ? DraftState.Confirmed : DraftState.Rejected };
        drafts[index] = draft;
        return draft;
    }
}
