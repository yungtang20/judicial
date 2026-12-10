namespace Judicial3.Storage;

/// <summary>
/// v20 → v21：效能索引、analysis_draft/question_meta 狀態轉移守衛（I-10），
/// 及 requires_human_review 強制（I-09：舊列 0 遷移時強制轉 1，insert/update trigger 於 DB 層禁止 0；
/// 不以改名重建表達成，避免 multi-statement 批次中的 schema 變更中斷）。
/// 索引與 trigger 皆 IF NOT EXISTS 可重入。
/// </summary>
public sealed partial class SourceStore
{
    private const string ContentSchemaV21 = """
        UPDATE analysis_run SET requires_human_review = 1 WHERE requires_human_review <> 1;
        CREATE TRIGGER IF NOT EXISTS analysis_run_requires_review_insert BEFORE INSERT ON analysis_run
        WHEN NEW.requires_human_review <> 1
        BEGIN SELECT RAISE(ABORT, 'analysis run requires human review'); END;
        CREATE TRIGGER IF NOT EXISTS analysis_run_requires_review_update BEFORE UPDATE OF requires_human_review ON analysis_run
        WHEN NEW.requires_human_review <> 1
        BEGIN SELECT RAISE(ABORT, 'analysis run requires human review'); END;
        CREATE INDEX IF NOT EXISTS analysis_run_case_idx ON analysis_run(case_id);
        CREATE INDEX IF NOT EXISTS analysis_element_run_idx ON analysis_element(run_id);
        CREATE INDEX IF NOT EXISTS analysis_element_quote_element_idx ON analysis_element_quote(element_id);
        CREATE INDEX IF NOT EXISTS analysis_gap_run_idx ON analysis_gap(run_id);
        CREATE INDEX IF NOT EXISTS question_case_idx ON question(case_id);
        CREATE INDEX IF NOT EXISTS answer_record_question_idx ON answer_record(question_id);
        CREATE INDEX IF NOT EXISTS evidence_impact_run_idx ON evidence_impact(run_id);
        CREATE INDEX IF NOT EXISTS candidate_offense_source_candidate_idx ON candidate_offense_source(candidate_id);
        CREATE INDEX IF NOT EXISTS issue_element_link_issue_idx ON issue_element_link(issue_id);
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
