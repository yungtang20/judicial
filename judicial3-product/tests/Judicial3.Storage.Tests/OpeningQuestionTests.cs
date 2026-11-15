using System.Globalization;
using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// 票 Core 03（舊票 04）：開放式第一題→手填答→關閉重開仍保存，以及 schema v13 的三態提出狀態與防線。
/// 全部為虛構資料；不含真實案件、AI 外送或法源核實。所有案例都在各自的暫存資料庫執行。
/// </summary>
public sealed class OpeningQuestionTests : IDisposable
{
    private static readonly DateTimeOffset Created = DateTimeOffset.Parse("2026-11-15T09:00:00+08:00", CultureInfo.InvariantCulture);
    private static readonly DateTimeOffset Asked = DateTimeOffset.Parse("2026-11-15T09:05:00+08:00", CultureInfo.InvariantCulture);
    private static readonly DateTimeOffset Answered = DateTimeOffset.Parse("2026-11-15T09:10:00+08:00", CultureInfo.InvariantCulture);

    private static readonly string[] VersionThirteenObjects =
    [
        "question_created_at_immutable", "question_is_opening_immutable", "question_asked_state_append_only",
        "question_asked_requires_confirmed", "question_opening_requires_manual_origin",
    ];

    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-OpeningQuestionTests-" + Guid.NewGuid().ToString("N"));
    public OpeningQuestionTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, recursive: true);
    private string Pathname => Path.Combine(directory, "cases.sqlite3");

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

    private static long ReadVersion(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return (long)command.ExecuteScalar()!;
    }

    private static long CountQuestionColumns(SqliteConnection connection, string names)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(1) FROM pragma_table_info('question') WHERE name IN ({names})";
        return (long)command.ExecuteScalar()!;
    }

    /// <summary>把資料庫還原成 v12 外觀：移除 v13 欄位、索引、觸發器並回寫版本號（既有列不做任何回填）。</summary>
    private void StripBackToVersionTwelve()
    {
        using var connection = OpenRaw();
        foreach (string trigger in VersionThirteenObjects)
            Execute(connection, $"DROP TRIGGER IF EXISTS {trigger}");
        Execute(connection, "DROP INDEX IF EXISTS question_opening_unique_per_participant");
        Execute(connection, "ALTER TABLE question DROP COLUMN asked_at");
        Execute(connection, "ALTER TABLE question DROP COLUMN created_at");
        Execute(connection, "ALTER TABLE question DROP COLUMN is_opening");
        Execute(connection, "ALTER TABLE question DROP COLUMN created_by");
        // v11 以前建立的問句在 v11 升級時回填為 Legacy；夾具還原成同樣外觀。
        Execute(connection, "UPDATE question SET origin = 'Legacy'");
        Execute(connection, "PRAGMA user_version = 12");
        Assert.Equal(12L, ReadVersion(connection));
        Assert.Equal(0L, CountQuestionColumns(connection, "'created_at', 'asked_at', 'is_opening', 'created_by'"));
    }

    [Fact]
    public void NewDatabaseIsCreatedAtVersionThirteenWithQuestionTraceColumns()
    {
        SourceStore.CreateNew(Pathname);
        using var connection = OpenRaw();
        Assert.Equal(13L, ReadVersion(connection));
        Assert.Equal(4L, CountQuestionColumns(connection, "'created_at', 'asked_at', 'is_opening', 'created_by'"));
    }

    [Fact]
    public void OpeningQuestionIsAskedThenAnsweredAndSurvivesReopen()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：借車未還");
        var source = store.AppendSource(id, 0, "虛構報案人稱：把機車借給朋友後未歸還。", DateTimeOffset.UtcNow);
        var reporter = store.AddParticipant(id, "虛構報案人甲", ParticipantRole.Victim, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 4);

        var opening = store.AddOpeningQuestion(id, reporter.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        Assert.Equal(DraftState.Draft, opening.Review);
        var created = Assert.Single(store.ListQuestionTraces(id));
        Assert.Contains("是否有人在場", created.Text);
        Assert.True(created.IsOpening);
        Assert.Equal(QuestionOpeningState.Opening, created.OpeningState);
        Assert.Equal(QuestionOrigin.Manual, created.Origin);
        Assert.Equal(Created, created.CreatedAt!.Value);
        Assert.False(created.AskedAt.HasValue);
        Assert.False(created.IsAsked);
        Assert.Equal(QuestionAskedState.NotAsked, created.AskedState);
        Assert.Equal(source.Revision, Assert.Single(created.Sources).Revision);
        // 問句本身不含答句：本階段不得有任何回答。
        Assert.Empty(store.ListAnswers(id));

        // 未經人工確認不得標記已實際提出。
        Assert.Throws<InvalidOperationException>(() => store.MarkQuestionAsked(id, opening.Id, Asked, reporter.Id));
        store.ReviewQuestion(id, opening.Id, true);
        var asked = store.MarkQuestionAsked(id, opening.Id, Asked, reporter.Id);
        Assert.Equal(Asked, asked.AskedAt!.Value);
        Assert.Equal(QuestionAskedState.Asked, asked.AskedState);
        // 重複標記可重入且不改寫原提出時間。
        Assert.Equal(Asked, store.MarkQuestionAsked(id, opening.Id, Asked.AddMinutes(30), reporter.Id).AskedAt!.Value);

        var answer = store.RecordAnswer(id, opening.Id, "他把我的機車騎走後就沒還我。", Answered, reporter.Id);
        Assert.Equal("他把我的機車騎走後就沒還我。", answer.Text);

        var reopened = SourceStore.OpenExisting(Pathname);
        var savedOpening = Assert.Single(reopened.ListQuestionTraces(id));
        Assert.Equal(OpeningQuestionTemplate.DefaultText, savedOpening.Text);
        Assert.Equal(OpeningQuestionTemplate.DefaultPurpose, savedOpening.Purpose);
        Assert.Equal(Created, savedOpening.CreatedAt!.Value);
        Assert.Equal(Asked, savedOpening.AskedAt!.Value);
        Assert.Equal(QuestionAskedState.Asked, savedOpening.AskedState);
        Assert.True(savedOpening.IsOpening);
        Assert.Equal(QuestionOrigin.Manual, savedOpening.Origin);
        var savedAnswer = Assert.Single(reopened.ListAnswers(id));
        Assert.Equal("他把我的機車騎走後就沒還我。", savedAnswer.Text);
        Assert.Equal(Answered, savedAnswer.RecordedAt);
        Assert.Equal(id, savedAnswer.CaseId);
    }

    [Fact]
    public void AskingOtherQuestionsFirstIsBlockedAndCrossRoleAnswersAreRejected()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：兩名受詢人");
        var source = store.AppendSource(id, 0, "虛構案情文字。", DateTimeOffset.UtcNow);
        var victim = store.AddParticipant(id, "虛構被害人", ParticipantRole.Victim, []);
        var suspect = store.AddParticipant(id, "虛構涉嫌人", ParticipantRole.Suspect, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        // 先建立其他問句草稿可以；但「實際提出」與記錄回答都必須等第一題提出。
        var later = store.AddQuestion(id, victim.Id, null, "後續問句：機車車號？", "釐清細節", [reference]);
        Assert.Equal(QuestionOpeningState.NotOpening, store.ListQuestionTraces(id).Single(q => q.Id == later.Id).OpeningState);
        store.ReviewQuestion(id, later.Id, true);
        Assert.Throws<InvalidOperationException>(() => store.MarkQuestionAsked(id, later.Id, Asked, victim.Id));
        Assert.Throws<InvalidOperationException>(() => store.RecordAnswer(id, later.Id, "虛構回答", Answered, victim.Id));
        Assert.Throws<InvalidOperationException>(() => store.MarkQuestionAsked(id, later.Id, Asked));
        Assert.Throws<InvalidOperationException>(() => store.RecordAnswer(id, later.Id, "虛構回答", Answered));
        Assert.Empty(store.ListAnswers(id));

        // 只建立第一題仍不放行（已建立但尚未提出）。
        var opening = store.AddOpeningQuestion(id, victim.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        store.ReviewQuestion(id, opening.Id, true);
        Assert.Throws<InvalidOperationException>(() => store.MarkQuestionAsked(id, later.Id, Asked, victim.Id));

        // 記錄回答時間不能冒充提出時間；須由承辦人明確標記。
        Assert.Throws<InvalidOperationException>(() => store.RecordAnswer(id, opening.Id, "虛構完整陳述。", Answered, victim.Id));
        Assert.Null(store.ListQuestionTraces(id).Single(q => q.Id == opening.Id).AskedAt);
        store.MarkQuestionAsked(id, opening.Id, Asked, victim.Id);
        store.RecordAnswer(id, opening.Id, "虛構完整陳述。", Answered, victim.Id);
        store.MarkQuestionAsked(id, later.Id, Asked.AddMinutes(1), victim.Id);
        store.RecordAnswer(id, later.Id, "虛構車號回答。", Answered.AddMinutes(1), victim.Id);
        Assert.Equal(
            new[] { "虛構完整陳述。", "虛構車號回答。" },
            store.ListAnswers(id).Select(a => a.Text).ToArray());

        // 跨角色：宣告的受詢人與問句對象不符即拒收，且不寫入任何回答。
        Assert.Throws<InvalidOperationException>(() => store.MarkQuestionAsked(id, later.Id, Asked.AddMinutes(2), suspect.Id));
        Assert.Throws<InvalidOperationException>(() => store.RecordAnswer(id, later.Id, "乙的虛構回答", Answered.AddMinutes(2), suspect.Id));
        Assert.Equal(2, store.ListAnswers(id).Count);

        // 跨案：問句不屬本案即查無此題（不得因宣告受詢人而改變）。
        var foreignCase = CaseId.New();
        store.CreateCase(foreignCase, "虛構乙案");
        Assert.Throws<KeyNotFoundException>(() => store.RecordAnswer(foreignCase, later.Id, "跨案回答", Answered, victim.Id));

        // 每位受詢人僅一題開放式第一題；不同受詢人各自一題且互不影響。
        Assert.Throws<InvalidOperationException>(() => store.AddOpeningQuestion(id, victim.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [], Created));
        var suspectOpening = store.AddOpeningQuestion(id, suspect.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [], Created);
        Assert.Equal(DraftState.Draft, suspectOpening.Review);
        var suspectTrace = store.ListQuestionTraces(id).Single(q => q.Id == suspectOpening.Id);
        Assert.True(suspectTrace.IsOpening);
        Assert.Equal(suspect.Id, suspectTrace.Target);
        Assert.Equal(QuestionAskedState.NotAsked, suspectTrace.AskedState);
    }

    [Fact]
    public void VersionTwelveDatabaseWithExistingQuestionsMigratesWithoutGuessingAskedState()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構舊案");
        var source = store.AppendSource(id, 0, "虛構舊案來源文字。", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var question = store.AddQuestion(id, participant.Id, null, "舊問句：你當時在哪裡？", "釐清在場", []);
        store.ReviewQuestion(id, question.Id, true);
        // 模擬 v12 已有回答：先還原舊 schema，再以舊版資料形狀建立歷史列。
        StripBackToVersionTwelve();
        using (var legacyConnection = OpenRaw())
            Execute(legacyConnection, $"INSERT INTO answer_record(id, case_id, question_id, content, recorded_at) VALUES ('{Guid.NewGuid():D}', '{id.Value:D}', '{question.Id.Value:D}', '虛構舊回答。', '{Answered:O}')");

        var reopened = SourceStore.OpenExisting(Pathname);

        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v12-*.bak"));
        using (var connection = OpenRaw())
        {
            Assert.Equal(13L, ReadVersion(connection));
            Assert.Equal(4L, CountQuestionColumns(connection, "'created_at', 'asked_at', 'is_opening', 'created_by'"));
        }
        var legacy = Assert.Single(reopened.ListQuestionTraces(id));
        Assert.Equal("舊問句：你當時在哪裡？", legacy.Text);
        Assert.Equal(QuestionOrigin.Legacy, legacy.Origin);
        Assert.False(legacy.CreatedAt.HasValue);
        Assert.False(legacy.AskedAt.HasValue);
        Assert.False(legacy.IsOpening);
        // 未知不等於尚未提出，也不等於「不是第一題」：既有問句兩個軸向都只能回報未知。
        Assert.Equal(QuestionOpeningState.Unknown, legacy.OpeningState);
        Assert.Equal(QuestionAskedState.Unknown, legacy.AskedState);
        Assert.False(legacy.IsAsked);
        Assert.Equal(DraftState.Confirmed, legacy.Review);
        Assert.Equal("虛構舊回答。", Assert.Single(reopened.ListAnswers(id)).Text);

        // 順序防線仍適用於舊案：未建立並提出開放式第一題前，不得再提出其他問句或補記回答。
        Assert.Throws<InvalidOperationException>(() => reopened.MarkQuestionAsked(id, question.Id, Asked, participant.Id));
        Assert.Throws<InvalidOperationException>(() => reopened.RecordAnswer(id, question.Id, "虛構追答。", Asked, participant.Id));
        Assert.Single(reopened.ListAnswers(id));
        Assert.False(Assert.Single(reopened.ListQuestionTraces(id)).AskedAt.HasValue);
        // 不論是否宣告受詢人，均不得繞過第一題順序；歷史時間仍保持未知。
        Assert.Throws<InvalidOperationException>(() => reopened.RecordAnswer(id, question.Id, "虛構追答（未宣告受詢人）。", Asked));
        Assert.Null(Assert.Single(reopened.ListQuestionTraces(id)).AskedAt);
    }

    [Fact]
    public void VersionTwelveDatabaseAlreadyCarryingQuestionTraceColumnsStillMigrates()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：降版夾具");
        var source = store.AppendSource(id, 0, "虛構來源。", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var question = store.AddQuestion(id, participant.Id, null, "虛構問句：時間？", "釐清時間", []);
        store.ReviewQuestion(id, question.Id, true);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);
        // 不一致夾具：schema 已含 v13 欄位，只有版本號被降回 12；ALTER 段必須跳過而不是 duplicate column。
        using (var downgrade = OpenRaw())
            Execute(downgrade, "PRAGMA user_version = 12");

        var reopened = SourceStore.OpenExisting(Pathname);

        using (var connection = OpenRaw())
        {
            Assert.Equal(13L, ReadVersion(connection));
            Assert.Equal(4L, CountQuestionColumns(connection, "'created_at', 'asked_at', 'is_opening', 'created_by'"));
        }
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v12-*.bak"));
        Assert.Equal("虛構問句：時間？", Assert.Single(reopened.ListQuestionTraces(id)).Text);
        // 索引與觸發器仍須存在（可重入補建）。
        var opening = reopened.AddOpeningQuestion(id, participant.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        Assert.Throws<InvalidOperationException>(() => reopened.AddOpeningQuestion(id, participant.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [], Created));
        reopened.ReviewQuestion(id, opening.Id, true);
        using (var guardConnection = OpenRaw())
            Assert.Throws<SqliteException>(() => Execute(guardConnection, $"UPDATE question SET created_at = '2026-01-01T00:00:00+08:00' WHERE id = '{opening.Id.Value:D}'"));
    }

    [Fact]
    public void PartialVersionThirteenColumnsAreRefusedInsteadOfRepaired()
    {
        _ = SourceStore.CreateNew(Pathname);
        using (var damage = OpenRaw())
        {
            foreach (string trigger in VersionThirteenObjects)
                Execute(damage, $"DROP TRIGGER IF EXISTS {trigger}");
            Execute(damage, "DROP INDEX IF EXISTS question_opening_unique_per_participant");
            Execute(damage, "ALTER TABLE question DROP COLUMN asked_at");
            Execute(damage, "ALTER TABLE question DROP COLUMN is_opening");
            Execute(damage, "ALTER TABLE question DROP COLUMN created_by");
            Execute(damage, "PRAGMA user_version = 12");
        }

        Assert.Throws<InvalidDataException>(() => SourceStore.OpenExisting(Pathname));

        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v12-*.bak"));
        using var connection = OpenRaw();
        Assert.Equal(12L, ReadVersion(connection));
        Assert.Equal(1L, CountQuestionColumns(connection, "'created_at', 'asked_at', 'is_opening', 'created_by'"));
    }

    [Fact]
    public void VersionThirteenQuestionGuardsBlockDirectSqlRewrites()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：欄位防線");
        var source = store.AppendSource(id, 0, "虛構來源。", DateTimeOffset.UtcNow);
        var participant = store.AddParticipant(id, "虛構甲", ParticipantRole.Witness, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);
        var draft = store.AddQuestion(id, participant.Id, null, "虛構草稿問句。", "釐清事實", [reference]);
        var opening = store.AddOpeningQuestion(id, participant.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        store.ReviewQuestion(id, opening.Id, true);
        store.MarkQuestionAsked(id, opening.Id, Asked);
        store.RecordAnswer(id, opening.Id, "虛構回答。", Asked);

        using var connection = OpenRaw();
        // 已提出的問句不得改寫或清空提出時間。
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE question SET asked_at = '2026-01-01T00:00:00+08:00' WHERE id = '{opening.Id.Value:D}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE question SET asked_at = NULL WHERE id = '{opening.Id.Value:D}'"));
        // 建立時間與「是否為第一題」建立後不可變。
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE question SET created_at = '2026-01-01T00:00:00+08:00'"));
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE question SET is_opening = 0"));
        // 未人工確認的問句不得被標成已提出。
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE question SET asked_at = '2026-01-01T00:00:00+08:00' WHERE id = '{draft.Id.Value:D}'"));
        // 開放式第一題只能人工建立，且每位受詢人僅一題。
        Assert.Throws<SqliteException>(() => Execute(connection, $"INSERT INTO question(id, case_id, participant_id, content, purpose, review, origin, is_opening) VALUES ('{Guid.NewGuid():D}', '{id.Value:D}', '{participant.Id.Value:D}', 'AI 偽第一題', '目的', 'Draft', 'Ai', 1)"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"INSERT INTO question(id, case_id, participant_id, content, purpose, review, origin, is_opening) VALUES ('{Guid.NewGuid():D}', '{id.Value:D}', '{participant.Id.Value:D}', '第二題第一題', '目的', 'Draft', 'Manual', 1)"));
        // 直接 SQL 不得刪除既有問句或回答。
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM question"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM answer_record"));

        var traces = store.ListQuestionTraces(id);
        Assert.Equal(Asked, traces.Single(q => q.Id == opening.Id).AskedAt!.Value);
        Assert.Equal(QuestionOpeningState.Opening, traces.Single(q => q.Id == opening.Id).OpeningState);
        Assert.Equal(QuestionAskedState.NotAsked, traces.Single(q => q.Id == draft.Id).AskedState);
        Assert.Equal(QuestionOpeningState.NotOpening, traces.Single(q => q.Id == draft.Id).OpeningState);
    }

    /// <summary>票 Core 03 驗收：問句、答句與已問狀態在備份還原後完全一致（備份為整檔快照，v13 欄位一併保留）。</summary>
    [Fact]
    public void BackupCopyKeepsOpeningQuestionAnswerAndAskedStateIntact()
    {
        string backup = Path.Combine(directory, "cases-backup.sqlite3");
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：備份還原");
        var source = store.AppendSource(id, 0, "虛構來源文字。", DateTimeOffset.UtcNow);
        var reporter = store.AddParticipant(id, "虛構報案人", ParticipantRole.Victim, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);
        var opening = store.AddOpeningQuestion(id, reporter.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        store.ReviewQuestion(id, opening.Id, true);
        store.MarkQuestionAsked(id, opening.Id, Asked);
        store.RecordAnswer(id, opening.Id, "虛構完整陳述。", Answered, reporter.Id);

        string digest = store.BackupSqliteToNewFile(backup);
        Assert.Equal(64, digest.Length);

        var restored = SourceStore.OpenExisting(backup);
        var trace = Assert.Single(restored.ListQuestionTraces(id));
        Assert.Equal(OpeningQuestionTemplate.DefaultText, trace.Text);
        Assert.Equal(Created, trace.CreatedAt!.Value);
        Assert.Equal(Asked, trace.AskedAt!.Value);
        Assert.Equal(QuestionAskedState.Asked, trace.AskedState);
        Assert.Equal(QuestionOpeningState.Opening, trace.OpeningState);
        var answer = Assert.Single(restored.ListAnswers(id));
        Assert.Equal("虛構完整陳述。", answer.Text);
        Assert.Equal(Answered, answer.RecordedAt);
    }

    /// <summary>票 Core 03：回答者識別（respondent_id）在關閉重開後仍可追溯。</summary>
    [Fact]
    public void RespondentIdSurvivesCloseReopen()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：回答者追溯");
        var source = store.AppendSource(id, 0, "虛構案情。", DateTimeOffset.UtcNow);
        var reporter = store.AddParticipant(id, "虛構報案人", ParticipantRole.Victim, []);
        var suspect = store.AddParticipant(id, "虛構涉嫌人", ParticipantRole.Suspect, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        var opening = store.AddOpeningQuestion(id, reporter.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        store.ReviewQuestion(id, opening.Id, true);
        store.MarkQuestionAsked(id, opening.Id, Asked);
        store.RecordAnswer(id, opening.Id, "他把我的機車騎走後就沒還我。", Answered, reporter.Id);

        var reopened = SourceStore.OpenExisting(Pathname);
        var answer = Assert.Single(reopened.ListAnswers(id));
        Assert.Equal("他把我的機車騎走後就沒還我。", answer.Text);
        Assert.Equal(reporter.Id, answer.RespondentId);
        Assert.Equal(id, answer.CaseId);
        Assert.Equal(opening.Id, answer.QuestionId);

        // 關閉重開後仍可追溯（同一程序 instance 重新 OpenExisting，模擬 DB close/reopen）。
        var again = SourceStore.OpenExisting(Pathname);
        var answerAgain = Assert.Single(again.ListAnswers(id));
        Assert.Equal(reporter.Id, answerAgain.RespondentId);
        Assert.Equal("他把我的機車騎走後就沒還我。", answerAgain.Text);
    }

    /// <summary>回答者與問句受詢人不符即拒收（跨角色防線落在儲存層）。</summary>
    [Fact]
    public void RespondentIdMismatchRejected()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：跨角色拒收");
        var source = store.AppendSource(id, 0, "虛構案情。", DateTimeOffset.UtcNow);
        var victim = store.AddParticipant(id, "虛構被害人", ParticipantRole.Victim, []);
        var suspect = store.AddParticipant(id, "虛構涉嫌人", ParticipantRole.Suspect, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        var opening = store.AddOpeningQuestion(id, victim.Id, OpeningQuestionTemplate.DefaultText, OpeningQuestionTemplate.DefaultPurpose, [reference], Created);
        store.ReviewQuestion(id, opening.Id, true);
        store.MarkQuestionAsked(id, opening.Id, Asked);

        // 宣告的回答者不是問句的受詢人（victim），應拒收。
        Assert.Throws<InvalidOperationException>(() => store.RecordAnswer(id, opening.Id, "虛構回答", Answered, suspect.Id));
        Assert.Empty(store.ListAnswers(id));

        // 正確的回答者可正常寫入。
        var answer = store.RecordAnswer(id, opening.Id, "虛構正確回答", Answered, victim.Id);
        Assert.Equal(victim.Id, answer.RespondentId);
        Assert.Single(store.ListAnswers(id));
    }

    /// <summary>票 Core 03：問句建立者（created_by）在關閉重開後仍可追溯；不同於受詢人與回答者。</summary>
    [Fact]
    public void QuestionCreatorSurvivesCloseReopenAndStaysDistinctFromTarget()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：建立者追溯");
        var source = store.AppendSource(id, 0, "虛構案情。", DateTimeOffset.UtcNow);
        var officer = store.AddParticipant(id, "虛構承辦人", ParticipantRole.Other, []);
        var victim = store.AddParticipant(id, "虛構被害人", ParticipantRole.Victim, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        var question = store.AddQuestion(id, victim.Id, officer.Id, "問句：請說明經過。", "釐清經過", [reference]);
        Assert.Equal(officer.Id, question.CreatedBy);
        Assert.Equal(victim.Id, question.Target);

        var reopened = SourceStore.OpenExisting(Pathname);
        var saved = Assert.Single(reopened.ListQuestions(id));
        Assert.Equal(question.Id, saved.Id);
        Assert.Equal(officer.Id, saved.CreatedBy);
        Assert.Equal(victim.Id, saved.Target);
        Assert.NotEqual(saved.CreatedBy, saved.Target);
    }

    /// <summary>票 Core 03：未指定建立者時 created_by 為 NULL，不得捏造成受詢人或其他參與者。</summary>
    [Fact]
    public void MissingQuestionCreatorStaysNullAfterReopen()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：建立者未知");
        var source = store.AppendSource(id, 0, "虛構案情。", DateTimeOffset.UtcNow);
        var victim = store.AddParticipant(id, "虛構被害人", ParticipantRole.Victim, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 3);

        var question = store.AddQuestion(id, victim.Id, null, "問句：請說明經過。", "釐清經過", [reference]);
        Assert.Null(question.CreatedBy);

        var reopened = SourceStore.OpenExisting(Pathname);
        var saved = Assert.Single(reopened.ListQuestions(id));
        Assert.Null(saved.CreatedBy);
        Assert.Equal(victim.Id, saved.Target);
    }
}
