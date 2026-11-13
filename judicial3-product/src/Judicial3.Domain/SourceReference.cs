namespace Judicial3.Domain;

public sealed record SourceReference
{
    public SourceId SourceId { get; }
    public long Revision { get; }
    public int Start { get; }
    public int Length { get; }

    public SourceReference(SourceId sourceId, long revision, int start, int length)
    {
        if (sourceId.Value == Guid.Empty) throw new ArgumentException("Source ID is required.", nameof(sourceId));
        if (revision <= 0) throw new ArgumentOutOfRangeException(nameof(revision));
        if (start < 0) throw new ArgumentOutOfRangeException(nameof(start));
        if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length));
        SourceId = sourceId;
        Revision = revision;
        Start = start;
        Length = length;
    }

    public string ExtractFrom(SourceRecord source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Id != SourceId || source.Revision != Revision)
            throw new InvalidOperationException("Source identity or revision does not match.");
        string text = source.Text;
        if (Start >= text.Length || Length > text.Length - Start)
            throw new ArgumentOutOfRangeException(nameof(source), "Source range is outside the source text.");
        int end = Start + Length;
        if ((Start > 0 && char.IsLowSurrogate(text[Start]) && char.IsHighSurrogate(text[Start - 1])) ||
            (end < text.Length && char.IsHighSurrogate(text[end - 1]) && char.IsLowSurrogate(text[end])))
            throw new ArgumentException("Source range splits a Unicode surrogate pair.", nameof(source));
        return text.Substring(Start, Length);
    }
}
