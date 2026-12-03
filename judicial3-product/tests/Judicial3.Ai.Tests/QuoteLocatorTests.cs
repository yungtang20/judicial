using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

// T03：逐字引文定位＝純文字運算（Ordinal、首現、char-safe）；
// 找不到／空引文回報未找到，由呼叫端決定整批中止。
public sealed class QuoteLocatorTests
{
    [Fact]
    public void LocatesUniqueSubstringAtItsOrdinalOffset()
    {
        var (found, start, length) = QuoteLocator.Locate("李小明轉帳 500 元。", "轉帳 500");
        Assert.True(found);
        Assert.Equal(3, start);
        Assert.Equal(6, length); // 轉、帳、空白、5、0、0
    }

    [Fact]
    public void DuplicateSubstringBindsToFirstOccurrence()
    {
        var text = "轉帳 500，又轉帳 500。";
        var (found, start, length) = QuoteLocator.Locate(text, "轉帳 500");
        Assert.True(found);
        Assert.Equal(8, text.IndexOf("轉帳 500", 1, StringComparison.Ordinal));
        Assert.Equal("轉帳 500".Length, length);
        // 第二處在 8（，又 佔 2 char）；首現規則只回報 0。
    }

    [Fact]
    public void SurrogateAndCjkAreCharSafe()
    {
        var text = "被害人王😀明報案。";
        var (found, start, length) = QuoteLocator.Locate(text, "王😀明");
        Assert.True(found);
        Assert.Equal("被害人".Length, start);
        Assert.Equal("王😀明".Length, length); // 😀 佔 2 char，整段一起比對
    }

    [Fact]
    public void NotFoundIsReported()
    {
        var (found, start, length) = QuoteLocator.Locate("只有這些字。", "不存在的引文");
        Assert.False(found);
        Assert.Equal(0, start);
        Assert.Equal(0, length);
    }

    [Fact]
    public void EmptyQuoteIsNotFound()
    {
        var (found, _, _) = QuoteLocator.Locate("任意文字", "");
        Assert.False(found);
    }
}
