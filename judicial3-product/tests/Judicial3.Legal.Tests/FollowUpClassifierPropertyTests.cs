using FsCheck;
using FsCheck.Fluent;
using Judicial3.Legal.Interview;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Legal.Tests;

/// <summary>
/// FollowUp 分類變形不變屬性（對應 GAP-008/027 追問停止條件修復群）：
/// 任意插入可移除字元（空白與零寬字元，含詞內與兩端）不得改變 RightsGuard 判定與 Classify 結果；
/// 純可移除字元串恆 Empty。
/// </summary>
public sealed class FollowUpClassifierPropertyTests
{
    private static readonly char[] Removable = [' ', '\t', '\n', '\u3000', '\u200b', '\u200c', '\u200d', '\ufeff'];
    private static readonly string[] Samples =
        ["我要律師", "拒絕作證", "我不知道", "沒有錢", "今天下雨", "不確定", "否認了", "緘默權", ""];

    private static string Mutate(string baseText, int seed, int count)
    {
        var rng = new Random(seed);
        var chars = baseText.ToList();
        for (int i = 0; i < count; i++)
        {
            int at = rng.Next(chars.Count + 1);
            chars.Insert(at, Removable[rng.Next(Removable.Length)]);
        }
        return new string(chars.ToArray());
    }

    private static FsCheck.Gen<(string, int, int)> MutationGen() =>
        from baseText in FluentGen.Elements(Samples)
        from seed in FluentGen.Choose(0, 1_000_000)
        from count in FluentGen.Choose(0, 6)
        select (baseText, seed, count);

    [Fact]
    public void RemovableInsertionsNeverChangeClassification()
    {
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(MutationGen()), data =>
        {
            var (baseText, seed, count) = data;
            string mutated = Mutate(baseText, seed, count);
            return RightsGuard.PossibleRightsExercise(mutated) == RightsGuard.PossibleRightsExercise(baseText)
                && FollowUpAnswerClassifier.Classify(mutated) == FollowUpAnswerClassifier.Classify(baseText);
        }));
    }

    [Fact]
    public void RemovableInsertionsNeverHideRightsExercise()
    {
        var gen =
            from baseText in FluentGen.Elements(new[] { "我要律師", "拒絕作證", "緘默", "不要再問了" })
            from seed in FluentGen.Choose(0, 1_000_000)
            from count in FluentGen.Choose(0, 8)
            select (baseText, seed, count);

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), data =>
        {
            var (baseText, seed, count) = data;
            string mutated = Mutate(baseText, seed, count);
            return RightsGuard.PossibleRightsExercise(mutated)
                && FollowUpAnswerClassifier.Classify(mutated) == FollowUpAnswerClass.RightsExercise;
        }));
    }

    [Fact]
    public void RemovableOnlyStringsAreAlwaysEmpty()
    {
        var gen =
            from arr in FluentGen.ArrayOf(FluentGen.Elements(Removable))
            select new string(arr.Take(12).ToArray());

        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(gen), text =>
            FollowUpAnswerClassifier.Classify(text) == FollowUpAnswerClass.Empty));
    }
}
