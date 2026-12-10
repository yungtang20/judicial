using FsCheck;
using FsCheck.Fluent;
using Judicial3.Ai;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Ai.Tests;

/// <summary>
/// QuoteLocator 座標屬性（對應 a1f51a33 引文座標精確修復）：任意權杖文字與任意引文片段，
/// Locate 必須回首現位置且子串逐字相等；空引文恆 (false,0,0)。
/// </summary>
public sealed class QuoteLocatorPropertyTests
{
    private static readonly string[] Tokens = ["a", "甲", "😀", "xy", "。", "12", "轉帳"];

    private static FsCheck.Gen<string> Text(int maxTokens) =>
        from arr in FluentGen.ArrayOf(FluentGen.Elements(Tokens))
        select string.Concat(arr.Take(maxTokens));

    [Fact]
    public void LocateReturnsFirstOccurrenceForAnyNeedle()
    {
        var gen =
            from haystack in Text(14)
            from needle in Text(4)
            select (haystack, needle);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (haystack, needle) = data;
            var (found, start, length) = QuoteLocator.Locate(haystack, needle);
            if (needle.Length == 0)
                return !found && start == 0 && length == 0;
            int expectedStart = haystack.IndexOf(needle, StringComparison.Ordinal);
            if (expectedStart < 0)
                return !found && start == 0 && length == 0;
            return found
                && start == expectedStart
                && length == needle.Length
                && haystack.Substring(start, length) == needle;
        }));
    }
}
