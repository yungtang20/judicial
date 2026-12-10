using System.Globalization;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// T01（票 01／舊 Core 04）：事實分類、報案人主張分離、候選罪名可追溯與人工處分歷史。
/// Schema v14 的 DDL、遷移與資料存取都在本檔。
///
/// 設計原則：
/// 1. 候選罪名（<c>candidate_offense</c>）是「AI 提出的候選」，不是成立結論；AI 來源必須回指
///    run、來源版本、輸入摘要與至少一個來源座標。
/// 2. 採納／排除／恢復**不覆寫**候選列，而是新增一列 <c>candidate_offense_decision</c>；
///    讀回時以最新一筆決策推得 Disposition，舊決策永久保留。
/// 3. 報案人主張的提告罪名存於獨立表 <c>reporter_claimed_offense</c>，與 AI 候選互不覆寫。
/// </summary>
public sealed partial class SourceStore
{
    private const string ContentSchemaV14AlterFact = """
        ALTER TABLE fact ADD COLUMN kind TEXT NOT NULL DEFAULT 'Unknown'
            CHECK(kind IN ('Unknown', 'KnownFact', 'PartyStatement', 'AiInference'));
        """;

    private const string ContentSchemaV14AlterSource = """
        ALTER TABLE source_record ADD COLUMN kind TEXT NOT NULL DEFAULT 'Narrative'
            CHECK(kind IN ('Narrative', 'Statement'));
        """;

