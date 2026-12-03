using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// 領域反例（全虛構資料）：跨案件 ID、錯誤 revision、STALE 定稿、未經驗證內容成為事實、
/// 已登錄內容改寫或刪除（F-2、R-03、R-12）。
/// </summary>
public sealed class NegativeContractTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-NegativeTests-" + Guid.NewGuid().ToString("N"));
    public NegativeContractTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");

    [Fact]
    public void CrossCaseIdentifiersAreRejectedEverywhere()
    {
        var store = SourceStore.CreateNew(Pathname);
        var first = CaseId.New();
        var second = CaseId.New();
        store.CreateCase(first, "虛構甲案");
        store.CreateCase(second, "虛構乙案");
        var firstSource = store.AppendSource(first, 0, "甲案虛構來源", DateTimeOffset.UtcNow);
        var secondSource = store.AppendSource(second, 0, "乙案虛構來源", DateTimeOffset.UtcNow);
        var firstVictim = store.AddParticipant(first, "甲案虛構被害人", ParticipantRole.Victim, []);
        var secondSuspect = store.AddParticipant(second, "乙案虛構涉嫌人", ParticipantRole.Suspect, []);
        var foreignReference = new SourceReference(secondSource.Id, secondSource.Revision, 0, 2);

        Assert.Throws<KeyNotFoundException>(() => store.AddFact(first, "甲的虛構事實", FactConfidence.Unknown, [foreignReference]));
        Assert.Throws<KeyNotFoundException>(() => store.AddQuestion(first, firstVictim.Id, null, "甲的虛構問句", "釐清事實", [foreignReference]));
        Assert.Throws<InvalidOperationException>(() => store.AddQuestion(first, secondSuspect.Id, null, "跨案問句", "釐清事實", []));
        Assert.Empty(store.ListFacts(first));
        Assert.Empty(store.ListQuestions(first));

        var question = store.AddQuestion(first, firstVictim.Id, null, "有效的虛構問句", "釐清事實", [new SourceReference(firstSource.Id, firstSource.Revision, 0, 2)]);
        Assert.Throws<InvalidOperationException>(() => store.ReviewQuestion(second, question.Id, true));
        Assert.Throws<KeyNotFoundException>(() => store.RecordAnswer(second, question.Id, "乙案回答", DateTimeOffset.UtcNow));
        Assert.Equal(DraftState.Draft, Assert.Single(store.ListQuestions(first)).Review);
        Assert.Empty(store.ListAnswers(second));

        var version = store.AddDocumentVersion(first, DocumentSlot.Transfer, "移送書.pdf", "0A", 10);
        Assert.Throws<InvalidOperationException>(() => store.ActivateDocumentVersion(second, version.Id));
        Assert.Empty(store.ListDocumentVersions(second));

        var brief = store.AddBrief(first, DocumentSlot.Acceptance, firstSource.Revision, [new BriefSection(0, "一、案由", "虛構內容", [])]);
        Assert.Throws<InvalidOperationException>(() => store.ReviewBrief(second, brief.Id, DraftState.Confirmed));
        Assert.Equal(DraftState.Draft, Assert.Single(store.ListBriefs(first)).State);
    }

    [Fact]
    public void UnverifiedContentCannotBecomeAFact()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "甲說：轉帳100元。", DateTimeOffset.UtcNow);

        Assert.Throws<ArgumentException>(() => store.AddFact(id, "沒有來源的虛構事實", FactConfidence.Unknown, []));
        Assert.Throws<KeyNotFoundException>(() => store.AddFact(id, "捏造來源的虛構事實", FactConfidence.Unknown, [new SourceReference(SourceId.New(), 1, 0, 2)]));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.AddFact(id, "超出範圍的虛構事實", FactConfidence.Unknown, [new SourceReference(source.Id, source.Revision, 0, 100)]));
        Assert.Throws<InvalidOperationException>(() => store.AddFact(id, "錯誤版本的虛構事實", FactConfidence.Unknown, [new SourceReference(source.Id, source.Revision + 1, 0, 2)]));
        Assert.Empty(store.ListFacts(id));

        store.AddFact(id, "逐字引用的虛構事實", FactConfidence.Corroborated, [new SourceReference(source.Id, source.Revision, 3, 6)]);
        Assert.Equal("轉帳100元", store.VerifySourceQuote(id, source.Id, source.Revision, 3, 6));
        Assert.Single(store.ListFacts(id));
    }

    [Fact]
    public void StaleDraftsAndWrongRevisionsCannotProduceDocuments()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "原始虛構來源", DateTimeOffset.UtcNow);
        var draft = store.AddAnalysisDraft(id, "虛構分析草稿", source.Revision);
        var brief = store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, [new BriefSection(0, "一、案由", "虛構內容", [])]);
        store.AppendSource(id, 1, "補充虛構來源", DateTimeOffset.UtcNow);

        Assert.Equal(DraftState.Stale, Assert.Single(store.ReadAnalysisDrafts(id)).State);
        Assert.Throws<InvalidOperationException>(() => store.ReviewAnalysis(id, draft.Id, true));
        Assert.Throws<InvalidOperationException>(() => store.ReviewBrief(id, brief.Id, DraftState.Confirmed));
        Assert.Throws<InvalidOperationException>(() => store.AddBrief(id, DocumentSlot.Acceptance, 1, [new BriefSection(0, "一、案由", "虛構內容", [])]));
        Assert.Throws<InvalidOperationException>(() => store.AddBrief(id, DocumentSlot.Acceptance, 999, [new BriefSection(0, "一、案由", "虛構內容", [])]));
        Assert.Equal(DraftState.Draft, Assert.Single(store.ListBriefs(id)).State);
        Assert.Equal(1, Assert.Single(store.ListBriefs(id)).SourceRevision);
        Assert.Empty(store.ListDocumentVersions(id));
    }

    [Fact]
    public void RecordedContentCannotBeRewrittenOrDeletedInTheDatabase()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字", DateTimeOffset.UtcNow);
        var victim = store.AddParticipant(id, "虛構被害人", ParticipantRole.Victim, []);
        var question = store.AddOpeningQuestion(id, victim.Id, "虛構問句", "釐清事實", [], DateTimeOffset.UtcNow);
        store.ReviewQuestion(id, question.Id, true);
        store.MarkQuestionAsked(id, question.Id, DateTimeOffset.UtcNow, victim.Id);
        store.RecordAnswer(id, question.Id, "虛構回答", DateTimeOffset.UtcNow, victim.Id);
        store.AddFact(id, "虛構事實", FactConfidence.Unknown, [new SourceReference(source.Id, source.Revision, 0, 2)]);
        store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, [new BriefSection(0, "一、案由", "虛構內容", [])]);
        store.AddDocumentVersion(id, DocumentSlot.Acceptance, "虛構.docx", "0A", 10);

        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        foreach (string statement in new[]
        {
            "UPDATE source_record SET content = '改寫'",
            "DELETE FROM source_record",
            "UPDATE question SET content = '改寫'",
            "UPDATE question SET review = 'Draft'",
            "DELETE FROM question",
            "UPDATE answer_record SET content = '改寫'",
            "DELETE FROM answer_record",
            "UPDATE brief_section SET content = '改寫'",
            "DELETE FROM brief",
            "UPDATE document_version SET file_name = '改寫.docx'",
            "DELETE FROM document_version",
        })
        {
            using var command = connection.CreateCommand();
            command.CommandText = statement;
            Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        }

        Assert.Equal("虛構來源文字", Assert.Single(store.ReadSources(id)).Text);
        Assert.Equal("虛構問句", Assert.Single(store.ListQuestions(id)).Text);
        Assert.Equal("虛構回答", Assert.Single(store.ListAnswers(id)).Text);
        Assert.Equal(DraftState.Confirmed, Assert.Single(store.ListQuestions(id)).Review);
    }

    [Fact]
    public void RepeatedReviewDecisionsAreRejected()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字", DateTimeOffset.UtcNow);
        var victim = store.AddParticipant(id, "虛構被害人", ParticipantRole.Victim, []);
        var draft = store.AddAnalysisDraft(id, "虛構分析草稿", source.Revision);
        var brief = store.AddBrief(id, DocumentSlot.Acceptance, source.Revision, [new BriefSection(0, "一、案由", "虛構內容", [])]);
        var question = store.AddQuestion(id, victim.Id, null, "虛構問句", "釐清事實", []);

        store.ReviewAnalysis(id, draft.Id, approve: true);
        store.ReviewBrief(id, brief.Id, DraftState.Confirmed);
        store.ReviewQuestion(id, question.Id, approve: true);

        Assert.Throws<InvalidOperationException>(() => store.ReviewAnalysis(id, draft.Id, approve: true));
        Assert.Throws<InvalidOperationException>(() => store.ReviewAnalysis(id, draft.Id, approve: false));
        Assert.Throws<InvalidOperationException>(() => store.ReviewBrief(id, brief.Id, DraftState.Confirmed));
        Assert.Throws<InvalidOperationException>(() => store.ReviewBrief(id, brief.Id, DraftState.Rejected));
        Assert.Throws<InvalidOperationException>(() => store.ReviewQuestion(id, question.Id, approve: true));
        Assert.Equal(DraftState.Confirmed, Assert.Single(store.ReadAnalysisDrafts(id)).State);
        Assert.Equal(DraftState.Confirmed, Assert.Single(store.ListBriefs(id)).State);
        Assert.Equal(DraftState.Confirmed, Assert.Single(store.ListQuestions(id)).Review);
    }
}
