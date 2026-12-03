
namespace Judicial3.Ai;

/// <summary>
/// 問句落庫前的逐字引文定位守門（T03）：每一段 basisQuotes 必須能在來源原文定位；
/// 任一引文定位失敗（含空引文）→ 整批中止，呼叫端拒絕落庫，不寫半批。
/// 重複片段綁**首現**（記錄在案，非錯誤）。Ordinal、char 安全。
/// </summary>
public static class QuestionReferencePolicy
{
    /// <summary>
    /// 在 <paramref name="sourceText"/>（來源原文空間）逐段定位引文。
    /// </summary>
    /// <returns>
    /// 全部定位成功：(逐段 (Start,Length) 清單, 空 missing)；
    /// 任一失敗：(null, 失敗引文清單)——呼叫端見 missing 非空即整批中止。
    /// </returns>
    public static (List<(int Start, int Length)>? References, List<string> Missing) LocateQuotes(
        string sourceText, IReadOnlyList<string> quotes)
    {
        ArgumentNullException.ThrowIfNull(sourceText);
        ArgumentNullException.ThrowIfNull(quotes);

        var references = new List<(int, int)>(quotes.Count);
        var missing = new List<string>();
        foreach (string quote in quotes)
        {
            var (found, start, length) = QuoteLocator.Locate(sourceText, quote);
            if (!found)
            {
                missing.Add(quote);
                continue;
            }
            references.Add((start, length));
        }
        return missing.Count > 0 ? (null, missing) : (references, missing);
    }
}
