using FsCheck;
using FsCheck.Fluent;
using Judicial3.Domain;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Domain.Tests;

/// <summary>
/// SourceReference 座標屬性（a1f51a33）：權杖邊界內的任意範圍必能精確取出原文；
/// 越界必 ArgumentOutOfRangeException；切斷 surrogate pair 必 ArgumentException。
/// </summary>
public sealed class SourceReferencePropertyTests
{
    private static readonly string[] Tokens = ["a", "甲", "😀", "xy", "。", "轉帳", "100"];
    private static readonly string[] BmpTokens = ["a", "甲", "xy", "。", "轉帳"];

    private static FsCheck.Gen<string[]> Units(int max, string[] pool) =>
        from arr in FluentGen.ArrayOf(FluentGen.Elements(pool))
        select arr.Take(max).ToArray();

    private static int[] Offsets(string[] units)
    {
        var offsets = new int[units.Length + 1];
        for (int i = 0; i < units.Length; i++)
            offsets[i + 1] = offsets[i] + units[i].Length;
        return offsets;
    }

    [Fact]
    public void TokenBoundaryRangesExtractExactly()
    {
        var gen =
            from units0 in Units(10, Tokens)
            from ia in FluentGen.Choose(0, 10)
            from ib in FluentGen.Choose(0, 10)
            select (units0.Length == 0 ? new[] { "甲" } : units0, ia, ib);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (units, ia, ib) = data;
            string text = string.Concat(units);
            int[] offsets = Offsets(units);
            int a = ia % (units.Length + 1);
            int b = ib % (units.Length + 1);
            int lo = Math.Min(a, b);
            int hi = Math.Max(a, b);
            if (hi == lo)
                (lo, hi) = (0, units.Length);
            var source = new SourceRecord(SourceId.New(), text, 1, DateTimeOffset.UtcNow);
            var reference = new SourceReference(source.Id, 1, offsets[lo], offsets[hi] - offsets[lo]);
            return reference.ExtractFrom(source) == text.Substring(offsets[lo], offsets[hi] - offsets[lo]);
        }));
    }

    [Fact]
    public void OutOfRangeCoordinatesAreAlwaysRejected()
    {
        var gen =
            from units in Units(8, BmpTokens)
            from extra in FluentGen.Choose(0, 5)
            select (units, extra);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (units, extra) = data;
            string text = string.Concat(units);
            var source = new SourceRecord(SourceId.New(), text, 1, DateTimeOffset.UtcNow);
            var reference = new SourceReference(source.Id, 1, text.Length + extra, 1);
            try
            {
                reference.ExtractFrom(source);
                return false;
            }
            catch (ArgumentOutOfRangeException)
            {
                return true;
            }
        }));
    }

    [Fact]
    public void SurrogateSplittingCoordinatesAreAlwaysRejected()
    {
        var gen =
            from pre in Units(5, BmpTokens)
            from suf in Units(5, BmpTokens)
            from variant in FluentGen.Choose(0, 1)
            select (string.Concat(pre) + "😀" + string.Concat(suf), string.Concat(pre).Length, variant);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (text, astralStart, variant) = data;
            var source = new SourceRecord(SourceId.New(), text, 1, DateTimeOffset.UtcNow);
            // variant 0：起點切在 pair 內（低代理項）；variant 1：終點切在 pair 內（長度 1 只含高代理項）。
            var reference = variant == 0
                ? new SourceReference(source.Id, 1, astralStart + 1, 1)
                : new SourceReference(source.Id, 1, astralStart, 1);
            try
            {
                reference.ExtractFrom(source);
                return false;
            }
            catch (ArgumentException)
            {
                return true;
            }
        }));
    }
}
