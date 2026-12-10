using FsCheck;
using FsCheck.Fluent;
using Judicial3.Privacy;
using Xunit;
using FluentGen = FsCheck.Fluent.Gen;

namespace Judicial3.Privacy.Tests;

/// <summary>
/// 已修 Bug 的屬性化（2026-12-11）：以生成器覆蓋任意間隔文字與任意 CJK 人名片段，
/// 取代單一範例。對應修復：7be29bd6（假名化改用穩定 participant GUID）、
/// de1f2886（一實體多原文時拒絕還原，現擴為命名生成空間）。
/// </summary>
public sealed class PseudonymizerPropertyTests
{
    private static readonly char[] FillerChars = "abXY01、。 ".ToCharArray();

    private static FsCheck.Gen<string> Filler() =>
        from arr in FluentGen.ArrayOf(FluentGen.Elements(FillerChars))
        select new string(arr.Take(10).ToArray());

    private static FsCheck.Gen<char> NameChar() =>
        FluentGen.Choose(0x4E00, 0x9FA5).Select(i => (char)i);

    private static FsCheck.Gen<(string, string, string, char, char)> CaseData() =>
        from pre in Filler()
        from mid in Filler()
        from suf in Filler()
        from a in NameChar()
        from b in NameChar()
        select (pre, mid, suf, a, b == a ? (char)(a + 1) : b);

    [Fact]
    public void RoundtripIsIdentityAndOriginalsNeverLeak()
    {
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(CaseData()), data =>
        {
            var (pre, mid, suf, a, b) = data;
            string nameA = new string(a, 3);
            string nameB = new string(b, 2);
            string text = pre + nameA + mid + nameB + suf + nameA;
            var spans = new[]
            {
                new SensitiveSpan(pre.Length, 3, "person-a"),
                new SensitiveSpan(pre.Length + 3 + mid.Length, 2, "person-b"),
                new SensitiveSpan(text.Length - 3, 3, "person-a"),
            };
            var p = new Pseudonymizer(Guid.NewGuid());
            string sanitized = p.Sanitize(text, spans).Text;
            var context = p.BuildContext();
            bool roundtrip = p.Restore(sanitized, context) == text;
            bool noLeak = !sanitized.Contains(nameA, StringComparison.Ordinal)
                && !sanitized.Contains(nameB, StringComparison.Ordinal);
            bool distinctTokens = context.Mapping.Values.Select(t => t.Token).Distinct().Count() == 2;
            return roundtrip && noLeak && distinctTokens;
        }));
    }

    [Fact]
    public void SameEntityWithDifferentOriginalsIsAlwaysRejected()
    {
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(CaseData()), data =>
        {
            var (pre, mid, suf, a, b) = data;
            string text = pre + new string(a, 3) + mid + new string(b, 2) + suf;
            var p = new Pseudonymizer(Guid.NewGuid());
            try
            {
                p.Sanitize(text, [
                    new SensitiveSpan(pre.Length, 3, "person-a"),
                    new SensitiveSpan(pre.Length + 3 + mid.Length, 2, "person-a")]);
                return false;
            }
            catch (PseudonymizationException)
            {
                return true;
            }
        }));
    }

    [Fact]
    public void CrossCaseRestoreIsAlwaysRejected()
    {
        Check.QuickThrowOnFailure(Prop.ForAll(Arb.ToArbitrary(CaseData()), data =>
        {
            var (pre, mid, suf, a, ignored) = data;
            string text = pre + new string(a, 3) + suf;
            var p = new Pseudonymizer(Guid.NewGuid());
            var payload = p.Sanitize(text, [new SensitiveSpan(pre.Length, 3, "person-a")]);
            var other = new Pseudonymizer(Guid.NewGuid());
            try
            {
                other.Restore(payload.Text, other.BuildContext());
                return false;
            }
            catch (UnknownTokenException)
            {
                return true;
            }
        }));
    }
}