    /// <summary>v14（T01）：事實分類、來源種類、候選罪名（含來源軌跡與決策歷史）、報案人主張罪名。</summary>
    private const string ContentSchemaV14Objects = """
        CREATE TABLE IF NOT EXISTS candidate_offense (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            run_id TEXT NOT NULL REFERENCES analysis_run(run_id),
            source_revision INTEGER NOT NULL CHECK(source_revision > 0),
            input_digest TEXT NOT NULL CHECK(length(input_digest) = 64),
            offense TEXT NOT NULL CHECK(length(trim(offense)) > 0),
            status TEXT CHECK(status IS NULL OR status IN ('true', 'false', 'unknown')),
            reasons_for TEXT,
            reasons_against TEXT,
            origin TEXT NOT NULL CHECK(origin IN ('Ai', 'Manual')),
            created_at TEXT NOT NULL,
            supersedes_candidate_id TEXT REFERENCES candidate_offense(id)
        );
        CREATE INDEX IF NOT EXISTS candidate_offense_case_idx ON candidate_offense(case_id);
        CREATE TRIGGER IF NOT EXISTS candidate_offense_no_update BEFORE UPDATE ON candidate_offense
        BEGIN SELECT RAISE(ABORT, 'candidate offense is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_no_delete BEFORE DELETE ON candidate_offense
        BEGIN SELECT RAISE(ABORT, 'candidate offense is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_same_case BEFORE INSERT ON candidate_offense
        WHEN (SELECT id FROM case_record WHERE id = NEW.case_id) IS NULL
          OR (SELECT case_id FROM analysis_run WHERE run_id = NEW.run_id) IS NULL
          OR (SELECT case_id FROM analysis_run WHERE run_id = NEW.run_id) <> NEW.case_id
          OR NEW.source_revision > (SELECT revision FROM case_record WHERE id = NEW.case_id)
        BEGIN SELECT RAISE(ABORT, 'candidate offense run and case must agree'); END;

        CREATE TABLE IF NOT EXISTS candidate_offense_source (
            candidate_id TEXT NOT NULL REFERENCES candidate_offense(id),
            source_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision > 0),
            start INTEGER NOT NULL CHECK(start >= 0),
            length INTEGER NOT NULL CHECK(length > 0),
            PRIMARY KEY (candidate_id, source_id, revision, start, length)
        );
        CREATE TRIGGER IF NOT EXISTS candidate_offense_source_no_update BEFORE UPDATE ON candidate_offense_source
        BEGIN SELECT RAISE(ABORT, 'candidate offense source is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_source_no_delete BEFORE DELETE ON candidate_offense_source
        BEGIN SELECT RAISE(ABORT, 'candidate offense source is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_source_same_case BEFORE INSERT ON candidate_offense_source
        WHEN (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) IS NULL
          OR (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision)
             <> (SELECT case_id FROM candidate_offense WHERE id = NEW.candidate_id)
        BEGIN SELECT RAISE(ABORT, 'candidate offense source must belong to the same case'); END;

        CREATE TABLE IF NOT EXISTS candidate_offense_decision (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            candidate_id TEXT NOT NULL REFERENCES candidate_offense(id),
            decision TEXT NOT NULL CHECK(decision IN ('Adopted', 'Excluded', 'Restored')),
            decided_by TEXT NOT NULL CHECK(length(trim(decided_by)) > 0),
            decided_at TEXT NOT NULL,
            reason TEXT NOT NULL CHECK(length(trim(reason)) > 0),
            supersedes_decision_id TEXT REFERENCES candidate_offense_decision(id),
            created_at TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS candidate_offense_decision_candidate_idx ON candidate_offense_decision(candidate_id);
        CREATE TRIGGER IF NOT EXISTS candidate_offense_decision_no_update BEFORE UPDATE ON candidate_offense_decision
        BEGIN SELECT RAISE(ABORT, 'candidate offense decision is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_decision_no_delete BEFORE DELETE ON candidate_offense_decision
        BEGIN SELECT RAISE(ABORT, 'candidate offense decision is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_decision_same_case BEFORE INSERT ON candidate_offense_decision
        WHEN (SELECT case_id FROM candidate_offense WHERE id = NEW.candidate_id) IS NULL
          OR (SELECT case_id FROM candidate_offense WHERE id = NEW.candidate_id) <> NEW.case_id
          OR (NEW.supersedes_decision_id IS NOT NULL AND
              (SELECT candidate_id FROM candidate_offense_decision WHERE id = NEW.supersedes_decision_id) <> NEW.candidate_id)
        BEGIN SELECT RAISE(ABORT, 'candidate offense decision must belong to the same case and candidate'); END;

        CREATE TABLE IF NOT EXISTS reporter_claimed_offense (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            participant_id TEXT NOT NULL REFERENCES participant(id),
            offense_text TEXT NOT NULL CHECK(length(trim(offense_text)) > 0),
            source_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision > 0),
            start INTEGER NOT NULL CHECK(start >= 0),
            length INTEGER NOT NULL CHECK(length > 0),
            recorded_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS reporter_claimed_offense_no_update BEFORE UPDATE ON reporter_claimed_offense
        BEGIN SELECT RAISE(ABORT, 'reporter claimed offense is append only'); END;
        CREATE TRIGGER IF NOT EXISTS reporter_claimed_offense_no_delete BEFORE DELETE ON reporter_claimed_offense
        BEGIN SELECT RAISE(ABORT, 'reporter claimed offense is append only'); END;
        CREATE TRIGGER IF NOT EXISTS reporter_claimed_offense_same_case BEFORE INSERT ON reporter_claimed_offense
        WHEN (SELECT case_id FROM participant WHERE id = NEW.participant_id) IS NULL
          OR (SELECT case_id FROM participant WHERE id = NEW.participant_id) <> NEW.case_id
          OR (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) IS NULL
          OR (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'reporter claimed offense participant and source must belong to the same case'); END;
        """;

    /// <summary>新資料庫用：ALTER 兩欄後建立 v14 物件。</summary>
    private const string ContentSchemaV14 = ContentSchemaV14AlterFact + ContentSchemaV14AlterSource + ContentSchemaV14Objects;

    /// <summary>v13 → v14（T01）。先備份，DDL 與 PRAGMA user_version 收在同一交易內。</summary>
    private partial void Migrate13To14()
    {
        string backup = databasePath + ".migrate-v13-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        // 可重入：夾具可能已帶 v14 欄位而只有版本號被降回 13，ALTER 必須跳過而不是 duplicate column。
        var sql = new System.Text.StringBuilder();
        if (!ColumnExists(connection, transaction, "fact", "kind")) sql.Append(ContentSchemaV14AlterFact);
        if (!ColumnExists(connection, transaction, "source_record", "kind")) sql.Append(ContentSchemaV14AlterSource);
        sql.Append(ContentSchemaV14Objects);
        sql.Append("PRAGMA user_version = 14;");
        command.CommandText = sql.ToString();
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private static bool ColumnExists(SqliteConnection connection, SqliteTransaction transaction, string table, string column)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        // table 僅來自本檔常數，非使用者輸入；欄名以參數綁定。
        command.CommandText = $"SELECT COUNT(1) FROM pragma_table_info('{table}') WHERE name = $column";
        command.Parameters.AddWithValue("$column", column);
        return (long)(command.ExecuteScalar() ?? 0L) > 0;
    }

