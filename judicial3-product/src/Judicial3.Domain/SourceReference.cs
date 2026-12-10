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
        // 終點守衛須含 end == text.Length：範圍恰收在完整 pair 的高代理項且其為文字末字時，
        // 舊版 (end < Length) 條件漏判，會回傳孤立高代理項（屬性測試發現）。
        if ((Start > 0 && char.IsLowSurrogate(text[Start]) && char.IsHighSurrogate(text[Start - 1])) ||
            (char.IsHighSurrogate(text[end - 1]) && (end == text.Length || char.IsLowSurrogate(text[end]))))
            throw new ArgumentException("Source range splits a Unicode surrogate pair.", nameof(source));
        return text.Substring(Start, Length);
    }
}
