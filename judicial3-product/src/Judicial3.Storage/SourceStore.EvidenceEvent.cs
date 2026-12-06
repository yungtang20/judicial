using System.Text.Json;
using Judicial3.Application;
using Judicial3.Domain;
using Judicial3.Legal.Analysis;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

public sealed partial class SourceStore
{
    private const string ContentSchemaV21 = """
        CREATE TABLE IF NOT EXISTS evidence_event (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            run_id TEXT,
            evidence_id TEXT NOT NULL CHECK(length(trim(evidence_id)) > 0),
            change_kind TEXT NOT NULL CHECK(change_kind IN ('Added', 'Withdrawn', 'Modified')),
            element_ids TEXT NOT NULL CHECK(substr(element_ids, 1, 1) = '['),
            requires_recompute INTEGER NOT NULL CHECK(requires_recompute IN (0, 1)),
            affected_element_ids TEXT NOT NULL CHECK(substr(affected_element_ids, 1, 1) = '['),
            affected_question_ids TEXT NOT NULL CHECK(substr(affected_question_ids, 1, 1) = '['),
            affected_candidate_ids TEXT NOT NULL CHECK(substr(affected_candidate_ids, 1, 1) = '['),
            reasons TEXT NOT NULL CHECK(substr(reasons, 1, 1) = '['),
            recorded_at TEXT NOT NULL
        );
        CREATE INDEX IF NOT EXISTS evidence_event_case ON evidence_event(case_id, recorded_at);
        CREATE INDEX IF NOT EXISTS evidence_event_evidence ON evidence_event(case_id, evidence_id);
        CREATE TRIGGER IF NOT EXISTS evidence_event_no_rewrite BEFORE UPDATE ON evidence_event
            BEGIN SELECT RAISE(ABORT, 'evidence event is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_event_no_delete BEFORE DELETE ON evidence_event
            BEGIN SELECT RAISE(ABORT, 'evidence event is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_event_same_case BEFORE INSERT ON evidence_event
            WHEN NEW.run_id IS NOT NULL AND NOT EXISTS (
                SELECT 1 FROM analysis_run r WHERE r.run_id = NEW.run_id AND r.case_id = NEW.case_id)
            BEGIN SELECT RAISE(ABORT, 'evidence event run must belong to the same case'); END;
        PRAGMA user_version = 21;
        """;

    private partial void Migrate20To21()
    {
        string backup = databasePath + ".migrate-v20-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV21;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public EvidenceEventRecord AddEvidenceEvent(
        CaseId id, Guid eventId, string? runId, string evidenceId, EvidenceChangeKind kind,
        IReadOnlyList<string> elementIds, EvidenceStaleness impact, DateTimeOffset recordedAt)
    {
        if (id.Value == Guid.Empty || eventId == Guid.Empty) throw new ArgumentException("Case and event IDs are required.");
        ArgumentException.ThrowIfNullOrWhiteSpace(evidenceId);
        ArgumentNullException.ThrowIfNull(elementIds);
        ArgumentNullException.ThrowIfNull(impact);
        if (!Enum.IsDefined(kind)) throw new ArgumentException("Unknown evidence change kind.");
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO evidence_event(id, case_id, run_id, evidence_id, change_kind, element_ids,
                requires_recompute, affected_element_ids, affected_question_ids, affected_candidate_ids, reasons, recorded_at)
            VALUES ($id, $case, $run, $evidence, $kind, $elements, $recompute,
                $affectedElements, $affectedQuestions, $affectedCandidates, $reasons, $at)
            """;
        command.Parameters.AddWithValue("$id", eventId.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$run", (object?)runId ?? DBNull.Value);
        command.Parameters.AddWithValue("$evidence", evidenceId);
        command.Parameters.AddWithValue("$kind", kind.ToString());
        command.Parameters.AddWithValue("$elements", JsonSerializer.Serialize(elementIds));
        command.Parameters.AddWithValue("$recompute", impact.RequiresRecompute ? 1 : 0);
        command.Parameters.AddWithValue("$affectedElements", JsonSerializer.Serialize(impact.AffectedElementIds));
        command.Parameters.AddWithValue("$affectedQuestions", JsonSerializer.Serialize(impact.AffectedQuestionIds));
        command.Parameters.AddWithValue("$affectedCandidates", JsonSerializer.Serialize(impact.AffectedCandidateIds));
        command.Parameters.AddWithValue("$reasons", JsonSerializer.Serialize(impact.Reasons));
        command.Parameters.AddWithValue("$at", NowO(recordedAt));
        command.ExecuteNonQuery();
        return new EvidenceEventRecord(eventId, id, runId, evidenceId, kind, elementIds, impact, recordedAt);
    }

    public IReadOnlyList<EvidenceEventRecord> ListEvidenceEvents(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT id, run_id, evidence_id, change_kind, element_ids, requires_recompute,
                affected_element_ids, affected_question_ids, affected_candidate_ids, reasons, recorded_at
            FROM evidence_event WHERE case_id = $case ORDER BY recorded_at, rowid
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<EvidenceEventRecord>();
        while (reader.Read())
        {
            var eventId = Guid.Parse(reader.GetString(0));
            string? runId = reader.IsDBNull(1) ? null : reader.GetString(1);
            string evidenceId = reader.GetString(2);
            var kind = Enum.Parse<EvidenceChangeKind>(reader.GetString(3));
            string[] elementIds = ReadStringArray(reader.GetString(4));
            var impact = new EvidenceStaleness(
                reader.GetInt64(5) == 1,
                ReadStringArray(reader.GetString(6)),
                ReadStringArray(reader.GetString(7)),
                ReadStringArray(reader.GetString(8)),
                ReadStringArray(reader.GetString(9)));
            result.Add(new EvidenceEventRecord(eventId, id, runId, evidenceId, kind, elementIds, impact,
                DateTimeOffset.ParseExact(reader.GetString(10), "O", System.Globalization.CultureInfo.InvariantCulture)));
        }
        return result.AsReadOnly();
    }

    private static string[] ReadStringArray(string json) =>
        JsonSerializer.Deserialize<string[]>(json) ?? Array.Empty<string>();
}
