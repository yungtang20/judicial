using Judicial3.Domain;
using Xunit;

namespace Judicial3.Domain.Tests;

public sealed class SourceReferenceTests
{
    [Fact]
    public void ExactRangeCanBeVerifiedAgainstItsOriginalSource()
    {
        var source = new SourceRecord(SourceId.New(), "甲說：轉帳100元。", 1, DateTimeOffset.UtcNow);
        var reference = new SourceReference(source.Id, 1, 3, 6);
        Assert.Equal("轉帳100元", reference.ExtractFrom(source));
    }

    [Fact]
    public void DifferentSourceOrRevisionCannotBeUsedAsEvidence()
    {
        var source = new SourceRecord(SourceId.New(), "虛構陳述", 1, DateTimeOffset.UtcNow);
        var reference = new SourceReference(source.Id, 1, 0, 2);
        Assert.Throws<InvalidOperationException>(() => reference.ExtractFrom(source with { Id = SourceId.New() }));
        Assert.Throws<InvalidOperationException>(() => reference.ExtractFrom(source with { Revision = 2 }));
    }

    [Fact]
    public void OutOfRangeAndSplitUnicodeAreRejected()
    {
        var source = new SourceRecord(SourceId.New(), "甲😀乙", 1, DateTimeOffset.UtcNow);
        Assert.Throws<ArgumentOutOfRangeException>(() => new SourceReference(source.Id, 1, 3, 2).ExtractFrom(source));
        Assert.Throws<ArgumentException>(() => new SourceReference(source.Id, 1, 1, 1).ExtractFrom(source));
        Assert.Throws<ArgumentException>(() => new SourceReference(source.Id, 1, 2, 1).ExtractFrom(source));
        Assert.Equal("😀", new SourceReference(source.Id, 1, 1, 2).ExtractFrom(source));
    }
}
