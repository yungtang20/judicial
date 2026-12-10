using Judicial3.Application;
using Judicial3.Domain;
using Judicial3.Storage;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>I-12：問句中繼資料整批單一交易——任一筆失敗整批回滾，不留半套 meta。</summary>
public sealed class QuestionMetaBatchTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-MetaBatchTests-" + Guid.NewGuid().ToString("N"));
    private string Pathname => Path.Combine(directory, "cases.sqlite3");
    public QuestionMetaBatchTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-01-01T00:00:00+08:00");

    private static QuestionMetaWrite Entry(Guid questionId) =>
        new(questionId, "Draft", 1, null, "要件X", null, null, null, "UNRESOLVED", false, Now);

    [Fact]
    public void BatchWithOneInvalidEntryRollsBackEverything()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Victim, []);
        var first = store.AddQuestion(id, participant.Id, null, "第一題", "目的", []);

        Assert.Throws<InvalidOperationException>(() =>
            store.SaveQuestionMetaBatch(id, [Entry(first.Id.Value), Entry(Guid.NewGuid())]));

        Assert.Null(store.ReadQuestionMeta(first.Id));
    }

    [Fact]
    public void ValidBatchPersistsAllEntries()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Victim, []);
        var first = store.AddQuestion(id, participant.Id, null, "第一題", "目的", []);
        var second = store.AddQuestion(id, participant.Id, null, "第二題", "目的", []);

        store.SaveQuestionMetaBatch(id, [Entry(first.Id.Value), Entry(second.Id.Value)]);

        Assert.NotNull(store.ReadQuestionMeta(first.Id));
        Assert.NotNull(store.ReadQuestionMeta(second.Id));
        Assert.Equal(2, store.ReadAllQuestionMeta(id).Count);
    }
}
