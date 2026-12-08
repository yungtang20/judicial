using System.Globalization;
using System.Text.Json;
using Judicial3.Application;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

public sealed partial class SourceStore
{
    private const string ContentSchemaV20 = """
        CREATE TABLE IF NOT EXISTS evidence_event (
            event_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            evidence_id TEXT NOT NULL CHECK(length(trim(evidence_id)) > 0),
            kind TEXT NOT NULL CHECK(kind IN ('Added', 'Withdrawn', 'Modified')),
            element_ids_json TEXT NOT NULL,
            note TEXT,
            unassessed_run_ids_json TEXT NOT NULL,
            recorded_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS evidence_impact (
            event_id TEXT NOT NULL REFERENCES evidence_event(event_id),
            run_id TEXT NOT NULL REFERENCES analysis_run(run_id),
            element_id TEXT NOT NULL,
            candidate_ids_json TEXT NOT NULL,
            reasons_json TEXT NOT NULL,
            PRIMARY KEY (event_id, run_id, element_id)
        );
        CREATE TABLE IF NOT EXISTS evidence_question_impact (
            event_id TEXT NOT NULL REFERENCES evidence_event(event_id),
            question_id TEXT NOT NULL REFERENCES question(id),
            PRIMARY KEY (event_id, question_id)
        );
        CREATE TRIGGER IF NOT EXISTS evidence_event_no_update BEFORE UPDATE ON evidence_event BEGIN SELECT RAISE(ABORT, 'evidence event is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_event_no_delete BEFORE DELETE ON evidence_event BEGIN SELECT RAISE(ABORT, 'evidence event is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_impact_no_update BEFORE UPDATE ON evidence_impact BEGIN SELECT RAISE(ABORT, 'evidence impact is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_impact_no_delete BEFORE DELETE ON evidence_impact BEGIN SELECT RAISE(ABORT, 'evidence impact is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_question_impact_no_update BEFORE UPDATE ON evidence_question_impact BEGIN SELECT RAISE(ABORT, 'evidence question impact is append only'); END;
        CREATE TRIGGER IF NOT EXISTS evidence_question_impact_no_delete BEFORE DELETE ON evidence_question_impact BEGIN SELECT RAISE(ABORT, 'evidence question impact is append only'); END;
        PRAGMA user_version = 20;
        """;

    private partial void Migrate19To20()
    {
        string backup = databasePath + ".migrate-v19-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV20;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public void RecordEvidenceEvent(EvidenceEventRecord record, IReadOnlyList<EvidenceRunImpact> runImpacts, IReadOnlyList<Guid> questionIds)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(runImpacts);
        ArgumentNullException.ThrowIfNull(questionIds);
        if (record.EventId == Guid.Empty || record.CaseId.Value == Guid.Empty)
            throw new ArgumentException("Event and case IDs are required.");
        if (string.IsNullOrWhiteSpace(record.EvidenceId) || !Enum.IsDefined(record.Kind))
            throw new ArgumentException("Evidence ID and a valid event kind are required.");
        if (runImpacts.Any(impact => impact.EventId != record.EventId))
            throw new ArgumentException("Impact event IDs must match the evidence event.");
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var insert = connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO evidence_event(event_id, case_id, evidence_id, kind, element_ids_json, note, unassessed_run_ids_json, recorded_at)
                VALUES ($event, $case, $evidence, $kind, $elements, $note, $unassessed, $recordedAt)
                """;
            insert.Parameters.AddWithValue("$event", record.EventId.ToString("D"));
            insert.Parameters.AddWithValue("$case", record.CaseId.Value.ToString("D"));
            insert.Parameters.AddWithValue("$evidence", record.EvidenceId);
            insert.Parameters.AddWithValue("$kind", record.Kind.ToString());
            insert.Parameters.AddWithValue("$elements", JsonSerializer.Serialize(record.ElementIds));
            insert.Parameters.AddWithValue("$note", (object?)record.Note ?? DBNull.Value);
            insert.Parameters.AddWithValue("$unassessed", JsonSerializer.Serialize(record.UnassessedRunIds));
            insert.Parameters.AddWithValue("$recordedAt", record.RecordedAt.ToString("O", CultureInfo.InvariantCulture));
            insert.ExecuteNonQuery();
        }

        foreach (EvidenceRunImpact impact in runImpacts)
        {
            using var runCheck = connection.CreateCommand();
            runCheck.Transaction = transaction;
            runCheck.CommandText = "SELECT COUNT(1) FROM analysis_run WHERE run_id = $run AND case_id = $case";
            runCheck.Parameters.AddWithValue("$run", impact.RunId.ToString("D"));
            runCheck.Parameters.AddWithValue("$case", record.CaseId.Value.ToString("D"));
            if ((long)(runCheck.ExecuteScalar() ?? 0L) != 1)
                throw new InvalidOperationException("Evidence impact run must belong to the same case.");
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO evidence_impact(event_id, run_id, element_id, candidate_ids_json, reasons_json)
                VALUES ($event, $run, $element, $candidates, $reasons)
                """;
            insert.Parameters.AddWithValue("$event", impact.EventId.ToString("D"));
            insert.Parameters.AddWithValue("$run", impact.RunId.ToString("D"));
            insert.Parameters.AddWithValue("$element", impact.ElementId);
            insert.Parameters.AddWithValue("$candidates", JsonSerializer.Serialize(impact.CandidateIds));
            insert.Parameters.AddWithValue("$reasons", JsonSerializer.Serialize(impact.Reasons));
            insert.ExecuteNonQuery();
        }

