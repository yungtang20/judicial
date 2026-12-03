namespace Judicial3.Ai;

/// <summary>
/// 逐字引文定位（T03）：純文字運算，Ordinal、char 安全（surrogate 成對比對）。
/// 重複片段綁**首現**（記錄在案，非錯誤）；找不到／空引文回報未找到，由呼叫端決定整批中止。
/// </summary>
public static class QuoteLocator
{
    /// <param name="haystack">原始文字（來源原文空間）。</param>
    /// <param name="needle">逐字引文；空串視為未找到。</param>
    /// <returns>(是否找到, 起點, 長度)；未找到時後兩項為 0。</returns>
    public static (bool Found, int Start, int Length) Locate(string haystack, string needle)
    {
        ArgumentNullException.ThrowIfNull(haystack);
        ArgumentNullException.ThrowIfNull(needle);
        if (needle.Length == 0) return (false, 0, 0);
        int start = haystack.IndexOf(needle, StringComparison.Ordinal);
        return start < 0 ? (false, 0, 0) : (true, start, needle.Length);
    }
}
