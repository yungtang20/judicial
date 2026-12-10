namespace Judicial3.Storage;

/// <summary>
/// v20 → v21：效能索引與 analysis_draft 狀態轉移守衛（I-10）。
/// 索引皆 IF NOT EXISTS（可重入）；trigger 比照問句 review 版，只擋非法轉移，不擋既有合法級聯。
/// </summary>
public sealed partial class SourceStore
{
    private const string ContentSchemaV21 = """
        CREATE INDEX IF NOT EXISTS analysis_run_case_idx ON analysis_run(case_id);
        CREATE INDEX IF NOT EXISTS analysis_element_run_idx ON analysis_element(run_id);
        CREATE INDEX IF NOT EXISTS analysis_element_quote_element_idx ON analysis_element_quote(element_id);
        CREATE INDEX IF NOT EXISTS analysis_gap_run_idx ON analysis_gap(run_id);
        CREATE INDEX IF NOT EXISTS question_case_idx ON question(case_id);
        CREATE INDEX IF NOT EXISTS answer_record_question_idx ON answer_record(question_id);
        CREATE INDEX IF NOT EXISTS evidence_impact_run_idx ON evidence_impact(run_id);
        CREATE TRIGGER IF NOT EXISTS analysis_draft_state_transition BEFORE UPDATE OF state ON analysis_draft
        WHEN NOT (
            (OLD.state = 'Draft' AND NEW.state IN ('Confirmed', 'Rejected', 'Stale'))
            OR (OLD.state = 'Confirmed' AND NEW.state = 'Stale')
        )
        BEGIN SELECT RAISE(ABORT, 'invalid analysis draft state transition'); END;
        CREATE TRIGGER IF NOT EXISTS question_meta_status_transition BEFORE UPDATE OF status ON question_meta
        WHEN OLD.status <> 'Draft' AND NEW.status <> 'Stale' AND NEW.status <> OLD.status
        BEGIN SELECT RAISE(ABORT, 'invalid question meta status transition'); END;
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
}
