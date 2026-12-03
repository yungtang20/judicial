using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// 票 03 F-03：來源修訂後問句轉 STALE 的契約。
/// 反向驗收依據票 07 九列矩陣（.audit/ticket07-head-rerun-20261112b/probe-f03.txt）：
/// 修復前 F3-1／F3-2／F3-3 為 FAIL（Draft／Confirmed 不轉 Stale）、A6 為 Confirmed→Stale 被拒。
/// </summary>
public sealed class QuestionStaleTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-QuestionStaleTests-" + Guid.NewGuid().ToString("N"));
    public QuestionStaleTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");

    private static SourceReference Ref(SourceRecord source) =>
        new(source.Id, source.Revision, 0, Math.Min(4, source.Text.Length));

    [Fact]
    public void SourceRevisionMarksDraftAndConfirmedLinkedQuestionsStale()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var opening = store.AddOpeningQuestion(id, participant.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [], DateTimeOffset.UtcNow);
        store.ReviewQuestion(id, opening.Id, true);
        store.MarkQuestionAsked(id, opening.Id, DateTimeOffset.UtcNow, participant.Id);

        var draft = store.AddQuestion(id, participant.Id, null, "草稿問句：你何時在場？", "釐清在場", [Ref(source)]);
        var confirmedNoAnswer = store.AddQuestion(id, participant.Id, null, "已確認問句：交付細節？", "釐清交付", [Ref(source)]);
        store.ReviewQuestion(id, confirmedNoAnswer.Id, true);
        var confirmedWithAnswer = store.AddQuestion(id, participant.Id, null, "有回答問句：金額？", "釐清金額", [Ref(source)]);
        store.ReviewQuestion(id, confirmedWithAnswer.Id, true);
        store.MarkQuestionAsked(id, confirmedWithAnswer.Id, DateTimeOffset.UtcNow, participant.Id);
        store.RecordAnswer(id, confirmedWithAnswer.Id, "新台幣一萬元", DateTimeOffset.UtcNow);

        store.AppendSource(id, 1, "補充虛構來源", DateTimeOffset.UtcNow);

        var questions = store.ListQuestions(id);
        Assert.Equal(DraftState.Stale, questions.Single(q => q.Id == draft.Id).Review);
        Assert.Equal(DraftState.Stale, questions.Single(q => q.Id == confirmedNoAnswer.Id).Review);
        Assert.Equal(DraftState.Stale, questions.Single(q => q.Id == confirmedWithAnswer.Id).Review);
        // 回答歷史保留（規格：標 Stale 不得刪除既有回答）。
        Assert.Equal("新台幣一萬元", Assert.Single(store.ListAnswers(id)).Text);
    }

    [Fact]
    public void UnlinkedQuestionsAreNotMarkedStaleBySourceRevision()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var unlinked = store.AddQuestion(id, participant.Id, null, "無來源連結問句", "釐清程序", []);
        store.ReviewQuestion(id, unlinked.Id, true);

        store.AppendSource(id, 1, "補充虛構來源", DateTimeOffset.UtcNow);

        Assert.Equal(DraftState.Confirmed, Assert.Single(store.ListQuestions(id)).Review);
    }

    [Fact]
    public void ConfirmedQuestionCanTransitionToStaleButStaleCannotBeConfirmedDirectly()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var question = store.AddQuestion(id, participant.Id, null, "虛構問句", "釐清事實", [Ref(source)]);
        store.ReviewQuestion(id, question.Id, true);

        // 修復點（票 07 probe A6）：Confirmed → Stale 直接 SQL 必須被允許。
        using (var connection = OpenRaw())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"UPDATE question SET review = 'Stale' WHERE id = '{question.Id.Value.ToString("D")}'";
            Assert.Equal(1, command.ExecuteNonQuery());
        }

        // Stale 不得直接轉回 Confirmed（規格：不得 Stale → Confirmed）。
        using (var connection = OpenRaw())
        using (var command = connection.CreateCommand())
        {
            command.CommandText = $"UPDATE question SET review = 'Confirmed' WHERE id = '{question.Id.Value.ToString("D")}'";
            Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());
        }
    }

    [Fact]
    public void Migrate8To9RelaxesReviewTransitionOnExistingDatabase()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源文字內容", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var question = store.AddQuestion(id, participant.Id, null, "虛構問句", "釐清事實", [Ref(source)]);
        store.ReviewQuestion(id, question.Id, true);
        // 回寫成 v8 外觀（不移除 trigger——舊資料庫的 trigger 由 Migrate8To9 重建）。
        using (var downgrade = OpenRaw())
            Execute(downgrade, "PRAGMA user_version = 8");

        var reopened = SourceStore.OpenExisting(Pathname);
        using var connection = OpenRaw();
        using var version = connection.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        Assert.Equal(19L, (long)version.ExecuteScalar()!);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v8-*.bak"));

        // 遷移後 Confirmed → Stale 可執行（trigger 已被 v9 重建）。
        using (var upgrade = OpenRaw())
        using (var command = upgrade.CreateCommand())
        {
            command.CommandText = $"UPDATE question SET review = 'Stale' WHERE id = '{question.Id.Value.ToString("D")}'";
            Assert.Equal(1, command.ExecuteNonQuery());
        }
        Assert.Equal(DraftState.Stale, Assert.Single(reopened.ListQuestions(id)).Review);
    }

    private SqliteConnection OpenRaw()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
