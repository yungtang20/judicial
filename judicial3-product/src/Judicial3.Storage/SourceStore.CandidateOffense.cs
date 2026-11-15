using System.Globalization;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// 票 Core 04（舊票 05）：候選罪名／要件／法源的人工採納、排除與恢復。
/// Schema v14 的 DDL、遷移與資料存取都在本檔。
///
/// 候選罪名由承辦人人工新增、採納、排除或恢復；AI 研判不可直接決定辦案方向，
/// 且「報案人主張」與「承辦人確認」為不同欄位（P12 防線）。
/// 所有列表均為 append-only：採納／排除／恢復不刪除舊列，而是改寫 Disposition 與時間戳，
/// 並保留人工操作者（AdoptedBy／ExcludedBy／RestoredBy）供追溯。
/// </summary>
public sealed partial class SourceStore
{
    /// <summary>v14（票 Core 04）：candidate_offense 表與採納／排除／恢復防線。</summary>
    private const string ContentSchemaV14 = """
        CREATE TABLE IF NOT EXISTS candidate_offense (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            offense TEXT NOT NULL CHECK(length(trim(offense)) > 0),
            status TEXT CHECK(status IS NULL OR status IN ('true', 'false', 'unknown')),
            reasons_for TEXT,
            reasons_against TEXT,
            disposition TEXT NOT NULL CHECK(disposition IN ('Undecided', 'Adopted', 'Excluded', 'Restored')),
            created_at TEXT NOT NULL,
            adopted_at TEXT,
            adopted_by TEXT,
            excluded_at TEXT,
            excluded_by TEXT,
            restored_at TEXT,
            restored_by TEXT
        );
        CREATE INDEX IF NOT EXISTS candidate_offense_case_idx ON candidate_offense(case_id);
        CREATE TRIGGER IF NOT EXISTS candidate_offense_no_delete BEFORE DELETE ON candidate_offense
        BEGIN SELECT RAISE(ABORT, 'candidate offense is append only'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_disposition_transition BEFORE UPDATE OF disposition ON candidate_offense
        WHEN NOT (
            (OLD.disposition = NEW.disposition)
            OR (OLD.disposition = 'Undecided' AND NEW.disposition IN ('Adopted', 'Excluded'))
            OR (OLD.disposition = 'Adopted' AND NEW.disposition IN ('Excluded', 'Restored'))
            OR (OLD.disposition = 'Excluded' AND NEW.disposition = 'Restored')
        )
        BEGIN SELECT RAISE(ABORT, 'invalid candidate offense disposition transition'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_adopted_requires_meta BEFORE UPDATE OF disposition ON candidate_offense
        WHEN NEW.disposition = 'Adopted' AND (NEW.adopted_at IS NULL OR NEW.adopted_by IS NULL)
        BEGIN SELECT RAISE(ABORT, 'adopted candidate offense requires adopted_at and adopted_by'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_excluded_requires_meta BEFORE UPDATE OF disposition ON candidate_offense
        WHEN NEW.disposition = 'Excluded' AND (NEW.excluded_at IS NULL OR NEW.excluded_by IS NULL)
        BEGIN SELECT RAISE(ABORT, 'excluded candidate offense requires excluded_at and excluded_by'); END;
        CREATE TRIGGER IF NOT EXISTS candidate_offense_restored_requires_meta BEFORE UPDATE OF disposition ON candidate_offense
        WHEN NEW.disposition = 'Restored' AND (NEW.restored_at IS NULL OR NEW.restored_by IS NULL)
        BEGIN SELECT RAISE(ABORT, 'restored candidate offense requires restored_at and restored_by'); END;
        """;

