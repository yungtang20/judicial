using System.Globalization;
using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// T01：schema v14（事實分類、來源種類、候選罪名可追溯、決策歷史、報案人主張分離）。
/// 全部為虛構資料；每個案例使用各自的暫存資料庫。
/// </summary>
public sealed class CandidateOffenseTests : IDisposable
{
    private static readonly DateTimeOffset At = DateTimeOffset.Parse("2026-11-16T10:00:00+08:00", CultureInfo.InvariantCulture);
    private const string Digest = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    private readonly string directory = Path.Combine(Path.GetTempPath(), "Judicial3-CandidateOffenseTests-" + Guid.NewGuid().ToString("N"));
    public CandidateOffenseTests() => Directory.CreateDirectory(directory);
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

    private static long Count(SqliteConnection connection, string table)
    {
        using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(1) FROM {table}";
        return (long)command.ExecuteScalar()!;
    }

    private void StripBackToVersionThirteen()
    {
        using var connection = OpenRaw();
        // 移除 v14 物件，只留版本號之前的資料，模擬真實 v13 資料庫。
        Execute(connection, "DROP TABLE IF EXISTS reporter_claimed_offense");
        Execute(connection, "DROP TABLE IF EXISTS candidate_offense_decision");
        Execute(connection, "DROP TABLE IF EXISTS candidate_offense_source");
        Execute(connection, "DROP TABLE IF EXISTS candidate_offense");
        Execute(connection, "ALTER TABLE fact DROP COLUMN kind");
        Execute(connection, "ALTER TABLE source_record DROP COLUMN kind");
        Execute(connection, "PRAGMA user_version = 13");
        Assert.Equal(13L, ReadVersion(connection));
    }

    private static (CaseId Id, SourceRecord Source) Seed(SourceStore store, string text = "虛構案情：報案人稱遭詐欺取財，尚未提出匯款證明。")
    {
        var id = CaseId.New();
        store.CreateCase(id, "虛構案：詐欺疑雲");
        var source = store.AppendSource(id, 0, text, At);
        return (id, source);
    }

