using Judicial3.Domain;
using Judicial3.Storage;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>I-05：待查覆蓋不得憑空標示已回答/已足夠——存在性與同案守衛的迴歸測試。</summary>
public sealed class PendingCheckCoverageTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-PendingCheckTests-" + Guid.NewGuid().ToString("N"));
    private string Pathname => Path.Combine(directory, "cases.sqlite3");
    public PendingCheckCoverageTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-01-01T00:00:00+08:00");

    private (SourceStore Store, CaseId Id, Participant Participant, QuestionRecord Question, string CheckId) Seed()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Victim, []);
        var question = store.AddOpeningQuestion(id, participant.Id, "虛構第一題", "目的", [], Now);
        string checkId = store.AddPendingCheck(id, "待查事項", "ManualRule", Now);
        return (store, id, participant, question, checkId);
    }

    [Fact]
    public void AnsweredCoverageWithoutRecordedAnswerIsRejected()
    {
        var (store, _, _, question, checkId) = Seed();
        Assert.Throws<InvalidOperationException>(() =>
            store.AddPendingCheckCoverage(checkId, question.Id, answered: true, sufficient: false, Now));
    }

    [Fact]
    public void SufficientCoverageWithoutAnsweredIsRejected()
    {
        var (store, _, _, question, checkId) = Seed();
        Assert.Throws<InvalidOperationException>(() =>
            store.AddPendingCheckCoverage(checkId, question.Id, answered: false, sufficient: true, Now));
    }

    [Fact]
    public void AnsweredAndSufficientAfterRecordedAnswerSucceeds()
    {
        var (store, id, _, question, checkId) = Seed();
        store.ReviewQuestion(id, question.Id, approve: true); // 回答前須先人工確認問句（ContentStore 守衛）
        store.MarkQuestionAsked(id, question.Id, Now);
        store.RecordAnswer(id, question.Id, "虛構回答", Now);
        store.AddPendingCheckCoverage(checkId, question.Id, answered: true, sufficient: true, Now);
        var coverage = Assert.Single(store.ListPendingCheckCoverage(id));
        Assert.True(coverage.Answered);
        Assert.True(coverage.Sufficient);
    }

    [Fact]
    public void CrossCaseQuestionIsRejected()
    {
        var (store, _, _, _, checkId) = Seed();
        var otherId = CaseId.New();
        store.CreateCase(otherId, "他案");
        var otherParticipant = store.AddParticipant(otherId, "虛構乙", ParticipantRole.Victim, []);
        var otherQuestion = store.AddOpeningQuestion(otherId, otherParticipant.Id, "他案第一題", "目的", [], Now);
        Assert.Throws<InvalidOperationException>(() =>
            store.AddPendingCheckCoverage(checkId, otherQuestion.Id, answered: false, sufficient: false, Now));
    }

    [Fact]
    public void UnknownPendingCheckIsRejected()
    {
        var (store, _, _, question, _) = Seed();
        Assert.Throws<KeyNotFoundException>(() =>
            store.AddPendingCheckCoverage(Guid.NewGuid().ToString("D"), question.Id, answered: false, sufficient: false, Now));
    }
}
