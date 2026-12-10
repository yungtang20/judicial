using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class MigrationAndGuardTests : IDisposable
{
    private static readonly string[] VersionSevenTriggers =
    [
        "fact_no_rewrite", "fact_no_delete", "fact_source_no_rewrite", "fact_source_no_delete", "participant_no_delete",
    ];

    private const string VersionSevenTriggerNames =
        "'fact_no_rewrite', 'fact_no_delete', 'fact_source_no_rewrite', 'fact_source_no_delete', 'participant_no_delete'";

    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-MigrationTests-" + Guid.NewGuid().ToString("N"));
    public MigrationAndGuardTests() => Directory.CreateDirectory(directory);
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

    private static long CountVersionSevenTriggers(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(1) FROM sqlite_master WHERE type = 'trigger' AND name IN ({VersionSevenTriggerNames})";
        return (long)command.ExecuteScalar()!;
    }

    /// <summary>把剛建立的資料庫還原成 v6 外觀：移除 v7 才有的觸發器並回寫版本。</summary>
    private void StripBackToVersionSix()
    {
        using var connection = OpenRaw();
        foreach (string trigger in VersionSevenTriggers)
            Execute(connection, $"DROP TRIGGER IF EXISTS {trigger}");
        Execute(connection, "PRAGMA user_version = 6");
        Assert.Equal(6L, ReadVersion(connection));
    }

    [Fact]
    public void CaseRevisionCanOnlyIncrementByOneThroughSql()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "來源", DateTimeOffset.UtcNow);
        using var connection = OpenRaw();
        using var bad = connection.CreateCommand();
        bad.CommandText = "UPDATE case_record SET revision = 100";
        Assert.Throws<SqliteException>(() => bad.ExecuteNonQuery());
        using var good = connection.CreateCommand();
        good.CommandText = "UPDATE case_record SET revision = revision + 1";
        Assert.Equal(1, good.ExecuteNonQuery());
    }

    [Fact]
    public void Version2DatabaseIsMigratedWithBackupAndNewGuard()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "來源", DateTimeOffset.UtcNow);
        using (var downgradeConnection = OpenRaw())
            Execute(downgradeConnection, "PRAGMA user_version = 2");

        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.Equal("來源", Assert.Single(reopened.ReadSources(id)).Text);
        foreach (string version in new[] { "v2", "v3", "v4", "v5", "v6", "v12" })
            Assert.NotEmpty(Directory.GetFiles(directory, $"*.migrate-{version}-*.bak"));
        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
        Assert.Equal(5L, CountVersionSevenTriggers(connection));
        using var bad = connection.CreateCommand();
        bad.CommandText = "UPDATE case_record SET revision = 100";
        Assert.Throws<SqliteException>(() => bad.ExecuteNonQuery());
    }

    [Fact]
    public void Version6DatabaseWithContentIsMigratedWithBackup()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源內容", DateTimeOffset.UtcNow);
        store.AddParticipant(id, "虛構甲", ParticipantRole.Suspect, []);
        store.AddFact(id, "虛構事實", FactConfidence.Asserted, [new SourceReference(source.Id, source.Revision, 0, 3)]);
        StripBackToVersionSix();

        var reopened = SourceStore.OpenExisting(Pathname);

        var fact = Assert.Single(reopened.ListFacts(id));
        Assert.Equal("虛構事實", fact.Text);
        Assert.Equal("虛構甲", Assert.Single(reopened.ListParticipants(id)).Name);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v6-*.bak"));
        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
        Assert.Equal(5L, CountVersionSevenTriggers(connection));
    }

    [Fact]
    public void NewDatabaseIsCreatedAtVersionSevenWithAppendOnlyGuards()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源內容", DateTimeOffset.UtcNow);
        store.AddParticipant(id, "虛構甲", ParticipantRole.Suspect, []);
        store.AddFact(id, "虛構事實", FactConfidence.Asserted, [new SourceReference(source.Id, source.Revision, 0, 3)]);

        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
        Assert.Equal(5L, CountVersionSevenTriggers(connection));
    }

    /// <summary>新資料庫必須同時有 question 的三個 v11 欄位；缺欄位時 v11 只是版本號好看。</summary>
    [Fact]
    public void NewDatabaseHasAllVersionElevenQuestionColumns()
    {
        SourceStore.CreateNew(Pathname);

        using var connection = OpenRaw();
        using var command = connection.CreateCommand();
        command.CommandText =
            "SELECT COUNT(1) FROM pragma_table_info('question') WHERE name IN ('origin', 'source_revision', 'inquiry_session_id')";
        Assert.Equal(3L, (long)command.ExecuteScalar()!);
    }

    /// <summary>只有部分 v11 欄位時拒絕遷移：不補做、不覆寫，版本與資料保持原狀。</summary>
    [Fact]
    public void PartialVersionElevenQuestionSchemaIsRefusedDuringMigration()
    {
        _ = SourceStore.CreateNew(Pathname);
        using (var damage = OpenRaw())
        {
            Execute(damage, "ALTER TABLE question DROP COLUMN inquiry_session_id");
            Execute(damage, "PRAGMA user_version = 10");
        }

        Assert.Throws<InvalidDataException>(() => SourceStore.OpenExisting(Pathname));

        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v10-*.bak"));
        using var connection = OpenRaw();
        Assert.Equal(10L, ReadVersion(connection));
        using var columns = connection.CreateCommand();
        columns.CommandText =
            "SELECT COUNT(1) FROM pragma_table_info('question') WHERE name IN ('origin', 'source_revision', 'inquiry_session_id')";
        Assert.Equal(2L, (long)columns.ExecuteScalar()!);
    }

    [Fact]
    public void DirectSqlRewriteOrDeleteOfFactsAndParticipantIsBlocked()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        var source = store.AppendSource(id, 0, "虛構來源內容", DateTimeOffset.UtcNow);
        store.AddParticipant(id, "虛構甲", ParticipantRole.Suspect, []);
        store.AddFact(id, "虛構事實", FactConfidence.Asserted, [new SourceReference(source.Id, source.Revision, 0, 3)]);

        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE fact SET content = '改寫後的事實'"));
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE fact SET confidence = 'Disputed'"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM fact"));
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE fact_source SET length = 2"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM fact_source"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM participant"));

        var fact = Assert.Single(store.ListFacts(id));
        Assert.Equal("虛構事實", fact.Text);
        Assert.Equal(FactConfidence.Asserted, fact.Confidence);
        Assert.Equal(3, Assert.Single(fact.Sources).Length);
        Assert.Equal("虛構甲", Assert.Single(store.ListParticipants(id)).Name);
    }

    [Fact]
    public void FailedVersionSixMigrationKeepsVersionSixAndItsBackup()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "虛構來源內容", DateTimeOffset.UtcNow);
        store.AddParticipant(id, "虛構甲", ParticipantRole.Suspect, []);
        StripBackToVersionSix();
        using (var damaged = OpenRaw())
            Execute(damaged, "DROP TABLE participant");

        Assert.ThrowsAny<Exception>(() => SourceStore.OpenExisting(Pathname));

        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v6-*.bak"));
        using var connection = OpenRaw();
        Assert.Equal(6L, ReadVersion(connection));
        Assert.Equal(0L, CountVersionSevenTriggers(connection));
        using var content = connection.CreateCommand();
        content.CommandText = "SELECT content FROM source_record";
        Assert.Equal("虛構來源內容", content.ExecuteScalar());
    }

    [Fact]
    public void FailedCreateNewRemovesOnlyFilesItCreated()
    {
        string shmDirectory = Pathname + "-shm";
        Directory.CreateDirectory(shmDirectory);
        Assert.ThrowsAny<Exception>(() => SourceStore.CreateNew(Pathname));
        Assert.False(File.Exists(Pathname));
        Assert.True(Directory.Exists(shmDirectory));
    }

    /// <summary>把剛建立的資料庫還原成 v20 外觀：移除 v21 索引與 draft trigger 並回寫版本。</summary>
    private void StripBackToVersionTwenty()
    {
        using var connection = OpenRaw();
        foreach (string index in new[]
        {
            "analysis_run_case_idx", "analysis_element_run_idx", "analysis_element_quote_element_idx",
            "analysis_gap_run_idx", "question_case_idx", "answer_record_question_idx", "evidence_impact_run_idx",
        })
            Execute(connection, $"DROP INDEX IF EXISTS {index}");
        Execute(connection, "DROP TRIGGER IF EXISTS analysis_draft_state_transition");
        Execute(connection, "DROP TRIGGER IF EXISTS question_meta_status_transition");
        Execute(connection, "DROP TRIGGER IF EXISTS analysis_run_requires_review_insert");
        Execute(connection, "DROP TRIGGER IF EXISTS analysis_run_requires_review_update");
        Execute(connection, "PRAGMA user_version = 20");
        Assert.Equal(20L, ReadVersion(connection));
    }

    [Fact]
    public void Version20DatabaseIsMigratedTo21WithIndexesAndDraftGuard()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "來源", DateTimeOffset.UtcNow);
        var draft = store.AddAnalysisDraft(id, "虛構分析", 1);
        store.AppendSource(id, 1, "補充來源", DateTimeOffset.UtcNow); // draft 級聯為 Stale
        StripBackToVersionTwenty();
        // I-09 種子：剝回 v20 外觀後插入舊版容許的 requires_human_review=0 列，遷移時應強制轉 1。
        string legacyRunId = Guid.NewGuid().ToString("D");
        using (var seed = OpenRaw())
        {
            Execute(seed,
                "INSERT INTO analysis_run VALUES ('" + legacyRunId + "', '" + id.Value.ToString("D") +
                "', 1, 'r1', 'm1', '" + new string('a', 64) + "', NULL, NULL, 0, '{}', '2026-01-01T00:00:00.0000000+00:00')");
        }

        var reopened = SourceStore.OpenExisting(Pathname);

        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v20-*.bak"));
        Assert.Equal(DraftState.Stale, Assert.Single(reopened.ReadAnalysisDrafts(id)).State);
        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
        using var indexes = connection.CreateCommand();
        indexes.CommandText = """
            SELECT COUNT(1) FROM sqlite_master WHERE type = 'index' AND name IN
            ('analysis_run_case_idx', 'analysis_element_run_idx', 'analysis_element_quote_element_idx',
             'analysis_gap_run_idx', 'question_case_idx', 'answer_record_question_idx', 'evidence_impact_run_idx')
            """;
        Assert.Equal(7L, (long)indexes.ExecuteScalar()!);
        using var metaTrigger = connection.CreateCommand();
        metaTrigger.CommandText = "SELECT COUNT(1) FROM sqlite_master WHERE type = 'trigger' AND name = 'question_meta_status_transition'";
        Assert.Equal(1L, (long)metaTrigger.ExecuteScalar()!);
        // trigger：Stale → Confirmed 非法（I-10 DB 層守衛）
        Assert.Throws<SqliteException>(() =>
            Execute(connection, $"UPDATE analysis_draft SET state = 'Confirmed' WHERE id = '{draft.Id:D}'"));
        // Draft → Stale 合法
        var fresh = reopened.AddAnalysisDraft(id, "第二分析", 2);
        Execute(connection, $"UPDATE analysis_draft SET state = 'Stale' WHERE id = '{fresh.Id:D}'");
        // I-09：舊列 0 已強制轉 1；新列 0 被 enforcement trigger 拒絕
        using var coerced = connection.CreateCommand();
        coerced.CommandText = $"SELECT requires_human_review FROM analysis_run WHERE run_id = '{legacyRunId}'";
        Assert.Equal(1L, (long)coerced.ExecuteScalar()!);
        Assert.Throws<SqliteException>(() => Execute(connection,
            "INSERT INTO analysis_run VALUES ('" + Guid.NewGuid().ToString("D") + "', '" + id.Value.ToString("D") +
            "', 2, 'r1', 'm1', '" + new string('b', 64) + "', NULL, NULL, 0, '{}', '2026-01-01T00:00:00.0000000+00:00')"));
    }

    [Fact]
    public void Version16VerifiedStatusSurvivesMigrationTo17()
    {
        // I-07 回歸：舊版 DROP+ADD 實作下此測試必失敗（VERIFIED 被洗為未核驗）。
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構案");
        store.AppendSource(id, 0, "來源一二三四", DateTimeOffset.UtcNow);
        string runId = Guid.NewGuid().ToString("D");
        string elementId = Guid.NewGuid().ToString("D");
        using (var connection = OpenRaw())
        {
            Execute(connection,
                "INSERT INTO analysis_run(run_id, case_id, source_revision, rule_version, model_version, " +
                "input_digest, legal_source_digest, operation_id, requires_human_review, raw_json, created_at) VALUES (" +
                "'" + runId + "', '" + id.Value.ToString("D") + "', 1, 'r1', 'm1', '" + new string('a', 64) +
                "', NULL, NULL, 1, '{}', '2026-01-01T00:00:00.0000000+00:00')");
            Execute(connection, $"""
                INSERT INTO analysis_element(element_id, run_id, case_id, offense, element, support, against,
                    status, inference, created_at, article_key, law_version_id, verification_status)
                VALUES ('{elementId}', '{runId}', '{id.Value:D}', '詐欺', '要件', '', '', 'Unknown', 'AiInference',
                    '2026-01-01T00:00:00.0000000+00:00', '刑法#339', 'v1', 'VERIFIED')
                """);
            // 降回 v16 外觀（舊 CHECK 僅 VERIFIED/LEGAL_SOURCE_UNVERIFIED）
            Execute(connection, "ALTER TABLE analysis_element DROP COLUMN verification_status");
            Execute(connection, """
                ALTER TABLE analysis_element ADD COLUMN verification_status TEXT NOT NULL DEFAULT 'LEGAL_SOURCE_UNVERIFIED'
                    CHECK(verification_status IN ('VERIFIED', 'LEGAL_SOURCE_UNVERIFIED'))
                """);
            Execute(connection, $"UPDATE analysis_element SET verification_status = 'VERIFIED' WHERE element_id = '{elementId}'");
            Execute(connection, "PRAGMA user_version = 16");
        }

        var reopened = SourceStore.OpenExisting(Pathname);

        var element = Assert.Single(Assert.Single(reopened.ListAnalysisRuns(id)).Elements);
        Assert.Equal(LegalVerificationStatus.Verified, element.VerificationStatus);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v16-*.bak"));
    }
}