    [Fact]
    public void NewDatabaseIsVersionFifteenWithCandidateFactAndReporterObjects()
    {
        SourceStore.CreateNew(Pathname);
        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));

        using var objects = connection.CreateCommand();
        objects.CommandText = """
            SELECT COUNT(1) FROM sqlite_master WHERE name IN
              ('candidate_offense', 'candidate_offense_source', 'candidate_offense_decision', 'reporter_claimed_offense')
            """;
        Assert.Equal(4L, (long)objects.ExecuteScalar()!);

        using var columns = connection.CreateCommand();
        columns.CommandText = """
            SELECT COUNT(1) FROM pragma_table_info('fact') WHERE name = 'kind'
            """;
        Assert.Equal(1L, (long)columns.ExecuteScalar()!);
    }

    [Fact]
    public void VersionThirteenDatabaseMigratesThroughFourteenToFifteenWithDataAndBackupIntact()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var reference = new SourceReference(source.Id, source.Revision, 0, 6);
        store.AddFact(id, "報案人稱遭詐欺取財", FactConfidence.Asserted, FactKind.PartyStatement, [reference]);
        string before = Assert.Single(store.ReadSources(id)).Text;
        StripBackToVersionThirteen();

        var reopened = SourceStore.OpenExisting(Pathname);

        Assert.Equal(before, Assert.Single(reopened.ReadSources(id)).Text);
        var fact = Assert.Single(reopened.ListFacts(id));
        Assert.Equal("報案人稱遭詐欺取財", fact.Text);
        Assert.Equal(FactKind.Unknown, fact.Kind); // v13 舊資料以 Unknown 載入，不猜測。
        Assert.Empty(reopened.ListCandidateOffenses(id));
        Assert.Empty(reopened.ListReporterClaimedOffenses(id));
        Assert.NotEmpty(Directory.GetFiles(directory, "*.migrate-v13-*.bak"));
        using var connection = OpenRaw();
        Assert.Equal(21L, ReadVersion(connection));
    }

    [Fact]
    public void VersionAboveTwentyOneIsRefusedFailClosed()
    {
        SourceStore.CreateNew(Pathname);
        using (var connection = OpenRaw())
            Execute(connection, "PRAGMA user_version = 22");
        Assert.Throws<InvalidDataException>(() => SourceStore.OpenExisting(Pathname));
    }

    [Fact]
    public void FactKindsRoundTripAndLegacyRowsStayUnknown()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var reference = new SourceReference(source.Id, source.Revision, 0, 6);

        store.AddFact(id, "已知報案時間", FactConfidence.Corroborated, FactKind.KnownFact, [reference]);
        store.AddFact(id, "報案人自述遭詐欺", FactConfidence.Asserted, FactKind.PartyStatement, [reference]);

        using (var connection = OpenRaw())
            Execute(connection, $"INSERT INTO fact(id, case_id, content, confidence) VALUES ('{Guid.NewGuid():D}', '{id.Value:D}', '舊資料事實', 'Unknown')");

        var facts = store.ListFacts(id);
        Assert.Equal(3, facts.Count);
        Assert.Contains(facts, f => f.Text == "已知報案時間" && f.Kind == FactKind.KnownFact);
        Assert.Contains(facts, f => f.Text == "報案人自述遭詐欺" && f.Kind == FactKind.PartyStatement);
        Assert.Contains(facts, f => f.Text == "舊資料事實" && f.Kind == FactKind.Unknown);
        Assert.Throws<ArgumentException>(() =>
            store.AddFact(id, "陳述直接補強", FactConfidence.Corroborated, FactKind.PartyStatement, [reference]));
    }

    [Fact]
    public void CandidateRequiresRunRevisionDigestAndAtLeastOneSource()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var caseId = id;
        // 需要先有 run，candidate 才能回指。
        var run = store.AddAnalysisRun(caseId, source.Revision, "rules-v1", "fake-model", Digest,
            legalSourceDigest: null, operationId: null, requiresHumanReview: true, rawJson: "{}",
            elements: [new AnalysisElementInput("詐欺取財", "施用詐術", "有陳述", "", ElementStatus.Unknown, ElementInference.AiInference,
                [new SourceReference(source.Id, source.Revision, 0, 6)])],
            gaps: [], candidates: [], recordedAt: At);
        var reference = new SourceReference(source.Id, source.Revision, 0, 6);

        Assert.Throws<ArgumentException>(() => store.AddCandidateOffense(caseId, run.RunId.ToString("D"), source.Revision, Digest,
            "詐欺取財", "unknown", "有陳述", "無匯款證明", [], At));

        var candidate = store.AddCandidateOffense(caseId, run.RunId.ToString("D"), source.Revision, Digest,
            "詐欺取財", "unknown", "有陳述", "無匯款證明", [reference], At);
        Assert.Equal(run.RunId.ToString("D"), candidate.RunId);
        Assert.Equal(source.Revision, candidate.SourceRevision);
        Assert.Equal(Digest, candidate.InputDigest);
        Assert.Equal("Ai", candidate.Origin);
        var saved = Assert.Single(store.ListCandidateOffenses(caseId));
        Assert.Equal("詐欺取財", saved.Offense);
        Assert.Single(saved.SourceReferences!);
        Assert.Equal(OffenseDisposition.Undecided, saved.Disposition);

        // 回指的 run 不屬本案時，trigger 必須拒絕，不得留下半筆。
        var otherCase = CaseId.New();
        store.CreateCase(otherCase, "虛構案：他案");
        Assert.Throws<SqliteException>(() => store.AddCandidateOffense(otherCase, run.RunId.ToString("D"), source.Revision, Digest,
            "竊盜", "unknown", "", "", [reference], At));
        Assert.Empty(store.ListCandidateOffenses(otherCase));
    }

    [Fact]
    public void AnalysisRunWritesOnlyCandidatesCarryingLocatedSources()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var quote = new SourceReference(source.Id, source.Revision, 0, 6);

        var run = store.AddAnalysisRun(id, source.Revision, "rules-v1", "fake-model", Digest,
            legalSourceDigest: null, operationId: null, requiresHumanReview: true, rawJson: "{}",
            elements: [new AnalysisElementInput("詐欺取財", "施用詐術", "有陳述", "", ElementStatus.Unknown, ElementInference.AiInference, [quote])],
            gaps: [],
            candidates:
            [
                new CandidateOffenseInput("詐欺取財", "unknown", "有陳述", "無匯款證明", [quote]),
                new CandidateOffenseInput("竊盜", "unknown", "無", "無", [])
            ],
            recordedAt: At);

        var candidate = Assert.Single(store.ListCandidateOffenses(id));
        Assert.Equal("詐欺取財", candidate.Offense);
        Assert.Equal(run.RunId.ToString("D"), candidate.RunId);
        Assert.Equal(source.Revision, candidate.SourceRevision);
        Assert.Equal(Digest, candidate.InputDigest);
    }

    [Fact]
    public void DecisionsAppendSupersedeAndNeverRewrite()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var run = store.AddAnalysisRun(id, source.Revision, "rules-v1", "fake-model", Digest,
            legalSourceDigest: null, operationId: null, requiresHumanReview: true, rawJson: "{}",
            elements: [new AnalysisElementInput("詐欺取財", "施用詐術", "有陳述", "", ElementStatus.Unknown, ElementInference.AiInference,
                [new SourceReference(source.Id, source.Revision, 0, 6)])],
            gaps: [], recordedAt: At);
        var candidate = store.AddCandidateOffense(id, run.RunId.ToString("D"), source.Revision, Digest,
            "詐欺取財", "unknown", "有陳述", "無匯款證明", [new SourceReference(source.Id, source.Revision, 0, 6)], At);

        var adopted = store.DecideCandidateOffense(id, candidate.Id, OffenseDisposition.Adopted, "承辦甲", "先列為偵辦方向", At.AddMinutes(1));
        Assert.Equal(OffenseDisposition.Adopted, adopted.Disposition);
        var excluded = store.DecideCandidateOffense(id, candidate.Id, OffenseDisposition.Excluded, "承辦乙", "查無匯款紀錄", At.AddMinutes(2));
        Assert.Equal(OffenseDisposition.Excluded, excluded.Disposition);

        var history = store.ListCandidateOffenseHistory(id);
        Assert.Equal(2, history.Count);
        Assert.Equal(OffenseDisposition.Adopted, history[0].Decision);
        Assert.Null(history[0].SupersedesDecisionId);
        Assert.Equal(OffenseDisposition.Excluded, history[1].Decision);
        Assert.Equal(history[0].Id, history[1].SupersedesDecisionId);
        Assert.Equal("查無匯款紀錄", history[1].Reason);
        Assert.Equal("承辦乙", history[1].DecidedBy);

        // 重複相同處分不得再追加。
        Assert.Throws<InvalidOperationException>(() =>
            store.DecideCandidateOffense(id, candidate.Id, OffenseDisposition.Excluded, "承辦乙", "重複", At.AddMinutes(3)));

        // 原候選列與決策列皆不得被 UPDATE／DELETE。
        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE candidate_offense SET offense = '偽造' WHERE id = '{candidate.Id:D}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"DELETE FROM candidate_offense WHERE id = '{candidate.Id:D}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, $"UPDATE candidate_offense_decision SET reason = '偽造' WHERE id = '{history[0].Id:D}'"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM candidate_offense_decision"));
        Assert.Equal(2L, Count(connection, "candidate_offense_decision"));
    }

    [Fact]
    public void ReporterClaimIsStoredSeparatelyFromAiCandidates()
    {
        var store = SourceStore.CreateNew(Pathname);
        var (id, source) = Seed(store);
        var reporter = store.AddParticipant(id, "虛構報案人甲", ParticipantRole.Victim, []);
        var reference = new SourceReference(source.Id, source.Revision, 0, 6);

        var claim = store.AddReporterClaimedOffense(id, reporter.Id, "詐欺取財", reference, At);
        Assert.Equal("詐欺取財", claim.OffenseText);
        var saved = Assert.Single(store.ListReporterClaimedOffenses(id));
        Assert.Equal(reporter.Id, saved.ParticipantId);
        Assert.Equal(source.Id, saved.Source.SourceId);

        var other = CaseId.New();
        store.CreateCase(other, "虛構案：他案人物");
        var stranger = store.AddParticipant(other, "虛構他人", ParticipantRole.Witness, []);
        Assert.Throws<SqliteException>(() => store.AddReporterClaimedOffense(id, stranger.Id, "竊盜", reference, At));
        Assert.Single(store.ListReporterClaimedOffenses(id));

        using var connection = OpenRaw();
        Assert.Throws<SqliteException>(() => Execute(connection, "UPDATE reporter_claimed_offense SET offense_text = '偽造'"));
        Assert.Throws<SqliteException>(() => Execute(connection, "DELETE FROM reporter_claimed_offense"));
    }
}
