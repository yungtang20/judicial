using Judicial3.Privacy;
using Xunit;

namespace Judicial3.Privacy.Tests;

public sealed class PseudonymizerTests
{
    private static readonly Guid Case = Guid.NewGuid();

    [Fact]
    public void SamePersonKeepsOneTokenAndRestoreIsByteIdentical()
    {
        var p = new Pseudonymizer(Case);
        string original = "陳小明說他轉帳給陳小明。";
        var spans = new[] { new SensitiveSpan(0, 3, "person-a"), new SensitiveSpan(8, 3, "person-a") };
        var payload = p.Sanitize(original, spans);
        var context = p.BuildContext();
        Assert.Equal(2, payload.Text.Split("[P-").Length - 1);
        Assert.Equal(payload.Text.Split("[P-")[1].Split(']')[0], payload.Text.Split("[P-")[2].Split(']')[0]);
        Assert.DoesNotContain("陳小明", payload.Text);
        Assert.Equal(original, p.Restore(payload.Text, context));
    }

    [Fact]
    public void DifferentSpellingsOfSameEntityCannotSilentlyCorruptRestoredText()
    {
        var p = new Pseudonymizer(Case);
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("陳小明又叫阿明", [
            new SensitiveSpan(0, 3, "person-a"), new SensitiveSpan(5, 2, "person-a")]));
        Assert.Empty(p.BuildContext().Mapping);

        var original = p.Sanitize("陳小明報案", [new SensitiveSpan(0, 3, "person-a")]);
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("阿明到場", [new SensitiveSpan(0, 2, "person-a")]));
        Assert.Equal("陳小明報案", p.Restore(original.Text, p.BuildContext()));
    }

    [Fact]
    public void DifferentPeopleNeverShareToken()
    {
        var p = new Pseudonymizer(Case);
        var payload = p.Sanitize("甲與乙見面", [new SensitiveSpan(0, 1, "person-a"), new SensitiveSpan(3, 1, "person-b")]);
        var context = p.BuildContext();
        var tokens = context.Mapping.Values.Select(t => t.Token).ToArray();
        Assert.Equal(2, tokens.Distinct().Count());
        Assert.Equal("甲與乙見面", p.Restore(payload.Text, context));
    }

    [Fact]
    public void SameSpanClaimedByTwoEntitiesIsRejected()
    {
        var p = new Pseudonymizer(Case);
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("王大明", [new SensitiveSpan(0, 3, "a"), new SensitiveSpan(0, 3, "b")]));
    }

    [Fact]
    public void OverlappingOutOfRangeAndSurrogateSplittingSpansAreRejected()
    {
        var p = new Pseudonymizer(Case);
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("abcdef", [new SensitiveSpan(1, 3, "a"), new SensitiveSpan(2, 3, "b")]));
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("abc", [new SensitiveSpan(1, 5, "a")]));
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("a😀b", [new SensitiveSpan(1, 1, "a")]));
        Assert.Throws<PseudonymizationException>(() => p.Sanitize("a😀b", [new SensitiveSpan(2, 1, "a")]));
    }

    [Fact]
    public void UnknownTamperedAndCrossCaseTokensAreBlocked()
    {
        var p = new Pseudonymizer(Case);
        var payload = p.Sanitize("林小華報案", [new SensitiveSpan(0, 3, "victim")]);
        var context = p.BuildContext();
        Assert.Throws<UnknownTokenException>(() => p.Restore("[P-AAAAAAAAAAAAAAAAAAAAAAAAAA]報案", context));
        var tampered = payload.Text.Replace("[P-", "[p-");
        Assert.Throws<UnknownTokenException>(() => p.Restore(tampered + "[P-AAAAAAAAAAAAAAAAAAAAAAAAAA]", context));
        var other = new Pseudonymizer(Guid.NewGuid());
        Assert.Throws<UnknownTokenException>(() => other.Restore(payload.Text, other.BuildContext()));
    }

    [Fact]
    public void UnicodeTextRoundTripsExactly()
    {
        var p = new Pseudonymizer(Case);
        string original = "被害人王😀明（外號「大頭」）於民國115年1月1日報案。";
        var payload = p.Sanitize(original, [new SensitiveSpan(3, 4, "victim")]);
        Assert.Equal(original, p.Restore(payload.Text, p.BuildContext()));
        Assert.Contains("[P-", payload.Text);
    }
}
