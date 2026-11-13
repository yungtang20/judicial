using Judicial3.Domain;
using Judicial3.Storage;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class QuoteVerificationTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-QuoteTests-" + Guid.NewGuid().ToString("N"));
    public QuoteVerificationTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");

    [Fact]
    public void QuoteExtractsTheExactOriginalTextAfterReopen()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "甲說：匯款100元給陌生人。", DateTimeOffset.UtcNow);
        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.Equal("匯款100元給陌生人", reopened.VerifySourceQuote(id, source.Id, source.Revision, 3, 10));
    }

    [Fact]
    public void QuoteFromAnotherCaseIsRejectedAndNeverGuessed()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        var other = CaseId.New();
        store.CreateCase(id, "甲案");
        store.CreateCase(other, "乙案");
        var foreign = store.AppendSource(other, 0, "乙案的虛構來源", DateTimeOffset.UtcNow);
        Assert.Throws<KeyNotFoundException>(() => store.VerifySourceQuote(id, foreign.Id, foreign.Revision, 0, 2));
    }

    [Fact]
    public void QuoteWithWrongRevisionOrWrongRangeIsRejected()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "原始虛構來源", DateTimeOffset.UtcNow);
        store.AppendSource(id, 1, "補充虛構來源", DateTimeOffset.UtcNow);
        Assert.Throws<InvalidOperationException>(() => store.VerifySourceQuote(id, source.Id, 2, 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.VerifySourceQuote(id, source.Id, source.Revision, 0, 7));
    }
}