        foreach (Guid questionId in questionIds.Distinct())
        {
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = "INSERT INTO evidence_question_impact(event_id, question_id) VALUES ($event, $question)";
            link.Parameters.AddWithValue("$event", record.EventId.ToString("D"));
            link.Parameters.AddWithValue("$question", questionId.ToString("D"));
            link.ExecuteNonQuery();
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE question SET review = 'Stale'
                WHERE id = $question AND case_id = $case AND review IN ('Draft', 'Confirmed')
                """;
            update.Parameters.AddWithValue("$question", questionId.ToString("D"));
            update.Parameters.AddWithValue("$case", record.CaseId.Value.ToString("D"));
            if (update.ExecuteNonQuery() > 1) throw new InvalidOperationException("Unexpected question impact count.");
            using var meta = connection.CreateCommand();
            meta.Transaction = transaction;
            meta.CommandText = """
                UPDATE question_meta SET status = 'Stale'
                WHERE question_id = $question AND status <> 'Stale'
                """;
            meta.Parameters.AddWithValue("$question", questionId.ToString("D"));
            meta.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    public IReadOnlyList<EvidenceEventView> ListEvidenceEvents(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        var events = new Dictionary<Guid, EvidenceEventRecord>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT event_id, evidence_id, kind, element_ids_json, note, unassessed_run_ids_json, recorded_at
                FROM evidence_event WHERE case_id = $case ORDER BY rowid
                """;
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                Guid eventId = Guid.Parse(reader.GetString(0));
                events.Add(eventId, new EvidenceEventRecord(eventId, caseId, reader.GetString(1),
                    Enum.Parse<EvidenceEventKind>(reader.GetString(2)),
                    JsonSerializer.Deserialize<string[]>(reader.GetString(3)) ?? [],
                    reader.IsDBNull(4) ? null : reader.GetString(4),
                    JsonSerializer.Deserialize<Guid[]>(reader.GetString(5)) ?? [],
                    DateTimeOffset.ParseExact(reader.GetString(6), "O", CultureInfo.InvariantCulture)));
            }
        }

        var impacts = events.Keys.ToDictionary(id => id, _ => new List<EvidenceRunImpact>());
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT event_id, run_id, element_id, candidate_ids_json, reasons_json
                FROM evidence_impact WHERE event_id IN (SELECT event_id FROM evidence_event WHERE case_id = $case)
                ORDER BY rowid
                """;
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                Guid eventId = Guid.Parse(reader.GetString(0));
                impacts[eventId].Add(new EvidenceRunImpact(eventId, Guid.Parse(reader.GetString(1)), reader.GetString(2),
                    JsonSerializer.Deserialize<string[]>(reader.GetString(3)) ?? [],
                    JsonSerializer.Deserialize<string[]>(reader.GetString(4)) ?? []));
            }
        }

        var questionIds = events.Keys.ToDictionary(id => id, _ => new List<Guid>());
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT event_id, question_id FROM evidence_question_impact
                WHERE event_id IN (SELECT event_id FROM evidence_event WHERE case_id = $case)
                ORDER BY rowid
                """;
            command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            using var reader = command.ExecuteReader();
            while (reader.Read()) questionIds[Guid.Parse(reader.GetString(0))].Add(Guid.Parse(reader.GetString(1)));
        }

        return events.Values.Select(record => new EvidenceEventView(record, impacts[record.EventId], questionIds[record.EventId])).ToArray();
    }

    internal static bool HasEvidenceImpact(SqliteConnection connection, Guid runId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(1) FROM evidence_impact WHERE run_id = $run";
        command.Parameters.AddWithValue("$run", runId.ToString("D"));
        return (long)(command.ExecuteScalar() ?? 0L) > 0;
    }
}