    /// <summary>v13 → v14（票 Core 04）。先備份，DDL 與 PRAGMA user_version 收在同一交易內。</summary>
    private partial void Migrate13To14()
    {
        string backup = databasePath + ".migrate-v13-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV14 + "PRAGMA user_version = 14;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>承辦人新增候選罪名（Undecided）。</summary>
    public CandidateOffense AddCandidateOffense(CaseId caseId, string offense, string? status, string? reasonsFor, string? reasonsAgainst, DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        ArgumentException.ThrowIfNullOrWhiteSpace(offense);
        if (status is not null and not "true" and not "false" and not "unknown")
            throw new ArgumentException("Status must be true, false or unknown.", nameof(status));

        var id = CandidateOffenseId.New();
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = "SELECT COUNT(1) FROM case_record WHERE id = $case";
        exists.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        if ((long)(exists.ExecuteScalar() ?? 0L) != 1) throw new InvalidOperationException("Case not found.");

        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO candidate_offense(id, case_id, offense, status, reasons_for, reasons_against, disposition, created_at)
            VALUES ($id, $case, $offense, $status, $reasonsFor, $reasonsAgainst, 'Undecided', $createdAt)
            """;
        insert.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$offense", offense);
        insert.Parameters.AddWithValue("$status", (object?)status ?? DBNull.Value);
        insert.Parameters.AddWithValue("$reasonsFor", (object?)reasonsFor ?? DBNull.Value);
        insert.Parameters.AddWithValue("$reasonsAgainst", (object?)reasonsAgainst ?? DBNull.Value);
        insert.Parameters.AddWithValue("$createdAt", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        if (insert.ExecuteNonQuery() != 1) throw new InvalidOperationException("Failed to insert candidate offense.");
        transaction.Commit();
        return ReadCandidateOffense(connection, id.Value)!;
    }

    /// <summary>承辦人採納候選罪名。</summary>
    public CandidateOffense AdoptCandidateOffense(Guid offenseId, DateTimeOffset adoptedAt, string? adoptedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adoptedBy);
        var current = ReadCandidateOffense(connection: Connect(), offenseId) ?? throw new KeyNotFoundException("Candidate offense not found.");
        if (current.Disposition == OffenseDisposition.Adopted) throw new InvalidOperationException("Candidate offense is already adopted.");
        if (current.Disposition == OffenseDisposition.Restored) throw new InvalidOperationException("Only an undecided or excluded candidate offense can be adopted.");
        return ChangeDisposition(offenseId, OffenseDisposition.Adopted, adoptedAt, adoptedBy, null, null, null, null);
    }

    /// <summary>承辦人排除候選罪名。</summary>
    public CandidateOffense ExcludeCandidateOffense(Guid offenseId, DateTimeOffset excludedAt, string? excludedBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(excludedBy);
        var current = ReadCandidateOffense(connection: Connect(), offenseId) ?? throw new KeyNotFoundException("Candidate offense not found.");
        if (current.Disposition == OffenseDisposition.Excluded) throw new InvalidOperationException("Candidate offense is already excluded.");
        if (current.Disposition == OffenseDisposition.Restored) throw new InvalidOperationException("Only an undecided or adopted candidate offense can be excluded.");
        return ChangeDisposition(offenseId, OffenseDisposition.Excluded, null, null, excludedAt, excludedBy, null, null);
    }

    /// <summary>承辦人恢復候選罪名。</summary>
    public CandidateOffense RestoreCandidateOffense(Guid offenseId, DateTimeOffset restoredAt, string? restoredBy)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(restoredBy);
        var current = ReadCandidateOffense(connection: Connect(), offenseId) ?? throw new KeyNotFoundException("Candidate offense not found.");
        if (current.Disposition == OffenseDisposition.Restored) throw new InvalidOperationException("Candidate offense is already restored.");
        if (current.Disposition != OffenseDisposition.Excluded) throw new InvalidOperationException("Only an excluded candidate offense can be restored.");
        return ChangeDisposition(offenseId, OffenseDisposition.Restored, null, null, null, null, restoredAt, restoredBy);
    }

    /// <summary>讀取本案全部候選罪名。</summary>
    public IReadOnlyList<CandidateOffense> ListCandidateOffenses(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, case_id, offense, status, reasons_for, reasons_against, disposition,
                   created_at, adopted_at, excluded_at, restored_at, adopted_by, excluded_by, restored_by
            FROM candidate_offense WHERE case_id = $case ORDER BY created_at
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<CandidateOffense>();
        while (reader.Read())
            result.Add(ReadCandidateOffense(reader));
        return result.AsReadOnly();
    }

    private CandidateOffense ChangeDisposition(Guid offenseId, OffenseDisposition disposition,
        DateTimeOffset? adoptedAt, string? adoptedBy, DateTimeOffset? excludedAt, string? excludedBy,
        DateTimeOffset? restoredAt, string? restoredBy)
    {
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        string? timeCol = disposition switch
        {
            OffenseDisposition.Adopted => "adopted_at",
            OffenseDisposition.Excluded => "excluded_at",
            OffenseDisposition.Restored => "restored_at",
            _ => throw new InvalidOperationException("Unknown disposition.")
        };
        string? byCol = disposition switch
        {
            OffenseDisposition.Adopted => "adopted_by",
            OffenseDisposition.Excluded => "excluded_by",
            OffenseDisposition.Restored => "restored_by",
            _ => throw new InvalidOperationException("Unknown disposition.")
        };
        command.CommandText = """
            UPDATE candidate_offense
            SET disposition = $disp, {timeCol} = $time, {byCol} = $by
            WHERE id = $id
            """.Replace("{timeCol}", timeCol).Replace("{byCol}", byCol);
        command.Parameters.AddWithValue("$disp", disposition.ToString());
        command.Parameters.AddWithValue("$time", (object?)(adoptedAt ?? excludedAt ?? restoredAt)?.ToString("O", CultureInfo.InvariantCulture) ?? DBNull.Value);
        command.Parameters.AddWithValue("$by", (object?)(adoptedBy ?? excludedBy ?? restoredBy) ?? DBNull.Value);
        command.Parameters.AddWithValue("$id", offenseId.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new KeyNotFoundException("Candidate offense not found.");
        transaction.Commit();
        return ReadCandidateOffense(connection, offenseId)!;
    }

    private static CandidateOffense ReadCandidateOffense(SqliteDataReader reader)
    {
        return new CandidateOffense(
            Guid.Parse(reader.GetString(0)),
            Guid.Parse(reader.GetString(1)),
            reader.GetString(2),
            reader.IsDBNull(3) ? null : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.IsDBNull(5) ? null : reader.GetString(5),
            Enum.Parse<OffenseDisposition>(reader.GetString(6)),
            ParseO(reader.GetString(7)),
            reader.IsDBNull(8) ? null : ParseO(reader.GetString(8)),
            reader.IsDBNull(9) ? null : ParseO(reader.GetString(9)),
            reader.IsDBNull(10) ? null : ParseO(reader.GetString(10)),
            reader.IsDBNull(11) ? null : reader.GetString(11),
            reader.IsDBNull(12) ? null : reader.GetString(12),
            reader.IsDBNull(13) ? null : reader.GetString(13));
    }

    private CandidateOffense? ReadCandidateOffense(SqliteConnection connection, Guid id)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, case_id, offense, status, reasons_for, reasons_against, disposition,
                   created_at, adopted_at, excluded_at, restored_at, adopted_by, excluded_by, restored_by
            FROM candidate_offense WHERE id = $id
            """;
        command.Parameters.AddWithValue("$id", id.ToString("D"));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return ReadCandidateOffense(reader);
    }
}
