using System.Globalization;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// v18：動態追問工作階段。草稿、回答與事件各自落庫；事件與回答只追加，
/// 草稿僅允許人工審查更新處置與文字，其餘欄位不可變。
/// </summary>
public sealed partial class SourceStore
{
    private const string ContentSchemaV18 = """
        CREATE TABLE IF NOT EXISTS follow_up_session (
            case_id TEXT PRIMARY KEY NOT NULL REFERENCES case_record(id),
            target_id TEXT NOT NULL,
            follow_up_round INTEGER NOT NULL CHECK(follow_up_round >= 0),
            rights_exercised INTEGER NOT NULL DEFAULT 0 CHECK(rights_exercised IN (0, 1)),
            human_ended INTEGER NOT NULL DEFAULT 0 CHECK(human_ended IN (0, 1)),
            max_follow_up_rounds INTEGER NOT NULL CHECK(max_follow_up_rounds BETWEEN 1 AND 10),
            max_questions_per_round INTEGER NOT NULL CHECK(max_questions_per_round BETWEEN 1 AND 12),
            updated_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS follow_up_element (
            case_id TEXT NOT NULL REFERENCES case_record(id),
            element_key TEXT NOT NULL,
            element_name TEXT NOT NULL CHECK(length(trim(element_name)) > 0),
            legal_basis TEXT,
            evidence_gap TEXT NOT NULL CHECK(length(trim(evidence_gap)) > 0),
            status TEXT NOT NULL CHECK(status IN ('Unknown', 'Disputed', 'Resolved')),
            priority INTEGER NOT NULL CHECK(priority >= 1),
            PRIMARY KEY(case_id, element_key)
        );
        CREATE TABLE IF NOT EXISTS follow_up_draft (
            question_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            target_id TEXT NOT NULL,
            follow_up_round INTEGER NOT NULL CHECK(follow_up_round >= 1),
            element_key TEXT NOT NULL,
            element_name TEXT NOT NULL,
            legal_basis TEXT,
            basis_status TEXT NOT NULL CHECK(basis_status IN ('PROVIDED', 'NOT_PROVIDED')),
            evidence_gap TEXT NOT NULL,
            purpose TEXT NOT NULL,
            content TEXT NOT NULL CHECK(length(trim(content)) > 0),
            reason TEXT NOT NULL,
            intent TEXT NOT NULL CHECK(intent IN ('FillGap', 'Clarify', 'Corroborate')),
            trigger_answer_class TEXT NOT NULL,
            source_question_id TEXT NOT NULL,
            disposition TEXT NOT NULL CHECK(disposition IN ('PendingReview', 'Accepted', 'Modified', 'Rejected')),
            recorded_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS follow_up_answer (
            question_id TEXT PRIMARY KEY NOT NULL REFERENCES follow_up_draft(question_id),
            case_id TEXT NOT NULL REFERENCES case_record(id),
            answer_class TEXT NOT NULL CHECK(answer_class IN ('Empty', 'RightsExercise', 'Uncertain', 'Denial', 'ClearStatement')),
            content TEXT NOT NULL,
            recorded_at TEXT NOT NULL
        );
        CREATE TABLE IF NOT EXISTS follow_up_event (
            event_id INTEGER PRIMARY KEY AUTOINCREMENT,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            kind TEXT NOT NULL,
            follow_up_round INTEGER NOT NULL CHECK(follow_up_round >= 0),
            question_id TEXT,
            detail TEXT NOT NULL CHECK(length(trim(detail)) > 0),
            recorded_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS follow_up_session_no_delete BEFORE DELETE ON follow_up_session BEGIN SELECT RAISE(ABORT, 'follow up session is append only'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_element_no_update BEFORE UPDATE ON follow_up_element BEGIN SELECT RAISE(ABORT, 'follow up elements are immutable'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_element_no_delete BEFORE DELETE ON follow_up_element BEGIN SELECT RAISE(ABORT, 'follow up elements are immutable'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_draft_no_delete BEFORE DELETE ON follow_up_draft BEGIN SELECT RAISE(ABORT, 'follow up draft is append only'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_draft_identity_immutable BEFORE UPDATE OF question_id, case_id, target_id, follow_up_round, element_key, element_name, legal_basis, basis_status, evidence_gap, purpose, reason, intent, trigger_answer_class, source_question_id, recorded_at ON follow_up_draft
        BEGIN SELECT RAISE(ABORT, 'follow up draft identity is immutable'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_answer_no_update BEFORE UPDATE ON follow_up_answer BEGIN SELECT RAISE(ABORT, 'follow up answer is append only'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_answer_no_delete BEFORE DELETE ON follow_up_answer BEGIN SELECT RAISE(ABORT, 'follow up answer is append only'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_event_no_update BEFORE UPDATE ON follow_up_event BEGIN SELECT RAISE(ABORT, 'follow up event is append only'); END;
        CREATE TRIGGER IF NOT EXISTS follow_up_event_no_delete BEFORE DELETE ON follow_up_event BEGIN SELECT RAISE(ABORT, 'follow up event is append only'); END;
        PRAGMA user_version = 18;
        """;

