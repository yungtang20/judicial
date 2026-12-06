using Judicial3.Application;
using Judicial3.Domain;
using Judicial3.Legal.Analysis;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

public sealed class EvidenceEventTests : IDisposable
{
    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-EvidenceEvent-" + Guid.NewGuid().ToString("N"));
    private string Pathname => Path.Combine(directory, "cases.sqlite3");
    public EvidenceEventTests() => Directory.CreateDirectory(directory);
    public void Dispose() => Directory.Delete(directory, true);

    private SqliteConnection OpenRaw()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Pathname, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    [Fact]
    public void EvidenceEventRoundTripsAndCannotBeRewrittenOrDeleted()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構證據事件");
        var eventId = Guid.NewGuid();
        var impact = new EvidenceStaleness(true, ["ELEMENT_1"], ["QUESTION_1"], ["CANDIDATE_1"], ["EVIDENCE_MODIFIED:E1"]);
        store.AddEvidenceEvent(id, eventId, null, "E1", EvidenceChangeKind.Modified, ["ELEMENT_1"], impact,
            new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.FromHours(8)));

        var reopened = SourceStore.OpenExisting(Pathname);
        var stored = Assert.Single(reopened.ListEvidenceEvents(id));
        Assert.Equal(eventId, stored.EventId);
        Assert.Equal("E1", stored.EvidenceId);
        Assert.Equal(EvidenceChangeKind.Modified, stored.Kind);
        Assert.Equal(["ELEMENT_1"], stored.ElementIds);
        Assert.Equal(["ELEMENT_1"], stored.Impact.AffectedElementIds);
        Assert.Equal(["QUESTION_1"], stored.Impact.AffectedQuestionIds);
        Assert.Equal(["CANDIDATE_1"], stored.Impact.AffectedCandidateIds);

        using var connection = OpenRaw();
        using var update = connection.CreateCommand();
        update.CommandText = "UPDATE evidence_event SET evidence_id = 'E2'";
        Assert.Throws<SqliteException>(() => update.ExecuteNonQuery());
        using var delete = connection.CreateCommand();
        delete.CommandText = "DELETE FROM evidence_event";
        Assert.Throws<SqliteException>(() => delete.ExecuteNonQuery());
        Assert.Single(store.ListEvidenceEvents(id));
    }

    [Fact]
    public void VersionTwentyMigratesToTwentyOneWithBackup()
    {
        var store = SourceStore.CreateNew(Pathname);
        var id = CaseId.New();
        store.CreateCase(id, "虛構遷移");
        using (var connection = OpenRaw())
        {
            using var command = connection.CreateCommand();
            command.CommandText = "DROP TABLE evidence_event; PRAGMA user_version = 20;";
            command.ExecuteNonQuery();
        }
        var reopened = SourceStore.OpenExisting(Pathname);
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v20-*.bak"));
        using var verify = OpenRaw();
        using var version = verify.CreateCommand();
        version.CommandText = "PRAGMA user_version";
        Assert.Equal(21L, version.ExecuteScalar());
        reopened.AddEvidenceEvent(id, Guid.NewGuid(), null, "E1", EvidenceChangeKind.Added, ["ELEMENT_1"],
            new EvidenceStaleness(true, ["ELEMENT_1"], [], [], ["EVIDENCE_ADDED:E1"]), DateTimeOffset.Now);
        Assert.Single(reopened.ListEvidenceEvents(id));
    }
}
