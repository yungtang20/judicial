using Judicial3.Ai;
using Xunit;

namespace Judicial3.Ai.Tests;

// T03：整批中止守門——問句落庫前逐引文定位；任一引文在來源原文定位失敗，
// 整批拒絕（不寫半批）。重複片段綁首現（非錯誤）。
public sealed class QuestionReferencePolicyTests
{
    [Fact]
    public void AllQuotesLocatedYieldsReferences()
    {
        string source = "被害人李小明稱被告轉帳 500 元。";
        var quotes = new[] { "轉帳 500 元", "被害人" };
        var (refs, missing) = QuestionReferencePolicy.LocateQuotes(source, quotes);
        Assert.Empty(missing);
        Assert.Equal(2, refs!.Count);
        Assert.Equal("轉帳 500 元", source[refs[0].Start..(refs[0].Start + refs[0].Length)]);
        Assert.Equal("被害人", source[refs[1].Start..(refs[1].Start + refs[1].Length)]);
    }

    [Fact]
    public void UnlocatableQuoteAbortsTheWholeBatch()
    {
        string source = "此處存在一段文字。";
        var quotes = new[] { "存在", "不存在的引文" };
        var (refs, missing) = QuestionReferencePolicy.LocateQuotes(source, quotes);
        Assert.Single(missing);
        Assert.Equal("不存在的引文", missing[0]);
        // 整批中止：呼叫端以 missing 非空拒絕落庫，refs 不採信
        Assert.Null(refs);
    }

    [Fact]
    public void EmptyQuoteAbortsTheBatch()
    {
        string source = "任意來源。";
        var (refs, missing) = QuestionReferencePolicy.LocateQuotes(source, [""]);
        Assert.Single(missing);
        Assert.Null(refs);
    }

    [Fact]
    public void DuplicateQuotesBindFirstOccurrence()
    {
        string source = "轉帳 500 又轉帳 500。";
        var (refs, missing) = QuestionReferencePolicy.LocateQuotes(source, new[] { "轉帳 500", "轉帳 500" });
        Assert.Empty(missing);
        Assert.NotNull(refs);
        Assert.Equal(0, refs![0].Start);
        Assert.Equal(0, refs[1].Start); // 兩引同文 → 都綁首現（記錄在案）
    }
}
