using System.Globalization;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// v19（G5 第 4 階段）：核心爭點與證據缺口持久化。
/// 與現有分析元素多對多關聯；爭點與缺口一律追加，不覆寫。
/// 每個案件可有多個爭點；爭點可關聯多個構成要件與候選罪名；缺口可連到多個爭點與要件。
/// </summary>
public sealed partial class SourceStore
{
    /// <summary>v19：核心爭點與證據缺口表。</summary>
    private const string ContentSchemaV19 = """
        CREATE TABLE IF NOT EXISTS issue_record (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            run_id TEXT,
            kind TEXT NOT NULL CHECK(kind IN ('Fact', 'Law')),
            text TEXT NOT NULL CHECK(length(trim(text)) > 0),
            status TEXT NOT NULL CHECK(status IN ('Uninvestigated', 'Investigating', 'Clarified', 'Conflicting')),
            created_at TEXT NOT NULL,
            confirmed_by TEXT,
            confirmed_at TEXT,
            superseded_by TEXT REFERENCES issue_record(id)
        );
        CREATE TABLE IF NOT EXISTS issue_status_change (
            id TEXT PRIMARY KEY NOT NULL,
            issue_id TEXT NOT NULL REFERENCES issue_record(id),
            status TEXT NOT NULL CHECK(status IN ('Uninvestigated', 'Investigating', 'Clarified', 'Conflicting')),
            basis TEXT NOT NULL CHECK(length(trim(basis)) > 0),
            recorded_by TEXT NOT NULL CHECK(length(trim(recorded_by)) > 0),
            recorded_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS issue_element_link (
            element_id TEXT NOT NULL,
            offense TEXT NOT NULL CHECK(length(trim(offense)) > 0),
            element TEXT NOT NULL CHECK(length(trim(element)) > 0),
            issue_id TEXT NOT NULL REFERENCES issue_record(id),
            PRIMARY KEY (element_id, issue_id)
        );
        CREATE TABLE IF NOT EXISTS gap_record (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            run_id TEXT,
            category TEXT NOT NULL CHECK(category IN ('SubjectiveEvidence', 'ObjectiveTrace', 'ProcedureCheck')),
            text TEXT NOT NULL CHECK(length(trim(text)) > 0),
            status TEXT NOT NULL CHECK(status IN ('Open', 'Obtained', 'Unavailable')),
            created_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS gap_status_change (
            id TEXT PRIMARY KEY NOT NULL,
            gap_id TEXT NOT NULL REFERENCES gap_record(id),
            status TEXT NOT NULL CHECK(status IN ('Open', 'Obtained', 'Unavailable')),
            basis TEXT NOT NULL CHECK(length(trim(basis)) > 0),
            recorded_by TEXT NOT NULL CHECK(length(trim(recorded_by)) > 0),
            recorded_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS gap_issue_link (
            gap_id TEXT NOT NULL REFERENCES gap_record(id),
            issue_id TEXT NOT NULL REFERENCES issue_record(id),
            PRIMARY KEY (gap_id, issue_id)
        );
        CREATE TABLE IF NOT EXISTS gap_element_link (
            gap_id TEXT NOT NULL REFERENCES gap_record(id),
            element_id TEXT NOT NULL,
            PRIMARY KEY (gap_id, element_id)
        );
        CREATE TRIGGER IF NOT EXISTS issue_no_delete BEFORE DELETE ON issue_record BEGIN SELECT RAISE(ABORT, 'issue is append only'); END;
        CREATE TRIGGER IF NOT EXISTS issue_no_rewrite BEFORE UPDATE OF id, case_id, kind, text, created_at ON issue_record
            BEGIN SELECT RAISE(ABORT, 'issue identity is append only'); END;
        CREATE TRIGGER IF NOT EXISTS issue_status_change_no_delete BEFORE DELETE ON issue_status_change
            BEGIN SELECT RAISE(ABORT, 'issue status history is append only'); END;
        CREATE TRIGGER IF NOT EXISTS gap_no_delete BEFORE DELETE ON gap_record BEGIN SELECT RAISE(ABORT, 'gap is append only'); END;
        CREATE TRIGGER IF NOT EXISTS gap_no_rewrite BEFORE UPDATE OF id, case_id, category, text, created_at ON gap_record
            BEGIN SELECT RAISE(ABORT, 'gap identity is append only'); END;
        CREATE TRIGGER IF NOT EXISTS gap_status_change_no_delete BEFORE DELETE ON gap_status_change
            BEGIN SELECT RAISE(ABORT, 'gap status history is append only'); END;
        PRAGMA user_version = 19;
        """;

