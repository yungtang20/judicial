using Judicial3.Ai;
using Judicial3.Domain;

namespace Judicial3.Composition;

/// <summary>把還原後的逐字引文綁定到實際來源與版本；重複引文依來源順序綁首現。</summary>
public static class SourceQuoteLocator
{
    public static SourceReference? Locate(IEnumerable<SourceRecord> sources, string quote)
    {
        ArgumentNullException.ThrowIfNull(sources);
        ArgumentNullException.ThrowIfNull(quote);
        foreach (SourceRecord source in sources)
        {
            var (found, start, length) = QuoteLocator.Locate(source.Text, quote);
            if (found) return new SourceReference(source.Id, source.Revision, start, length);
        }
        return null;
    }
}
