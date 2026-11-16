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
        Assert.Equal(15L, ReadVersion(connection));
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
        Assert.Equal(15L, ReadVersion(connection));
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
        Assert.Equal(15L, ReadVersion(connection));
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
}