    public IssueRecord AddIssue(
        CaseId caseId, Guid? runId, IssueKind kind, string text, DateTimeOffset createdAt,
        IReadOnlyList<Guid> elementIds, IReadOnlyList<string> candidateOffenseIds,
        IReadOnlyList<SourceReference> basisQuotes)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var issue = new IssueRecord(
            IssueId.New(), caseId, runId, text, kind, IssueStatus.Uninvestigated, createdAt,
            null, null, null, elementIds, candidateOffenseIds, basisQuotes);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO issue_record(id, case_id, run_id, kind, text, status, created_at, confirmed_by, confirmed_at, superseded_by)
            VALUES ($id, $case, $run, $kind, $text, 'Uninvestigated', $created, NULL, NULL, NULL)
            """;
        command.Parameters.AddWithValue("$id", issue.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$run", (object?)runId?.ToString("D") ?? DBNull.Value);
        command.Parameters.AddWithValue("$kind", kind == IssueKind.Fact ? "Fact" : "Law");
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$created", createdAt.ToString("O", CultureInfo.InvariantCulture));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Failed to insert issue record.");

        foreach (var elementId in elementIds)
        {
            command.CommandText = """
                INSERT OR IGNORE INTO issue_element_link(element_id, offense, element, issue_id)
                VALUES ($eid, $offense, $element, $issue)
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$eid", elementId.ToString("D"));
            command.Parameters.AddWithValue("$offense", "");
            command.Parameters.AddWithValue("$element", "");
            command.Parameters.AddWithValue("$issue", issue.Id.Value.ToString("D"));
            command.ExecuteNonQuery();
        }

        foreach (var offenseId in candidateOffenseIds)
        {
            command.CommandText = """
                INSERT OR IGNORE INTO issue_element_link(element_id, offense, element, issue_id)
                VALUES ($eid, $offense, $element, $issue)
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$eid", Guid.NewGuid().ToString("D"));
            command.Parameters.AddWithValue("$offense", offenseId);
            command.Parameters.AddWithValue("$element", "候選罪名關聯");
            command.Parameters.AddWithValue("$issue", issue.Id.Value.ToString("D"));
            command.ExecuteNonQuery();
        }

        foreach (var quote in basisQuotes)
        {
            command.CommandText = """
                INSERT OR IGNORE INTO issue_element_link(element_id, offense, element, issue_id)
                VALUES ($eid, $offense, $element, $issue)
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$eid", Guid.NewGuid().ToString("D"));
            command.Parameters.AddWithValue("$offense", "引用來源");
            command.Parameters.AddWithValue("$element", $"{quote.SourceId.Value}:{quote.Revision}:{quote.Start},{quote.Length}");
            command.Parameters.AddWithValue("$issue", issue.Id.Value.ToString("D"));
            command.ExecuteNonQuery();
        }

        command.CommandText = """
            INSERT INTO issue_status_change(id, issue_id, status, basis, recorded_by, recorded_at)
            VALUES ($id, $issue, 'Uninvestigated', $basis, $by, $at)
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$issue", issue.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$status", "Uninvestigated");
        command.Parameters.AddWithValue("$basis", "初次建立");
        command.Parameters.AddWithValue("$by", "系統");
        command.Parameters.AddWithValue("$at", createdAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();

        transaction.Commit();
        return issue;
    }

    public void UpdateIssueStatus(
        CaseId caseId, IssueId issueId, IssueStatus newStatus, string basis, string recordedBy, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(basis);
        ArgumentException.ThrowIfNullOrWhiteSpace(recordedBy);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT status FROM issue_record WHERE id = $issue AND case_id = $case
            """;
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        var current = (string?)command.ExecuteScalar();
        if (current is null) throw new KeyNotFoundException("Issue not found in this case.");
        if (!IssueStatusTransitions.CanTransition(Enum.Parse<IssueStatus>(current), newStatus))
            throw new InvalidOperationException($"Invalid issue status transition from {current} to {newStatus}.");

        command.CommandText = """
            UPDATE issue_record SET status = $status WHERE id = $issue AND case_id = $case
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$status", newStatus.ToString());
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.ExecuteNonQuery();

        command.CommandText = """
            INSERT INTO issue_status_change(id, issue_id, status, basis, recorded_by, recorded_at)
            VALUES ($id, $issue, $status, $basis, $by, $at)
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        command.Parameters.AddWithValue("$status", newStatus.ToString());
        command.Parameters.AddWithValue("$basis", basis);
        command.Parameters.AddWithValue("$by", recordedBy);
        command.Parameters.AddWithValue("$at", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();

        transaction.Commit();
    }

    public void ConfirmIssue(
        CaseId caseId, IssueId issueId, string confirmedBy, DateTimeOffset confirmedAt,
        IssueId? supersededBy = null)
    {
        if (confirmedBy == null) throw new ArgumentNullException(nameof(confirmedBy));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE issue_record
            SET status = 'Clarified', confirmed_by = $by, confirmed_at = $at, superseded_by = $sup
            WHERE id = $issue AND case_id = $case AND status <> 'Conflicting' AND confirmed_at IS NULL
            """;
        command.Parameters.AddWithValue("$by", confirmedBy);
        command.Parameters.AddWithValue("$at", confirmedAt.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$sup", (object?)supersededBy?.Value.ToString("D") ?? DBNull.Value);
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Issue missing, already confirmed, or conflicting.");

        command.CommandText = """
            INSERT INTO issue_status_change(id, issue_id, status, basis, recorded_by, recorded_at)
            VALUES ($id, $issue, 'Clarified', $basis, $by, $at)
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        command.Parameters.AddWithValue("$basis", supersededBy is null ? "人工確認爭點" : $"由 {supersededBy.Value.Value} 取代");
        command.Parameters.AddWithValue("$by", confirmedBy);
        command.Parameters.AddWithValue("$at", confirmedAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();

        transaction.Commit();
    }

    public GapRecord AddGap(
        CaseId caseId, Guid? runId, GapCategory category, string text, DateTimeOffset createdAt,
        IReadOnlyList<IssueId> issueIds, IReadOnlyList<Guid> elementIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        var gap = new GapRecord(
            GapId.New(), caseId, runId, category, text, GapStatus.Open,
            issueIds, elementIds);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO gap_record(id, case_id, run_id, category, text, status, created_at)
            VALUES ($id, $case, $run, $category, $text, 'Open', $created)
            """;
        command.Parameters.AddWithValue("$id", gap.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$run", (object?)runId?.ToString("D") ?? DBNull.Value);
        command.Parameters.AddWithValue("$category", category switch
        {
            GapCategory.SubjectiveEvidence => "SubjectiveEvidence",
            GapCategory.ObjectiveTrace => "ObjectiveTrace",
            GapCategory.ProcedureCheck => "ProcedureCheck",
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        });
        command.Parameters.AddWithValue("$text", text);
        command.Parameters.AddWithValue("$created", createdAt.ToString("O", CultureInfo.InvariantCulture));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Failed to insert gap record.");

        foreach (var issueId in issueIds)
        {
            command.CommandText = "SELECT 1 FROM issue_record WHERE id = $issue AND case_id = $case";
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            if (command.ExecuteScalar() is null)
                throw new InvalidOperationException("Gap issue link must reference an issue in the same case.");

            command.CommandText = """
                INSERT OR IGNORE INTO gap_issue_link(gap_id, issue_id)
                VALUES ($gap, $issue)
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$gap", gap.Id.Value.ToString("D"));
            command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
            command.ExecuteNonQuery();
        }

        foreach (var elementId in elementIds)
        {
            command.CommandText = """
                INSERT OR IGNORE INTO gap_element_link(gap_id, element_id)
                VALUES ($gap, $element)
                """;
            command.Parameters.Clear();
            command.Parameters.AddWithValue("$gap", gap.Id.Value.ToString("D"));
            command.Parameters.AddWithValue("$element", elementId.ToString("D"));
            command.ExecuteNonQuery();
        }

        command.CommandText = """
            INSERT INTO gap_status_change(id, gap_id, status, basis, recorded_by, recorded_at)
            VALUES ($id, $gap, 'Open', $basis, $by, $at)
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$gap", gap.Id.Value.ToString("D"));
        command.Parameters.AddWithValue("$status", "Open");
        command.Parameters.AddWithValue("$basis", "初次建立");
        command.Parameters.AddWithValue("$by", "系統");
        command.Parameters.AddWithValue("$at", createdAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();

        transaction.Commit();
        return gap;
    }

    public void UpdateGapStatus(
        CaseId caseId, GapId gapId, GapStatus newStatus, string basis, string recordedBy, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(basis);
        ArgumentException.ThrowIfNullOrWhiteSpace(recordedBy);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT status FROM gap_record WHERE id = $gap AND case_id = $case
            """;
        command.Parameters.AddWithValue("$gap", gapId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        var current = (string?)command.ExecuteScalar();
        if (current is null) throw new KeyNotFoundException("Gap not found in this case.");

        command.CommandText = """
            UPDATE gap_record SET status = $status WHERE id = $gap AND case_id = $case
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$status", newStatus switch
        {
            GapStatus.Open => "Open",
            GapStatus.Obtained => "Obtained",
            GapStatus.Unavailable => "Unavailable",
            _ => throw new ArgumentOutOfRangeException(nameof(newStatus))
        });
        command.Parameters.AddWithValue("$gap", gapId.Value.ToString("D"));
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.ExecuteNonQuery();

        command.CommandText = """
            INSERT INTO gap_status_change(id, gap_id, status, basis, recorded_by, recorded_at)
            VALUES ($id, $gap, $status, $basis, $by, $at)
            """;
        command.Parameters.Clear();
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$gap", gapId.Value.ToString("D"));
        command.Parameters.AddWithValue("$status", newStatus.ToString());
        command.Parameters.AddWithValue("$basis", basis);
        command.Parameters.AddWithValue("$by", recordedBy);
        command.Parameters.AddWithValue("$at", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();

        transaction.Commit();
    }

    public IReadOnlyList<IssueRecord> ListIssues(CaseId caseId)
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, run_id, kind, text, status, created_at, confirmed_by, confirmed_at, superseded_by
            FROM issue_record WHERE case_id = $case ORDER BY created_at, rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<IssueRecord>();
        while (reader.Read())
        {
            var id = new IssueId(Guid.Parse(reader.GetString(0)));
            Guid? runId = reader.IsDBNull(1) ? null : Guid.Parse(reader.GetString(1));
            var kind = Enum.Parse<IssueKind>(reader.GetString(2));
            var text = reader.GetString(3);
            var status = Enum.Parse<IssueStatus>(reader.GetString(4));
            var createdAt = DateTimeOffset.ParseExact(reader.GetString(5), "O", CultureInfo.InvariantCulture);
            string? confirmedBy = reader.IsDBNull(6) ? null : reader.GetString(6);
            DateTimeOffset? confirmedAt = reader.IsDBNull(7) ? null : DateTimeOffset.ParseExact(reader.GetString(7), "O", CultureInfo.InvariantCulture);
            IssueId? supersededBy = reader.IsDBNull(8) ? null : new IssueId(Guid.Parse(reader.GetString(8)));
            var elementIds = ReadIssueElementIds(connection, id);
            var offenseIds = ReadIssueOffenseIds(connection, id);
            var basisQuotes = ReadIssueBasisQuotes(connection, id);
            result.Add(new IssueRecord(id, caseId, runId, text, kind, status, createdAt,
                confirmedBy, confirmedAt, supersededBy, elementIds, offenseIds, basisQuotes));
        }
        return result.AsReadOnly();
    }

    public IReadOnlyList<GapRecord> ListGaps(CaseId caseId)
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, run_id, category, text, status, created_at FROM gap_record WHERE case_id = $case ORDER BY created_at, rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<GapRecord>();
        while (reader.Read())
        {
            var id = new GapId(Guid.Parse(reader.GetString(0)));
            Guid? runId = reader.IsDBNull(1) ? null : Guid.Parse(reader.GetString(1));
            var category = Enum.Parse<GapCategory>(reader.GetString(2));
            var text = reader.GetString(3);
            var status = Enum.Parse<GapStatus>(reader.GetString(4));
            var createdAt = DateTimeOffset.ParseExact(reader.GetString(5), "O", CultureInfo.InvariantCulture);
            var issueIds = ReadGapIssueIds(connection, id);
            var elementIds = ReadGapElementIds(connection, id);
            result.Add(new GapRecord(id, caseId, runId, category, text, status, issueIds, elementIds));
        }
        return result.AsReadOnly();
    }

    private static List<Guid> ReadIssueElementIds(SqliteConnection connection, IssueId issueId)
    {
        var result = new List<Guid>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT element_id FROM issue_element_link WHERE issue_id = $issue AND offense = '' AND element = '' ORDER BY element_id";
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            if (Guid.TryParse(reader.GetString(0), out var guid))
                result.Add(guid);
        }
        return result;
    }

    private static List<string> ReadIssueOffenseIds(SqliteConnection connection, IssueId issueId)
    {
        var result = new List<string>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT DISTINCT offense FROM issue_element_link WHERE issue_id = $issue AND offense <> '' AND offense <> '引用來源' ORDER BY offense";
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
            result.Add(reader.GetString(0));
        return result;
    }

    private static List<SourceReference> ReadIssueBasisQuotes(SqliteConnection connection, IssueId issueId)
    {
        var result = new List<SourceReference>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT element FROM issue_element_link WHERE issue_id = $issue AND offense = '引用來源' ORDER BY rowid";
        command.Parameters.AddWithValue("$issue", issueId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            string[] parts = reader.GetString(0).Split(':', ',');
            if (parts.Length == 4 && Guid.TryParse(parts[0], out Guid sourceId) &&
                long.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long revision) &&
                int.TryParse(parts[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out int start) &&
                int.TryParse(parts[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int length))
                result.Add(new SourceReference(new SourceId(sourceId), revision, start, length));
        }
        return result;
    }

    private static List<IssueId> ReadGapIssueIds(SqliteConnection connection, GapId gapId)
    {
        var result = new List<IssueId>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT issue_id FROM gap_issue_link WHERE gap_id = $gap ORDER BY issue_id";
        command.Parameters.AddWithValue("$gap", gapId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
            result.Add(new IssueId(Guid.Parse(reader.GetString(0))));
        return result;
    }

    private static List<Guid> ReadGapElementIds(SqliteConnection connection, GapId gapId)
    {
        var result = new List<Guid>();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT element_id FROM gap_element_link WHERE gap_id = $gap ORDER BY element_id";
        command.Parameters.AddWithValue("$gap", gapId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
            if (Guid.TryParse(reader.GetString(0), out var guid))
                result.Add(guid);
        return result;
    }

    private partial void Migrate18To19()
    {
        string backup = databasePath + ".migrate-v18-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV19;
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}