    private partial void Migrate17To18()
    {
        string backup = databasePath + ".migrate-v17-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV18;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    public FollowUpSessionRecord? ReadFollowUpSession(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT target_id, follow_up_round, rights_exercised, human_ended, max_follow_up_rounds, max_questions_per_round, updated_at
            FROM follow_up_session WHERE case_id = $case
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return new FollowUpSessionRecord(
            caseId,
            new ParticipantId(Guid.Parse(reader.GetString(0))),
            reader.GetInt32(1),
            reader.GetInt64(2) == 1,
            reader.GetInt64(3) == 1,
            reader.GetInt32(4),
            reader.GetInt32(5),
            ParseO(reader.GetString(6)));
    }

    public IReadOnlyList<FollowUpElementRecord> ReadFollowUpElements(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT element_key, element_name, legal_basis, evidence_gap, status, priority
            FROM follow_up_element WHERE case_id = $case ORDER BY priority, element_key
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<FollowUpElementRecord>();
        while (reader.Read())
            result.Add(new FollowUpElementRecord(
                reader.GetString(0), reader.GetString(1), reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3), reader.GetString(4), reader.GetInt32(5)));
        return result.AsReadOnly();
    }

    public IReadOnlyList<FollowUpDraftRecord> ReadFollowUpDrafts(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT question_id, case_id, target_id, follow_up_round, element_key, element_name, legal_basis,
                   basis_status, evidence_gap, purpose, content, reason, intent, trigger_answer_class,
                   source_question_id, disposition, recorded_at
            FROM follow_up_draft WHERE case_id = $case ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<FollowUpDraftRecord>();
        while (reader.Read())
            result.Add(new FollowUpDraftRecord(
                Guid.Parse(reader.GetString(0)),
                caseId,
                new ParticipantId(Guid.Parse(reader.GetString(2))),
                reader.GetInt32(3),
                reader.GetString(4), reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetString(7), reader.GetString(8), reader.GetString(9), reader.GetString(10),
                reader.GetString(11), reader.GetString(12), reader.GetString(13),
                Guid.Parse(reader.GetString(14)), reader.GetString(15), ParseO(reader.GetString(16))));
        return result.AsReadOnly();
    }

    public IReadOnlyList<FollowUpAnswerRecord> ReadFollowUpAnswers(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT question_id, answer_class, content, recorded_at FROM follow_up_answer WHERE case_id = $case ORDER BY rowid";
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<FollowUpAnswerRecord>();
        while (reader.Read())
            result.Add(new FollowUpAnswerRecord(
                Guid.Parse(reader.GetString(0)), caseId, reader.GetString(1), reader.GetString(2), ParseO(reader.GetString(3))));
        return result.AsReadOnly();
    }

    public IReadOnlyList<FollowUpEventRecord> ReadFollowUpEvents(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT event_id, kind, follow_up_round, question_id, detail, recorded_at FROM follow_up_event WHERE case_id = $case ORDER BY event_id";
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<FollowUpEventRecord>();
        while (reader.Read())
            result.Add(new FollowUpEventRecord(
                reader.GetInt64(0), reader.GetString(1), reader.GetInt32(2),
                reader.IsDBNull(3) ? null : Guid.Parse(reader.GetString(3)), reader.GetString(4), ParseO(reader.GetString(5))));
        return result.AsReadOnly();
    }

    public void CommitFollowUpStart(
        CaseId caseId,
        FollowUpSessionRecord session,
        IReadOnlyList<FollowUpElementRecord> elements,
        IReadOnlyList<FollowUpDraftRecord> drafts,
        IReadOnlyList<FollowUpEventWrite> events)
    {
        ValidateFollowUpSession(caseId, session);
        ArgumentNullException.ThrowIfNull(elements);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(events);
        if (elements.Count == 0) throw new ArgumentException("Follow up requires at least one element.", nameof(elements));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var exists = connection.CreateCommand())
        {
            exists.Transaction = transaction;
            exists.CommandText = "SELECT COUNT(1) FROM follow_up_session WHERE case_id = $case";
            exists.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            if ((long)(exists.ExecuteScalar() ?? 0L) != 0)
                throw new InvalidOperationException("Follow up session already exists for this case.");
        }
        InsertSession(connection, transaction, session);
        foreach (FollowUpElementRecord element in elements)
        {
            if (string.IsNullOrWhiteSpace(element.ElementKey) || string.IsNullOrWhiteSpace(element.ElementName) ||
                string.IsNullOrWhiteSpace(element.EvidenceGap) || element.Priority < 1)
                throw new ArgumentException("Invalid follow up element.", nameof(elements));
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO follow_up_element(case_id, element_key, element_name, legal_basis, evidence_gap, status, priority)
                VALUES ($case, $key, $name, $basis, $gap, $status, $priority)
                """;
            insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            insert.Parameters.AddWithValue("$key", element.ElementKey);
            insert.Parameters.AddWithValue("$name", element.ElementName);
            insert.Parameters.AddWithValue("$basis", (object?)element.LegalBasis ?? DBNull.Value);
            insert.Parameters.AddWithValue("$gap", element.EvidenceGap);
            insert.Parameters.AddWithValue("$status", element.Status);
            insert.Parameters.AddWithValue("$priority", element.Priority);
            insert.ExecuteNonQuery();
        }
        foreach (FollowUpDraftRecord draft in drafts)
            InsertFollowUpDraft(connection, transaction, caseId, draft);
        InsertFollowUpEvents(connection, transaction, caseId, events);
        transaction.Commit();
    }

    public void CommitFollowUpDecision(
        CaseId caseId,
        FollowUpSessionRecord session,
        FollowUpAnswerRecord answer,
        IReadOnlyList<FollowUpDraftRecord> drafts,
        IReadOnlyList<FollowUpEventWrite> events)
    {
        ValidateFollowUpSession(caseId, session);
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(drafts);
        ArgumentNullException.ThrowIfNull(events);
        if (answer.CaseId != caseId) throw new ArgumentException("Answer belongs to another case.", nameof(answer));
        if (answer.QuestionId == Guid.Empty) throw new ArgumentException("Answer requires a question.", nameof(answer));
        if (events.Count == 0) throw new ArgumentException("A decision requires at least one event.", nameof(events));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var answered = connection.CreateCommand())
        {
            answered.Transaction = transaction;
            answered.CommandText = "SELECT disposition FROM follow_up_draft WHERE question_id = $qid AND case_id = $case";
            answered.Parameters.AddWithValue("$qid", answer.QuestionId.ToString("D"));
            answered.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            string? disposition = answered.ExecuteScalar() as string;
            if (disposition is not ("Accepted" or "Modified"))
                throw new InvalidOperationException("Answered question is not accepted.");
        }
        using (var duplicate = connection.CreateCommand())
        {
            duplicate.Transaction = transaction;
            duplicate.CommandText = "SELECT COUNT(1) FROM follow_up_answer WHERE question_id = $qid";
            duplicate.Parameters.AddWithValue("$qid", answer.QuestionId.ToString("D"));
            if ((long)(duplicate.ExecuteScalar() ?? 0L) != 0)
                throw new InvalidOperationException("Question already answered.");
        }
        using (var insertAnswer = connection.CreateCommand())
        {
            insertAnswer.Transaction = transaction;
            insertAnswer.CommandText = """
                INSERT INTO follow_up_answer(question_id, case_id, answer_class, content, recorded_at)
                VALUES ($qid, $case, $class, $content, $at)
                """;
            insertAnswer.Parameters.AddWithValue("$qid", answer.QuestionId.ToString("D"));
            insertAnswer.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            insertAnswer.Parameters.AddWithValue("$class", answer.AnswerClass);
            insertAnswer.Parameters.AddWithValue("$content", answer.Text);
            insertAnswer.Parameters.AddWithValue("$at", NowO(answer.RecordedAt));
            insertAnswer.ExecuteNonQuery();
        }
        foreach (FollowUpDraftRecord draft in drafts)
            InsertFollowUpDraft(connection, transaction, caseId, draft);
        InsertFollowUpEvents(connection, transaction, caseId, events);
        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE follow_up_session SET follow_up_round = $round, rights_exercised = $rights, human_ended = $ended, updated_at = $at
                WHERE case_id = $case
                """;
            update.Parameters.AddWithValue("$round", session.FollowUpRound);
            update.Parameters.AddWithValue("$rights", session.RightsExercised ? 1 : 0);
            update.Parameters.AddWithValue("$ended", session.HumanEnded ? 1 : 0);
            update.Parameters.AddWithValue("$at", NowO(session.UpdatedAt));
            update.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Follow up session is missing.");
        }
        transaction.Commit();
    }

    public void CommitFollowUpReview(CaseId caseId, Guid questionId, string disposition, string text, FollowUpEventWrite reviewEvent)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (questionId == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        if (disposition is not ("Accepted" or "Modified" or "Rejected"))
            throw new ArgumentException("Unknown review disposition.", nameof(disposition));
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("Reviewed text is required.", nameof(text));
        ArgumentNullException.ThrowIfNull(reviewEvent);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE follow_up_draft SET disposition = $disposition, content = $content
                WHERE question_id = $qid AND case_id = $case AND disposition = 'PendingReview'
                """;
            update.Parameters.AddWithValue("$disposition", disposition);
            update.Parameters.AddWithValue("$content", text);
            update.Parameters.AddWithValue("$qid", questionId.ToString("D"));
            update.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            if (update.ExecuteNonQuery() != 1)
                throw new InvalidOperationException("Follow up draft is missing or not pending review.");
        }
        InsertFollowUpEvents(connection, transaction, caseId, [reviewEvent]);
        transaction.Commit();
    }

    public void CommitFollowUpEnd(CaseId caseId, FollowUpSessionRecord session, FollowUpEventWrite endEvent)
    {
        ValidateFollowUpSession(caseId, session);
        ArgumentNullException.ThrowIfNull(endEvent);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using (var update = connection.CreateCommand())
        {
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE follow_up_session SET human_ended = 1, follow_up_round = $round, updated_at = $at
                WHERE case_id = $case AND human_ended = 0
                """;
            update.Parameters.AddWithValue("$round", session.FollowUpRound);
            update.Parameters.AddWithValue("$at", NowO(session.UpdatedAt));
            update.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Follow up session is missing or already ended.");
        }
        InsertFollowUpEvents(connection, transaction, caseId, [endEvent]);
        transaction.Commit();
    }

    private static void ValidateFollowUpSession(CaseId caseId, FollowUpSessionRecord session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (session.CaseId != caseId) throw new ArgumentException("Session belongs to another case.", nameof(session));
        if (session.TargetId.Value == Guid.Empty) throw new ArgumentException("Session requires a target.", nameof(session));
        if (session.FollowUpRound < 0) throw new ArgumentOutOfRangeException(nameof(session));
    }

    private static void InsertSession(SqliteConnection connection, SqliteTransaction transaction, FollowUpSessionRecord session)
    {
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO follow_up_session(case_id, target_id, follow_up_round, rights_exercised, human_ended,
                max_follow_up_rounds, max_questions_per_round, updated_at)
            VALUES ($case, $target, $round, $rights, $ended, $maxRounds, $maxQuestions, $at)
            """;
        insert.Parameters.AddWithValue("$case", session.CaseId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$target", session.TargetId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$round", session.FollowUpRound);
        insert.Parameters.AddWithValue("$rights", session.RightsExercised ? 1 : 0);
        insert.Parameters.AddWithValue("$ended", session.HumanEnded ? 1 : 0);
        insert.Parameters.AddWithValue("$maxRounds", session.MaxFollowUpRounds);
        insert.Parameters.AddWithValue("$maxQuestions", session.MaxQuestionsPerRound);
        insert.Parameters.AddWithValue("$at", NowO(session.UpdatedAt));
        insert.ExecuteNonQuery();
    }

    private static void InsertFollowUpDraft(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CaseId caseId,
        FollowUpDraftRecord draft)
    {
        ArgumentNullException.ThrowIfNull(draft);
        if (draft.CaseId != caseId || draft.QuestionId == Guid.Empty || draft.FollowUpRound < 1)
            throw new ArgumentException("Invalid follow up draft.", nameof(draft));
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO follow_up_draft(question_id, case_id, target_id, follow_up_round, element_key, element_name,
                legal_basis, basis_status, evidence_gap, purpose, content, reason, intent, trigger_answer_class,
                source_question_id, disposition, recorded_at)
            VALUES ($qid, $case, $target, $round, $key, $name, $basis, $basisStatus, $gap, $purpose, $content, $reason,
                $intent, $class, $source, $disposition, $at)
            """;
        insert.Parameters.AddWithValue("$qid", draft.QuestionId.ToString("D"));
        insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$target", draft.TargetId.Value.ToString("D"));
        insert.Parameters.AddWithValue("$round", draft.FollowUpRound);
        insert.Parameters.AddWithValue("$key", draft.ElementKey);
        insert.Parameters.AddWithValue("$name", draft.ElementName);
        insert.Parameters.AddWithValue("$basis", (object?)draft.LegalBasis ?? DBNull.Value);
        insert.Parameters.AddWithValue("$basisStatus", draft.BasisStatus);
        insert.Parameters.AddWithValue("$gap", draft.EvidenceGap);
        insert.Parameters.AddWithValue("$purpose", draft.Purpose);
        insert.Parameters.AddWithValue("$content", draft.Text);
        insert.Parameters.AddWithValue("$reason", draft.Reason);
        insert.Parameters.AddWithValue("$intent", draft.Intent);
        insert.Parameters.AddWithValue("$class", draft.TriggerAnswerClass);
        insert.Parameters.AddWithValue("$source", draft.SourceQuestionId.ToString("D"));
        insert.Parameters.AddWithValue("$disposition", draft.Disposition);
        insert.Parameters.AddWithValue("$at", NowO(draft.RecordedAt));
        insert.ExecuteNonQuery();
    }

    private static void InsertFollowUpEvents(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CaseId caseId,
        IReadOnlyList<FollowUpEventWrite> events)
    {
        foreach (FollowUpEventWrite item in events)
        {
            if (string.IsNullOrWhiteSpace(item.Kind) || string.IsNullOrWhiteSpace(item.Detail) || item.FollowUpRound < 0)
                throw new ArgumentException("Invalid follow up event.", nameof(events));
            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO follow_up_event(case_id, kind, follow_up_round, question_id, detail, recorded_at)
                VALUES ($case, $kind, $round, $question, $detail, $at)
                """;
            insert.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
            insert.Parameters.AddWithValue("$kind", item.Kind);
            insert.Parameters.AddWithValue("$round", item.FollowUpRound);
            insert.Parameters.AddWithValue("$question", item.QuestionId is { } qid ? qid.ToString("D") : DBNull.Value);
            insert.Parameters.AddWithValue("$detail", item.Detail);
            insert.Parameters.AddWithValue("$at", NowO(item.RecordedAt));
            insert.ExecuteNonQuery();
        }
    }
}