    /// <summary>
    /// 落庫 AI 候選罪名：必須回指產生它的 run、來源版本、輸入摘要與至少一個來源座標。
    /// 與 <see cref="AddAnalysisRun"/> 同交易由呼叫端負責（本方法自帶交易，兩者可先後呼叫）。
    /// </summary>
    public CandidateOffense AddCandidateOffense(
        CaseId caseId, string runId, long sourceRevision, string inputDigest,
        string offense, string? status, string? reasonsFor, string? reasonsAgainst,
        IReadOnlyList<SourceReference> sources, DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        ArgumentException.ThrowIfNullOrWhiteSpace(runId);
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        if (string.IsNullOrWhiteSpace(inputDigest) || inputDigest.Length != 64)
            throw new ArgumentException("input digest must be 64 hex characters.", nameof(inputDigest));
        ArgumentException.ThrowIfNullOrWhiteSpace(offense);
        if (status is not null and not "true" and not "false" and not "unknown")
            throw new ArgumentException("Status must be true, false or unknown.", nameof(status));
        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
            throw new ArgumentException("An AI candidate offense requires at least one source reference.", nameof(sources));

        var id = CandidateOffenseId.New();
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT COUNT(1) FROM case_record WHERE id = $case";
            exists.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            if ((long)(exists.ExecuteScalar() ?? 0L) != 1) throw new InvalidOperationException("Case not found.");
        }

        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO candidate_offense(id, case_id, run_id, source_revision, input_digest, offense, status,
                    reasons_for, reasons_against, origin, created_at)
                VALUES ($id, $case, $run, $rev, $digest, $offense, $status, $reasonsFor, $reasonsAgainst, 'Ai', $createdAt)
                """;
            insert.Parameters.AddWithValue("$id", id.Value.ToString("D"));
            insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            insert.Parameters.AddWithValue("$run", runId);
            insert.Parameters.AddWithValue("$rev", sourceRevision);
            insert.Parameters.AddWithValue("$digest", inputDigest);
            insert.Parameters.AddWithValue("$offense", offense);
            insert.Parameters.AddWithValue("$status", (object?)status ?? DBNull.Value);
            insert.Parameters.AddWithValue("$reasonsFor", (object?)reasonsFor ?? DBNull.Value);
            insert.Parameters.AddWithValue("$reasonsAgainst", (object?)reasonsAgainst ?? DBNull.Value);
            insert.Parameters.AddWithValue("$createdAt", NowO(recordedAt));
            if (insert.ExecuteNonQuery() != 1) throw new InvalidOperationException("Failed to insert candidate offense.");
        }

        foreach (var source in sources)
        {
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = """
                INSERT INTO candidate_offense_source(candidate_id, source_id, revision, start, length)
                VALUES ($id, $source, $revision, $start, $length)
                """;
            link.Parameters.AddWithValue("$id", id.Value.ToString("D"));
            link.Parameters.AddWithValue("$source", source.SourceId.Value.ToString("D"));
            link.Parameters.AddWithValue("$revision", source.Revision);
            link.Parameters.AddWithValue("$start", source.Start);
            link.Parameters.AddWithValue("$length", source.Length);
            link.ExecuteNonQuery();
        }

        transaction.Commit();
        return ReadCandidateOffense(connection, id.Value)!;
    }

    /// <summary>
    /// 承辦人對候選罪名做一次處分（採納／排除／恢復）。決策只追加一列，不 UPDATE 既有候選列。
    /// 非法轉移（例如重複採納）以 <see cref="InvalidOperationException"/> 拒絕。
    /// </summary>
    public CandidateOffense DecideCandidateOffense(
        CaseId caseId, Guid candidateId, OffenseDisposition decision,
        string decidedBy, string reason, DateTimeOffset decidedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(decidedBy);
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        if (decision is not (OffenseDisposition.Adopted or OffenseDisposition.Excluded or OffenseDisposition.Restored))
            throw new ArgumentException("Decision must be Adopted, Excluded or Restored.", nameof(decision));

        CandidateOffense? lookedUp;
        using (var lookup = Connect()) lookedUp = ReadCandidateOffense(lookup, candidateId);
        var current = lookedUp ?? throw new KeyNotFoundException("Candidate offense not found.");
        if (current.CaseId != caseId.Value) throw new InvalidOperationException("Candidate offense belongs to another case.");
        if (current.Disposition == decision) throw new InvalidOperationException($"Candidate offense is already {decision}.");

        Guid? previousDecisionId = LatestDecisionId(caseId, candidateId);
        var decisionId = Guid.NewGuid();
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO candidate_offense_decision(id, case_id, candidate_id, decision, decided_by, decided_at,
                reason, supersedes_decision_id, created_at)
            VALUES ($id, $case, $candidate, $decision, $by, $at, $reason, $previous, $createdAt)
            """;
        insert.Parameters.AddWithValue("$id", decisionId.ToString("D"));
        insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$candidate", candidateId.ToString("D"));
        insert.Parameters.AddWithValue("$decision", decision.ToString());
        insert.Parameters.AddWithValue("$by", decidedBy);
        insert.Parameters.AddWithValue("$at", NowO(decidedAt));
        insert.Parameters.AddWithValue("$reason", reason);
        insert.Parameters.AddWithValue("$previous", (object?)previousDecisionId?.ToString("D") ?? DBNull.Value);
        insert.Parameters.AddWithValue("$createdAt", NowO(DateTimeOffset.UtcNow));
        if (insert.ExecuteNonQuery() != 1) throw new InvalidOperationException("Failed to record candidate offense decision.");
        transaction.Commit();
        return ReadCandidateOffense(connection, candidateId)!;
    }

    /// <summary>讀取本案全部候選罪名（含最新處分與來源座標）。
    /// 效能：固定 3 次批量查詢分組（候選／處分／來源），取代逐筆 1+3N 往返；順序語意同 ReadCandidateOffense。</summary>
    public IReadOnlyList<CandidateOffense> ListCandidateOffenses(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        var rows = new List<(Guid Id, string RunId, long SourceRevision, string InputDigest, string Offense,
            string? Status, string? ReasonsFor, string? ReasonsAgainst, string Origin, string CreatedAt)>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT id, run_id, source_revision, input_digest, offense, status, reasons_for, reasons_against,
                       origin, created_at
                FROM candidate_offense WHERE case_id = $case ORDER BY created_at, rowid
                """;
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                rows.Add((Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetInt64(2),
                    reader.GetString(3), reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetString(5),
                    reader.IsDBNull(6) ? null : reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.GetString(8), reader.GetString(9)));
            }
        }
        if (rows.Count == 0) return [];

        const string caseCandidates = "SELECT id FROM candidate_offense WHERE case_id = $case";
        var decisionsByCandidate = new Dictionary<Guid, List<CandidateOffenseDecision>>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT candidate_id, id, decision, decided_by, decided_at, reason, supersedes_decision_id, created_at
                FROM candidate_offense_decision WHERE candidate_id IN (__CANDIDATES__) ORDER BY rowid
                """.Replace("__CANDIDATES__", caseCandidates);
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var candidateId = Guid.Parse(reader.GetString(0));
                if (!decisionsByCandidate.TryGetValue(candidateId, out var list))
                    decisionsByCandidate[candidateId] = list = [];
                list.Add(new CandidateOffenseDecision(
                    Guid.Parse(reader.GetString(1)), caseId.Value, candidateId,
                    Enum.Parse<OffenseDisposition>(reader.GetString(2)), reader.GetString(3), ParseO(reader.GetString(4)),
                    reader.GetString(5), reader.IsDBNull(6) ? null : Guid.Parse(reader.GetString(6)), ParseO(reader.GetString(7))));
            }
        }

        var sourcesByCandidate = new Dictionary<Guid, List<SourceReference>>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT candidate_id, source_id, revision, start, length
                FROM candidate_offense_source WHERE candidate_id IN (__CANDIDATES__) ORDER BY rowid
                """.Replace("__CANDIDATES__", caseCandidates);
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var candidateId = Guid.Parse(reader.GetString(0));
                if (!sourcesByCandidate.TryGetValue(candidateId, out var list))
                    sourcesByCandidate[candidateId] = list = [];
                list.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(1))),
                    reader.GetInt64(2), reader.GetInt32(3), reader.GetInt32(4)));
            }
        }

        var result = new List<CandidateOffense>(rows.Count);
        foreach (var row in rows)
        {
            var decisions = decisionsByCandidate.TryGetValue(row.Id, out var found) ? found : [];
            var latest = decisions.LastOrDefault();
            var adopted = decisions.LastOrDefault(d => d.Decision == OffenseDisposition.Adopted);
            var excluded = decisions.LastOrDefault(d => d.Decision == OffenseDisposition.Excluded);
            var restored = decisions.LastOrDefault(d => d.Decision == OffenseDisposition.Restored);
            result.Add(new CandidateOffense(
                row.Id, caseId.Value, row.Offense, row.Status, row.ReasonsFor, row.ReasonsAgainst,
                latest?.Decision ?? OffenseDisposition.Undecided,
                ParseO(row.CreatedAt),
                adopted?.DecidedAt, excluded?.DecidedAt, restored?.DecidedAt,
                adopted?.DecidedBy, excluded?.DecidedBy, restored?.DecidedBy,
                row.RunId, row.SourceRevision, row.InputDigest, row.Origin, latest?.Reason,
                sourcesByCandidate.TryGetValue(row.Id, out var sources) ? sources.AsReadOnly() : []));
        }
        return result.AsReadOnly();
    }

    /// <summary>讀取本案候選罪名的完整決策歷史（append-only）。</summary>
    public IReadOnlyList<CandidateOffenseDecision> ListCandidateOffenseHistory(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, case_id, candidate_id, decision, decided_by, decided_at, reason, supersedes_decision_id, created_at
            FROM candidate_offense_decision WHERE case_id = $case ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<CandidateOffenseDecision>();
        while (reader.Read())
        {
            result.Add(new CandidateOffenseDecision(
                Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1)), Guid.Parse(reader.GetString(2)),
                Enum.Parse<OffenseDisposition>(reader.GetString(3)), reader.GetString(4), ParseO(reader.GetString(5)),
                reader.GetString(6), reader.IsDBNull(7) ? null : Guid.Parse(reader.GetString(7)), ParseO(reader.GetString(8))));
        }
        return result.AsReadOnly();
    }

    /// <summary>新增報案人主張的提告罪名（與 AI 候選分離；只追加）。</summary>
    public ReporterClaimedOffense AddReporterClaimedOffense(
        CaseId caseId, ParticipantId participantId, string offenseText, SourceReference source, DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (participantId.Value == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(participantId));
        ArgumentException.ThrowIfNullOrWhiteSpace(offenseText);
        ArgumentNullException.ThrowIfNull(source);

        var id = Guid.NewGuid();
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO reporter_claimed_offense(id, case_id, participant_id, offense_text, source_id, revision, start, length, recorded_at)
            VALUES ($id, $case, $participant, $text, $source, $revision, $start, $length, $at)
            """;
        insert.Parameters.AddWithValue("$id", id.ToString("D"));
        insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$participant", participantId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$text", offenseText);
        insert.Parameters.AddWithValue("$source", source.SourceId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$revision", source.Revision);
        insert.Parameters.AddWithValue("$start", source.Start);
        insert.Parameters.AddWithValue("$length", source.Length);
        insert.Parameters.AddWithValue("$at", NowO(recordedAt));
        if (insert.ExecuteNonQuery() != 1) throw new InvalidOperationException("Failed to insert reporter claimed offense.");
        transaction.Commit();
        return new ReporterClaimedOffense(id, caseId, participantId, offenseText, source, recordedAt);
    }

    /// <summary>讀取本案報案人主張的提告罪名（只讀；append-only）。</summary>
    public IReadOnlyList<ReporterClaimedOffense> ListReporterClaimedOffenses(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, participant_id, offense_text, source_id, revision, start, length, recorded_at
            FROM reporter_claimed_offense WHERE case_id = $case ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<ReporterClaimedOffense>();
        while (reader.Read())
        {
            result.Add(new ReporterClaimedOffense(
                Guid.Parse(reader.GetString(0)), caseId, new ParticipantId(Guid.Parse(reader.GetString(1))),
                reader.GetString(2),
                new SourceReference(new SourceId(Guid.Parse(reader.GetString(3))), reader.GetInt64(4), reader.GetInt32(5), reader.GetInt32(6)),
                ParseO(reader.GetString(7))));
        }
        return result.AsReadOnly();
    }

    private Guid? LatestDecisionId(CaseId caseId, Guid candidateId)
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id FROM candidate_offense_decision
            WHERE case_id = $case AND candidate_id = $candidate ORDER BY rowid DESC LIMIT 1
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$candidate", candidateId.ToString("D"));
        string? id = command.ExecuteScalar() as string;
        return id is null ? null : Guid.Parse(id);
    }

    private CandidateOffense? ReadCandidateOffense(SqliteConnection connection, Guid id)
    {
        Guid caseId;
        string runId, offense, origin, createdAt;
        long sourceRevision;
        string inputDigest;
        string? status, reasonsFor, reasonsAgainst;
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT case_id, run_id, source_revision, input_digest, offense, status, reasons_for, reasons_against, origin, created_at
                FROM candidate_offense WHERE id = $id
                """;
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            using var reader = command.ExecuteReader();
            if (!reader.Read()) return null;
            caseId = Guid.Parse(reader.GetString(0));
            runId = reader.GetString(1);
            sourceRevision = reader.GetInt64(2);
            inputDigest = reader.GetString(3);
            offense = reader.GetString(4);
            status = reader.IsDBNull(5) ? null : reader.GetString(5);
            reasonsFor = reader.IsDBNull(6) ? null : reader.GetString(6);
            reasonsAgainst = reader.IsDBNull(7) ? null : reader.GetString(7);
            origin = reader.GetString(8);
            createdAt = reader.GetString(9);
        }

        var decisions = new List<CandidateOffenseDecision>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT id, decision, decided_by, decided_at, reason, supersedes_decision_id, created_at
                FROM candidate_offense_decision WHERE candidate_id = $id ORDER BY rowid
                """;
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                decisions.Add(new CandidateOffenseDecision(
                    Guid.Parse(reader.GetString(0)), caseId, id,
                    Enum.Parse<OffenseDisposition>(reader.GetString(1)), reader.GetString(2), ParseO(reader.GetString(3)),
                    reader.GetString(4), reader.IsDBNull(5) ? null : Guid.Parse(reader.GetString(5)), ParseO(reader.GetString(6))));
            }
        }

        var sources = new List<SourceReference>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT source_id, revision, start, length FROM candidate_offense_source
                WHERE candidate_id = $id ORDER BY rowid
                """;
            command.Parameters.AddWithValue("$id", id.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                sources.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(0))), reader.GetInt64(1), reader.GetInt32(2), reader.GetInt32(3)));
            }
        }

        var latest = decisions.LastOrDefault();
        var adopted = decisions.LastOrDefault(d => d.Decision == OffenseDisposition.Adopted);
        var excluded = decisions.LastOrDefault(d => d.Decision == OffenseDisposition.Excluded);
        var restored = decisions.LastOrDefault(d => d.Decision == OffenseDisposition.Restored);

        return new CandidateOffense(
            id, caseId, offense, status, reasonsFor, reasonsAgainst,
            latest?.Decision ?? OffenseDisposition.Undecided,
            ParseO(createdAt),
            adopted?.DecidedAt, excluded?.DecidedAt, restored?.DecidedAt,
            adopted?.DecidedBy, excluded?.DecidedBy, restored?.DecidedBy,
            runId, sourceRevision, inputDigest, origin, latest?.Reason, sources.AsReadOnly());
    }
}
