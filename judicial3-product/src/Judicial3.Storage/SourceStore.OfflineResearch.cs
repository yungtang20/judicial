using Judicial3.Application;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

public sealed partial class SourceStore
{
    private const string V20AlterCompletion = """
        ALTER TABLE analysis_run ADD COLUMN completion_status TEXT NOT NULL DEFAULT 'Complete'
            CHECK(completion_status IN ('Complete', 'Incomplete'));
        """;
    private const string V20AlterQuestionGeneration = """
        ALTER TABLE question ADD COLUMN generation_kind TEXT
            CHECK(generation_kind IS NULL OR generation_kind IN ('Legacy', 'Manual', 'Ai', 'OfflineResearch'));
        """;
    private const string V20AlterCandidateGeneration = """
        ALTER TABLE candidate_offense ADD COLUMN generation_kind TEXT
            CHECK(generation_kind IS NULL OR generation_kind IN ('Legacy', 'Manual', 'Ai', 'OfflineResearch'));
        """;
    private const string V20MarkLegacyOfflineIncomplete = """
        UPDATE analysis_run SET completion_status = 'Incomplete'
        WHERE rule_version LIKE 'offline-%' AND json_valid(raw_json) = 0;
        UPDATE analysis_run SET completion_status = 'Incomplete'
        WHERE rule_version LIKE 'offline-%' AND json_valid(raw_json) = 1 AND (
            NOT EXISTS (SELECT 1 FROM json_each(analysis_run.raw_json, '$.questionIds'))
            OR EXISTS (
                SELECT 1 FROM json_each(analysis_run.raw_json, '$.questionIds') AS ids
                LEFT JOIN question q ON q.id = ids.value
                LEFT JOIN question_meta qm ON qm.question_id = ids.value
                WHERE q.id IS NULL OR qm.question_id IS NULL
            )
        );
        """;
    private const string ContentSchemaV20 = V20AlterCompletion + V20AlterQuestionGeneration + V20AlterCandidateGeneration +
        V20MarkLegacyOfflineIncomplete + "PRAGMA user_version = 20;";

    private partial void Migrate19To20()
    {
        string backup = databasePath + ".migrate-v19-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        var sql = new System.Text.StringBuilder();
        if (!ColumnExists(connection, transaction, "analysis_run", "completion_status")) sql.Append(V20AlterCompletion);
        if (!ColumnExists(connection, transaction, "question", "generation_kind")) sql.Append(V20AlterQuestionGeneration);
        if (!ColumnExists(connection, transaction, "candidate_offense", "generation_kind")) sql.Append(V20AlterCandidateGeneration);
        sql.Append(V20MarkLegacyOfflineIncomplete);
        sql.Append("PRAGMA user_version = 20;");
        command.CommandText = sql.ToString();
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public void MarkAnalysisRunComplete(CaseId id, Guid runId)
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE analysis_run SET completion_status = 'Complete'
            WHERE case_id = $case AND run_id = $run AND completion_status = 'Incomplete';
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$run", runId.ToString("D"));
        if (command.ExecuteNonQuery() != 1)
            throw new InvalidOperationException("RESEARCH_RUN_COMPLETION_CONFLICT");
    }
}
