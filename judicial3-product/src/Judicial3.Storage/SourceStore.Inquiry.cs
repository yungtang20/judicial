using System.Globalization;
using Judicial3.Application;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// 票 03（剩餘部分）：多重程序身分、詢問場次、問句計畫與待查覆蓋。
/// Schema v11 的 DDL、遷移與資料存取都在本檔，票 03 是這些結構的唯一擁有者。
/// 問句 STALE 修正（規格 §7）已由 schema v9 交付（Confirmed→Stale、AppendSource 標記）。
/// </summary>
public sealed partial class SourceStore
{
    /// <summary>
    /// v10 → v11（票 03）：question 加 origin／source_revision／inquiry_session_id；
    /// 新增 participant_role_assignment、inquiry_session、question_plan_item、pending_check、pending_check_coverage。
    /// 本 schema 分兩段：<see cref="ContentSchemaV11QuestionColumns"/> 是 question 欄位 ALTER（不可重入，只能空表跑一次），
    /// <see cref="ContentSchemaV11Tables"/> 是表與觸發器（皆 IF NOT EXISTS，可重入）。
    /// 新資料庫由 <see cref="ContentSchemaV11"/> 兩段合併建立；舊資料庫由 Migrate10To11 依欄位存在數決定是否執行 ALTER 段。
    /// 舊問句 origin 回填 'Legacy'（不得猜 AI／人工）；source_revision 以該問句最小連結 revision 回填，無連結留 NULL。
    /// </summary>
    private const string ContentSchemaV11QuestionColumns = """
        ALTER TABLE question ADD COLUMN origin TEXT NOT NULL DEFAULT 'Legacy' CHECK(origin IN ('Manual', 'Ai', 'Legacy'));
        ALTER TABLE question ADD COLUMN source_revision INTEGER CHECK(source_revision IS NULL OR source_revision > 0);
        ALTER TABLE question ADD COLUMN inquiry_session_id TEXT REFERENCES inquiry_session(session_id);
        UPDATE question SET source_revision = (
            SELECT MIN(revision) FROM question_source WHERE question_source.question_id = question.id
        );
        """;

    private const string ContentSchemaV11Tables = """
        CREATE TABLE IF NOT EXISTS participant_role_assignment (
            assignment_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            participant_id TEXT NOT NULL REFERENCES participant(id),
            role_code TEXT NOT NULL CHECK(role_code IN ('Victim', 'Complainant', 'Witness', 'InterestedParty', 'Suspect', 'Other')),
            effective_from TEXT NOT NULL,
            effective_to TEXT,
            basis_kind TEXT NOT NULL CHECK(basis_kind IN ('Event', 'Statement', 'ProcedureOrder', 'Manual')),
            basis_ref TEXT NOT NULL CHECK(length(trim(basis_ref)) > 0),
            recorded_at TEXT NOT NULL,
            note TEXT,
            supersedes_id TEXT REFERENCES participant_role_assignment(assignment_id)
        );
        CREATE TRIGGER IF NOT EXISTS role_assignment_no_delete BEFORE DELETE ON participant_role_assignment
        BEGIN SELECT RAISE(ABORT, 'role assignment is append only'); END;
        CREATE TRIGGER IF NOT EXISTS role_assignment_period_valid BEFORE INSERT ON participant_role_assignment
        WHEN NEW.effective_to IS NOT NULL AND NEW.effective_to < NEW.effective_from
        BEGIN SELECT RAISE(ABORT, 'role assignment effective_to cannot precede effective_from'); END;
        CREATE TRIGGER IF NOT EXISTS role_assignment_same_case BEFORE INSERT ON participant_role_assignment
        WHEN (SELECT case_id FROM participant WHERE id = NEW.participant_id) IS NULL
          OR (SELECT case_id FROM participant WHERE id = NEW.participant_id) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'role assignment participant must belong to the same case'); END;
        CREATE TABLE IF NOT EXISTS inquiry_session (
            session_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            participant_id TEXT NOT NULL REFERENCES participant(id),
            role_assignment_id TEXT NOT NULL REFERENCES participant_role_assignment(assignment_id),
            procedure_kind TEXT NOT NULL CHECK(procedure_kind IN ('Interview', 'Interrogation', 'Statement')),
            started_at TEXT NOT NULL,
            ended_at TEXT,
            location TEXT,
            interviewer TEXT,
            source_revision INTEGER NOT NULL CHECK(source_revision > 0),
            status TEXT NOT NULL DEFAULT 'Open' CHECK(status IN ('Open', 'Closed')),
            notice_kind TEXT,
            notice_text TEXT,
            notice_recorded_at TEXT,
            notice_recorded_by TEXT
        );
        CREATE TRIGGER IF NOT EXISTS inquiry_session_no_delete BEFORE DELETE ON inquiry_session
        BEGIN SELECT RAISE(ABORT, 'inquiry session is append only'); END;
        CREATE TRIGGER IF NOT EXISTS inquiry_session_same_participant BEFORE INSERT ON inquiry_session
        WHEN (SELECT participant_id FROM participant_role_assignment WHERE assignment_id = NEW.role_assignment_id) IS NULL
          OR (SELECT participant_id FROM participant_role_assignment WHERE assignment_id = NEW.role_assignment_id) <> NEW.participant_id
          OR (SELECT case_id FROM participant_role_assignment WHERE assignment_id = NEW.role_assignment_id) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'inquiry session role assignment must belong to the same participant and case'); END;
        CREATE TRIGGER IF NOT EXISTS inquiry_session_notice_ai_write BEFORE UPDATE OF notice_kind, notice_text, notice_recorded_at, notice_recorded_by ON inquiry_session
        WHEN NEW.notice_recorded_by = '__ai__'
        BEGIN SELECT RAISE(ABORT, 'rights notice can only be recorded by a human'); END;
        CREATE TABLE IF NOT EXISTS question_plan_item (
            plan_item_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            question_id TEXT NOT NULL REFERENCES question(id),
            batch_no INTEGER NOT NULL CHECK(batch_no > 0),
            target_role TEXT NOT NULL CHECK(length(trim(target_role)) > 0),
            pending_check_id TEXT REFERENCES pending_check(pending_check_id),
            purpose TEXT NOT NULL CHECK(length(trim(purpose)) > 0),
            source_ref TEXT NOT NULL CHECK(length(trim(source_ref)) > 0),
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS question_plan_no_delete BEFORE DELETE ON question_plan_item
        BEGIN SELECT RAISE(ABORT, 'question plan is append only'); END;
        CREATE TABLE IF NOT EXISTS pending_check (
            pending_check_id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            description TEXT NOT NULL CHECK(length(trim(description)) > 0),
            origin_kind TEXT NOT NULL CHECK(origin_kind IN ('CaseFact', 'ElementGap', 'ReceptionItem', 'ManualRule')),
            legal_source_status TEXT CHECK(legal_source_status IS NULL OR legal_source_status IN ('SourceMissing', 'UnverifiedTranscript', 'RetrievedUnreviewed', 'Verified', 'Superseded')),
            created_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS pending_check_no_delete BEFORE DELETE ON pending_check
        BEGIN SELECT RAISE(ABORT, 'pending check is append only'); END;
        CREATE TABLE IF NOT EXISTS pending_check_coverage (
            coverage_id TEXT PRIMARY KEY NOT NULL,
            pending_check_id TEXT NOT NULL REFERENCES pending_check(pending_check_id),
            question_id TEXT NOT NULL REFERENCES question(id),
            answered INTEGER NOT NULL DEFAULT 0 CHECK(answered IN (0, 1)),
            sufficient INTEGER NOT NULL DEFAULT 0 CHECK(sufficient IN (0, 1)),
            recorded_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS pending_check_coverage_no_delete BEFORE DELETE ON pending_check_coverage
        BEGIN SELECT RAISE(ABORT, 'pending check coverage is append only'); END;
        """;

    /// <summary>新資料庫兩段都要跑；升版時僅在 question 三欄全缺時執行 ALTER 段。</summary>
    private const string ContentSchemaV11 = ContentSchemaV11QuestionColumns + ContentSchemaV11Tables;

    private partial void Migrate10To11()
    {
        string backup = databasePath + ".migrate-v10-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();

        // 可重入（測試以 pragma 降版重放）：三欄全缺才 ALTER；只存在部分欄位代表 schema 已半套，
        // 直接拒絕而不是補做或覆寫，避免把無法判定的資料庫推進成看似完整的 v11。
        using (var check = connection.CreateCommand())
        {
            check.Transaction = transaction;
            check.CommandText = "SELECT COUNT(1) FROM pragma_table_info('question') WHERE name IN ('origin', 'source_revision', 'inquiry_session_id')";
            long existing = (long)(check.ExecuteScalar() ?? 0L);
            if (existing is not (0 or 3))
            {
                throw new InvalidDataException(
                    "Partial v11 question schema: only " + existing.ToString(CultureInfo.InvariantCulture) +
                    " of 3 columns exist; refusing to continue migration.");
            }
            if (existing == 0)
            {
                using var alter = connection.CreateCommand();
                alter.Transaction = transaction;
                alter.CommandText = ContentSchemaV11QuestionColumns;
                alter.ExecuteNonQuery();
            }
        }

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV11Tables + "PRAGMA user_version = 11;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }
}

/// <summary>詢問場次（票 03 契約）。</summary>
public sealed record InquirySessionRecord(
    string SessionId,
    Guid CaseId,
    Guid ParticipantId,
    string RoleAssignmentId,
    string ProcedureKind,
    string StartedAt,
    string? EndedAt,
    string? Location,
    string? Interviewer,
    long SourceRevision,
    string Status,
    string? NoticeKind,
    string? NoticeText,
    string? NoticeRecordedBy);

public sealed partial class SourceStore
{
    private static void EnsureParticipantInCase(SqliteConnection connection, SqliteTransaction transaction, Guid caseId, Guid participantId)
    {
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT COUNT(1) FROM participant WHERE id = $p AND case_id = $c";
        check.Parameters.AddWithValue("$p", participantId.ToString("D"));
        check.Parameters.AddWithValue("$c", caseId.ToString("D"));
        if ((long)(check.ExecuteScalar() ?? 0L) != 1)
            throw new InvalidOperationException("Participant does not belong to this case.");
    }

    // ---- participant_role_assignment ----------------------------------------

    /// <summary>新增程序身分指派。同一人可同時具多個身分；無「一人一角色」唯一約束。</summary>
    public RoleAssignmentRecord AddRoleAssignment(
        CaseId caseId, Guid participantId, string roleCode, DateTimeOffset effectiveFrom,
        string basisKind, string basisRef, DateTimeOffset? effectiveTo = null, string? note = null, string? supersedesId = null)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (participantId == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(participantId));
        if (roleCode is not ("Victim" or "Complainant" or "Witness" or "InterestedParty" or "Suspect" or "Other"))
            throw new ArgumentException("Unknown role code.", nameof(roleCode));
        if (basisKind is not ("Event" or "Statement" or "ProcedureOrder" or "Manual"))
            throw new ArgumentException("Unknown basis kind.", nameof(basisKind));
        ArgumentException.ThrowIfNullOrWhiteSpace(basisRef);
        if (effectiveTo.HasValue && effectiveTo.Value < effectiveFrom)
            throw new ArgumentException("effective_to cannot precede effective_from.", nameof(effectiveTo));

        string assignmentId = Guid.NewGuid().ToString("D");
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        EnsureParticipantInCase(connection, transaction, caseId.Value, participantId);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO participant_role_assignment(assignment_id, case_id, participant_id, role_code, effective_from, effective_to, basis_kind, basis_ref, recorded_at, note, supersedes_id)
            VALUES ($aid, $case, $participant, $role, $from, $to, $basisKind, $basisRef, $at, $note, $supersedes)
            """;
        command.Parameters.AddWithValue("$aid", assignmentId);
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$participant", participantId.ToString("D"));
        command.Parameters.AddWithValue("$role", roleCode);
        command.Parameters.AddWithValue("$from", NowO(effectiveFrom));
        command.Parameters.AddWithValue("$to", (object?)(effectiveTo.HasValue ? NowO(effectiveTo.Value) : null) ?? DBNull.Value);
        command.Parameters.AddWithValue("$basisKind", basisKind);
        command.Parameters.AddWithValue("$basisRef", basisRef);
        command.Parameters.AddWithValue("$at", NowO(DateTimeOffset.UtcNow));
        command.Parameters.AddWithValue("$note", (object?)note ?? DBNull.Value);
        command.Parameters.AddWithValue("$supersedes", (object?)supersedesId ?? DBNull.Value);
        command.ExecuteNonQuery();
        transaction.Commit();
        return GetRoleAssignment(connection, assignmentId)!;
    }

    private static RoleAssignmentRecord? GetRoleAssignment(SqliteConnection connection, string assignmentId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT assignment_id, case_id, participant_id, role_code, effective_from, effective_to, basis_kind, basis_ref, recorded_at, note FROM participant_role_assignment WHERE assignment_id = $id";
        command.Parameters.AddWithValue("$id", assignmentId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadRoleAssignment(reader) : null;
    }

    private static RoleAssignmentRecord ReadRoleAssignment(SqliteDataReader reader) => new(
        reader.GetString(0), Guid.Parse(reader.GetString(1)), Guid.Parse(reader.GetString(2)), reader.GetString(3),
        reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetString(6), reader.GetString(7),
        reader.GetString(8), reader.IsDBNull(9) ? null : reader.GetString(9));

    public IReadOnlyList<RoleAssignmentRecord> ListRoleAssignments(CaseId caseId, Guid? participantId = null)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = participantId.HasValue
            ? "SELECT assignment_id, case_id, participant_id, role_code, effective_from, effective_to, basis_kind, basis_ref, recorded_at, note FROM participant_role_assignment WHERE case_id = $case AND participant_id = $p ORDER BY effective_from, rowid"
            : "SELECT assignment_id, case_id, participant_id, role_code, effective_from, effective_to, basis_kind, basis_ref, recorded_at, note FROM participant_role_assignment WHERE case_id = $case ORDER BY effective_from, rowid";
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        if (participantId.HasValue) command.Parameters.AddWithValue("$p", participantId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<RoleAssignmentRecord>();
        while (reader.Read()) result.Add(ReadRoleAssignment(reader));
        return result.AsReadOnly();
    }

    /// <summary>查某時間點的有效身分：effective_from ≤ at ＜（effective_to 或 ∞）。</summary>
    public IReadOnlyList<RoleAssignmentRecord> ListEffectiveRoleAssignments(CaseId caseId, Guid participantId, DateTimeOffset at)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT assignment_id, case_id, participant_id, role_code, effective_from, effective_to, basis_kind, basis_ref, recorded_at, note
            FROM participant_role_assignment
            WHERE case_id = $case AND participant_id = $p
              AND effective_from <= $at AND (effective_to IS NULL OR effective_to > $at)
            ORDER BY rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$p", participantId.ToString("D"));
        command.Parameters.AddWithValue("$at", NowO(at));
        using var reader = command.ExecuteReader();
        var result = new List<RoleAssignmentRecord>();
        while (reader.Read()) result.Add(ReadRoleAssignment(reader));
        return result.AsReadOnly();
    }

    // ---- inquiry_session ----------------------------------------------------

    /// <summary>建立詢問場次；role_assignment 必須屬於同一 participant／case（trigger 驗證）。權利告知只能人工補記。</summary>
    public InquirySessionRecord AddInquirySession(
        CaseId caseId, Guid participantId, string roleAssignmentId, string procedureKind,
        DateTimeOffset startedAt, long sourceRevision, string? location = null, string? interviewer = null)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (participantId == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(participantId));
        ArgumentException.ThrowIfNullOrWhiteSpace(roleAssignmentId);
        if (procedureKind is not ("Interview" or "Interrogation" or "Statement"))
            throw new ArgumentException("Unknown procedure kind.", nameof(procedureKind));
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));

        string sessionId = Guid.NewGuid().ToString("D");
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        EnsureParticipantInCase(connection, transaction, caseId.Value, participantId);
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO inquiry_session(session_id, case_id, participant_id, role_assignment_id, procedure_kind, started_at, location, interviewer, source_revision, status)
            VALUES ($sid, $case, $participant, $assignment, $kind, $started, $location, $interviewer, $rev, 'Open')
            """;
        command.Parameters.AddWithValue("$sid", sessionId);
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$participant", participantId.ToString("D"));
        command.Parameters.AddWithValue("$assignment", roleAssignmentId);
        command.Parameters.AddWithValue("$kind", procedureKind);
        command.Parameters.AddWithValue("$started", NowO(startedAt));
        command.Parameters.AddWithValue("$location", (object?)location ?? DBNull.Value);
        command.Parameters.AddWithValue("$interviewer", (object?)interviewer ?? DBNull.Value);
        command.Parameters.AddWithValue("$rev", sourceRevision);
        command.ExecuteNonQuery();
        transaction.Commit();
        return GetInquirySession(connection, sessionId)!;
    }

    private static InquirySessionRecord? GetInquirySession(SqliteConnection connection, string sessionId)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT session_id, case_id, participant_id, role_assignment_id, procedure_kind, started_at, ended_at,
                   location, interviewer, source_revision, status, notice_kind, notice_text, notice_recorded_by
            FROM inquiry_session WHERE session_id = $id
            """;
        command.Parameters.AddWithValue("$id", sessionId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadInquirySession(reader) : null;
    }

    private static InquirySessionRecord ReadInquirySession(SqliteDataReader reader) => new(
        reader.GetString(0), Guid.Parse(reader.GetString(1)), Guid.Parse(reader.GetString(2)), reader.GetString(3),
        reader.GetString(4), reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6),
        reader.IsDBNull(7) ? null : reader.GetString(7), reader.IsDBNull(8) ? null : reader.GetString(8),
        reader.GetInt64(9), reader.GetString(10),
        reader.IsDBNull(11) ? null : reader.GetString(11), reader.IsDBNull(12) ? null : reader.GetString(12),
        reader.IsDBNull(13) ? null : reader.GetString(13));

    public IReadOnlyList<InquirySessionRecord> ListInquirySessions(CaseId caseId, Guid? participantId = null)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = participantId.HasValue
            ? """
              SELECT session_id, case_id, participant_id, role_assignment_id, procedure_kind, started_at, ended_at,
                     location, interviewer, source_revision, status, notice_kind, notice_text, notice_recorded_by
              FROM inquiry_session WHERE case_id = $case AND participant_id = $p ORDER BY started_at, rowid
              """
            : """
              SELECT session_id, case_id, participant_id, role_assignment_id, procedure_kind, started_at, ended_at,
                     location, interviewer, source_revision, status, notice_kind, notice_text, notice_recorded_by
              FROM inquiry_session WHERE case_id = $case ORDER BY started_at, rowid
              """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        if (participantId.HasValue) command.Parameters.AddWithValue("$p", participantId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<InquirySessionRecord>();
        while (reader.Read()) result.Add(ReadInquirySession(reader));
        return result.AsReadOnly();
    }

    /// <summary>人工記錄權利告知。noticeRecordedBy 必填；AI 無寫入路徑（DB trigger 另擋 '__ai__' 標記）。</summary>
    public void RecordRightsNotice(string sessionId, string noticeKind, string noticeText, string noticeRecordedBy, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        ArgumentException.ThrowIfNullOrWhiteSpace(noticeKind);
        ArgumentException.ThrowIfNullOrWhiteSpace(noticeText);
        ArgumentException.ThrowIfNullOrWhiteSpace(noticeRecordedBy);
        if (noticeRecordedBy == "__ai__") throw new ArgumentException("Rights notice can only be recorded by a human.", nameof(noticeRecordedBy));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE inquiry_session
            SET notice_kind = $kind, notice_text = $text, notice_recorded_at = $at, notice_recorded_by = $by
            WHERE session_id = $sid AND status = 'Open'
            """;
        command.Parameters.AddWithValue("$kind", noticeKind);
        command.Parameters.AddWithValue("$text", noticeText);
        command.Parameters.AddWithValue("$at", NowO(recordedAt));
        command.Parameters.AddWithValue("$by", noticeRecordedBy);
        command.Parameters.AddWithValue("$sid", sessionId);
        if (command.ExecuteNonQuery() != 1) throw new KeyNotFoundException("Open inquiry session not found.");
    }

    public void CloseInquirySession(string sessionId, DateTimeOffset endedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(sessionId);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE inquiry_session SET status = 'Closed', ended_at = $at WHERE session_id = $sid AND status = 'Open'";
        command.Parameters.AddWithValue("$at", NowO(endedAt));
        command.Parameters.AddWithValue("$sid", sessionId);
        if (command.ExecuteNonQuery() != 1) throw new KeyNotFoundException("Open inquiry session not found.");
    }

    // ---- question 計畫擴充 ----------------------------------------------------

    /// <summary>以 plan item 綁定既有問句（batchNo、targetRole、purpose、sourceRef、pendingCheck）。</summary>
    public string AddQuestionPlanItem(CaseId caseId, QuestionId questionId, int batchNo, string targetRole, string purpose, string sourceRef, string? pendingCheckId = null)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        if (batchNo <= 0) throw new ArgumentOutOfRangeException(nameof(batchNo));
        if (batchNo > 12) throw new ArgumentException("A single batch is limited to 12 questions.", nameof(batchNo));
        ArgumentException.ThrowIfNullOrWhiteSpace(targetRole);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentException.ThrowIfNullOrWhiteSpace(sourceRef);
        string planItemId = Guid.NewGuid().ToString("D");
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO question_plan_item(plan_item_id, case_id, question_id, batch_no, target_role, pending_check_id, purpose, source_ref, created_at)
            VALUES ($pid, $case, $qid, $batch, $role, $check, $purpose, $ref, $at)
            """;
        command.Parameters.AddWithValue("$pid", planItemId);
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$qid", questionId.Value.ToString("D"));
        command.Parameters.AddWithValue("$batch", batchNo);
        command.Parameters.AddWithValue("$role", targetRole);
        command.Parameters.AddWithValue("$check", (object?)pendingCheckId ?? DBNull.Value);
        command.Parameters.AddWithValue("$purpose", purpose);
        command.Parameters.AddWithValue("$ref", sourceRef);
        command.Parameters.AddWithValue("$at", NowO(DateTimeOffset.UtcNow));
        command.ExecuteNonQuery();
        return planItemId;
    }

    /// <summary>登記待查事項。113 函等未驗證來源以 legalSourceStatus='UnverifiedTranscript' 標記為候選清單。</summary>
    public string AddPendingCheck(CaseId caseId, string description, string originKind, DateTimeOffset recordedAt, string? legalSourceStatus = null)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        if (originKind is not ("CaseFact" or "ElementGap" or "ReceptionItem" or "ManualRule"))
            throw new ArgumentException("Unknown pending check origin.", nameof(originKind));
        if (legalSourceStatus is not null && legalSourceStatus is not ("SourceMissing" or "UnverifiedTranscript" or "RetrievedUnreviewed" or "Verified" or "Superseded"))
            throw new ArgumentException("Unknown legal source status.", nameof(legalSourceStatus));
        string checkId = Guid.NewGuid().ToString("D");
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO pending_check(pending_check_id, case_id, description, origin_kind, legal_source_status, created_at)
            VALUES ($cid, $case, $desc, $kind, $status, $at)
            """;
        command.Parameters.AddWithValue("$cid", checkId);
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        command.Parameters.AddWithValue("$desc", description);
        command.Parameters.AddWithValue("$kind", originKind);
        command.Parameters.AddWithValue("$status", (object?)legalSourceStatus ?? DBNull.Value);
        command.Parameters.AddWithValue("$at", NowO(recordedAt));
        command.ExecuteNonQuery();
        return checkId;
    }

    /// <summary>記錄待查覆蓋：某問句覆蓋某待查項、是否已回答、是否仍不足。
    /// I-05 守衛：sufficient 必包含 answered；answered 必存在該問句的 answer_record；
    /// 待查項與問句須存在且同屬一案。不符即拒絕落庫，不得憑空標示已覆蓋。</summary>
    public string AddPendingCheckCoverage(string pendingCheckId, QuestionId questionId, bool answered, bool sufficient, DateTimeOffset recordedAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pendingCheckId);
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        if (sufficient && !answered)
            throw new InvalidOperationException("Sufficient coverage requires the question to be answered.");
        string coverageId = Guid.NewGuid().ToString("D");
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        string? ScalarText(string sql, string name, object value)
        {
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = sql;
            command.Parameters.AddWithValue(name, value);
            return command.ExecuteScalar() as string;
        }
        string? checkCaseId = ScalarText(
            "SELECT case_id FROM pending_check WHERE pending_check_id = $cid", "$cid", pendingCheckId)
            ?? throw new KeyNotFoundException("Pending check not found.");
        string? questionCaseId = ScalarText(
            "SELECT case_id FROM question WHERE id = $qid", "$qid", questionId.Value.ToString("D"));
        if (questionCaseId != checkCaseId)
            throw new InvalidOperationException("Question not found in the pending check's case.");
        if (answered)
        {
            using var answerCheck = connection.CreateCommand();
            answerCheck.Transaction = transaction;
            answerCheck.CommandText = "SELECT COUNT(1) FROM answer_record WHERE question_id = $qid";
            answerCheck.Parameters.AddWithValue("$qid", questionId.Value.ToString("D"));
            if ((long)(answerCheck.ExecuteScalar() ?? 0L) == 0)
                throw new InvalidOperationException("Answered coverage requires a recorded answer for the question.");
        }
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO pending_check_coverage(coverage_id, pending_check_id, question_id, answered, sufficient, recorded_at)
            VALUES ($coid, $cid, $qid, $answered, $sufficient, $at)
            """;
        command.Parameters.AddWithValue("$coid", coverageId);
        command.Parameters.AddWithValue("$cid", pendingCheckId);
        command.Parameters.AddWithValue("$qid", questionId.Value.ToString("D"));
        command.Parameters.AddWithValue("$answered", answered ? 1 : 0);
        command.Parameters.AddWithValue("$sufficient", sufficient ? 1 : 0);
        command.Parameters.AddWithValue("$at", NowO(recordedAt));
        command.ExecuteNonQuery();
        transaction.Commit();
        return coverageId;
    }

    /// <summary>待查覆蓋查詢：每個 pending_check 被哪些題覆蓋、是否已回答、是否仍不足。</summary>
    public IReadOnlyList<(string PendingCheckId, string Description, string? QuestionId, bool Answered, bool Sufficient)> ListPendingCheckCoverage(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT pc.pending_check_id, pc.description, cov.question_id, cov.answered, cov.sufficient
            FROM pending_check pc
            LEFT JOIN pending_check_coverage cov ON cov.pending_check_id = pc.pending_check_id
            WHERE pc.case_id = $case ORDER BY pc.rowid, cov.rowid
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<(string, string, string?, bool, bool)>();
        while (reader.Read())
            result.Add((reader.GetString(0), reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetInt64(3) == 1, reader.GetInt64(4) == 1));
        return result.AsReadOnly();
    }

    /// <summary>查問句來源（含 origin／source_revision——v11 欄位）。</summary>
    public (string Origin, long? SourceRevision) GetQuestionOrigin(QuestionId questionId)
    {
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT origin, source_revision FROM question WHERE id = $id";
        command.Parameters.AddWithValue("$id", questionId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new KeyNotFoundException("Question not found.");
        return (reader.GetString(0), reader.IsDBNull(1) ? null : reader.GetInt64(1));
    }

    /// <summary>標記問句來源（AI 生成入庫時呼叫；人工為預設 Manual）。origin 一經設定不得改寫。</summary>
    public void MarkQuestionOrigin(QuestionId questionId, string origin)
    {
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        if (origin is not ("Manual" or "Ai" or "Legacy")) throw new ArgumentException("Unknown question origin.", nameof(origin));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE question SET origin = $origin WHERE id = $id AND origin = 'Legacy'";
        command.Parameters.AddWithValue("$origin", origin);
        command.Parameters.AddWithValue("$id", questionId.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Question origin is already set or question missing.");
    }

/// <summary>v16（智慧問句單元）：question_meta 存儲問句狀態、要件、待查明事實、法條依據、輪次。</summary>
private const string ContentSchemaV16 = """
    CREATE TABLE IF NOT EXISTS question_meta (
        question_id TEXT PRIMARY KEY NOT NULL REFERENCES question(id),
        status TEXT NOT NULL CHECK(status IN ('Draft', 'Adopted', 'Skipped', 'Rejected', 'Stale')),
        round INTEGER NOT NULL CHECK(round >= 1),
        follow_up_round INTEGER CHECK(follow_up_round IS NULL OR follow_up_round >= 0),
        element TEXT,
        fact_to_ascertain TEXT,
        legal_basis TEXT,
        article_key TEXT,
        law_version_id TEXT,
        element_verified INTEGER NOT NULL DEFAULT 0 CHECK(element_verified IN (0, 1)),
        recorded_at TEXT NOT NULL
    );
    CREATE TRIGGER IF NOT EXISTS question_meta_no_delete BEFORE DELETE ON question_meta BEGIN SELECT RAISE(ABORT, 'question meta is append only'); END;
    PRAGMA user_version = 16;
    """;

    private partial void Migrate15To16()
    {
        string backup = databasePath + ".migrate-v15-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV16;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>寫入／更新單一問句的智慧問句中繼資料（狀態、要件、法條、輪次）。</summary>
    public void SaveQuestionMeta(CaseId caseId, Guid questionId, string status, int round, int? followUpRound,
        string? element, string? factToAscertain, string? legalBasis, string? articleKey, string? lawVersionId,
        bool elementVerified, DateTimeOffset recordedAt)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        var entry = new QuestionMetaWrite(questionId, status, round, followUpRound, element,
            factToAscertain, legalBasis, articleKey, lawVersionId, elementVerified, recordedAt);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        SaveQuestionMetaCore(connection, transaction, caseId, entry);
        transaction.Commit();
    }

    /// <summary>I-12：整批中繼資料單一交易全有全無，任一筆失敗整批回滾（取代逐筆交易的中途半套）。</summary>
    public void SaveQuestionMetaBatch(CaseId caseId, IReadOnlyList<QuestionMetaWrite> entries)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count == 0) return;
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        foreach (var entry in entries)
            SaveQuestionMetaCore(connection, transaction, caseId, entry);
        transaction.Commit();
    }

    private static void SaveQuestionMetaCore(SqliteConnection connection, SqliteTransaction transaction,
        CaseId caseId, QuestionMetaWrite entry)
    {
        if (entry.QuestionId == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(entry));
        if (entry.Status is not ("Draft" or "Adopted" or "Skipped" or "Rejected" or "Stale"))
            throw new ArgumentException("Unknown question status.", nameof(entry));
        // I-08：問句中繼資料必須綁定要件，element 為空代表連結缺失，拒絕落庫。
        ArgumentException.ThrowIfNullOrWhiteSpace(entry.Element);
        if (entry.Round < 1) throw new ArgumentOutOfRangeException(nameof(entry));
        // 驗證問題屬於該案
        using var exists = connection.CreateCommand();
        exists.Transaction = transaction;
        exists.CommandText = "SELECT COUNT(1) FROM question WHERE id = $qid AND case_id = $case";
        exists.Parameters.AddWithValue("$qid", entry.QuestionId.ToString("D"));
        exists.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        if ((long)(exists.ExecuteScalar() ?? 0L) != 1) throw new InvalidOperationException("Question not found in this case.");
        // upsert meta
        using var upsert = connection.CreateCommand();
        upsert.Transaction = transaction;
        upsert.CommandText = """
            INSERT INTO question_meta(question_id, status, round, follow_up_round, element, fact_to_ascertain, legal_basis, article_key, law_version_id, element_verified, recorded_at)
            VALUES ($qid, $status, $round, $followUpRound, $element, $factToAscertain, $legalBasis, $articleKey, $lawVersionId, $elementVerified, $recordedAt)
            ON CONFLICT(question_id) DO UPDATE SET
                status = excluded.status,
                round = excluded.round,
                follow_up_round = excluded.follow_up_round,
                element = excluded.element,
                fact_to_ascertain = excluded.fact_to_ascertain,
                legal_basis = excluded.legal_basis,
                article_key = excluded.article_key,
                law_version_id = excluded.law_version_id,
                element_verified = excluded.element_verified,
                recorded_at = excluded.recorded_at
            """;
        upsert.Parameters.AddWithValue("$qid", entry.QuestionId.ToString("D"));
        upsert.Parameters.AddWithValue("$status", entry.Status);
        upsert.Parameters.AddWithValue("$round", entry.Round);
        upsert.Parameters.AddWithValue("$followUpRound", (object?)entry.FollowUpRound ?? DBNull.Value);
        upsert.Parameters.AddWithValue("$element", (object?)entry.Element ?? DBNull.Value);
        upsert.Parameters.AddWithValue("$factToAscertain", (object?)entry.FactToAscertain ?? DBNull.Value);
        upsert.Parameters.AddWithValue("$legalBasis", (object?)entry.LegalBasis ?? DBNull.Value);
        upsert.Parameters.AddWithValue("$articleKey", (object?)entry.ArticleKey ?? DBNull.Value);
        upsert.Parameters.AddWithValue("$lawVersionId", (object?)entry.LawVersionId ?? DBNull.Value);
        upsert.Parameters.AddWithValue("$elementVerified", entry.ElementVerified ? 1 : 0);
        upsert.Parameters.AddWithValue("$recordedAt", NowO(entry.RecordedAt));
        upsert.ExecuteNonQuery();
    }

    /// <summary>讀取單一問句的智慧問句中繼資料。</summary>
    public (string Status, int Round, int? FollowUpRound, string? Element, string? FactToAscertain,
        string? LegalBasis, string? ArticleKey, string? LawVersionId, bool ElementVerified)? ReadQuestionMeta(QuestionId questionId)
    {
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT status, round, follow_up_round, element, fact_to_ascertain, legal_basis, article_key, law_version_id, element_verified
            FROM question_meta WHERE question_id = $qid
            """;
        command.Parameters.AddWithValue("$qid", questionId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) return null;
        return (reader.GetString(0), reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetInt32(2),
            reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4),
            reader.IsDBNull(5) ? null : reader.GetString(5), reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.IsDBNull(7) ? null : reader.GetString(7), reader.GetInt64(8) == 1);
    }

    /// <summary>讀取本案全部問句的智慧問句中繼資料（以 question_id 鍵）。</summary>
    public IReadOnlyDictionary<string, (string Status, int Round, int? FollowUpRound, string? Element,
        string? FactToAscertain, string? LegalBasis, string? ArticleKey, string? LawVersionId, bool ElementVerified)>
        ReadAllQuestionMeta(CaseId caseId)
    {
        if (caseId.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(caseId));
        var result = new Dictionary<string, (string, int, int?, string?, string?, string?, string?, string?, bool)>();
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT qm.question_id, qm.status, qm.round, qm.follow_up_round, qm.element, qm.fact_to_ascertain,
                   qm.legal_basis, qm.article_key, qm.law_version_id, qm.element_verified
            FROM question_meta qm
            JOIN question q ON q.id = qm.question_id
            WHERE q.case_id = $case
            """;
        command.Parameters.AddWithValue("$case", caseId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var qid = reader.GetString(0);
            result[qid] = (reader.GetString(1), reader.GetInt32(2), reader.IsDBNull(3) ? null : reader.GetInt32(3),
                reader.IsDBNull(4) ? null : reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.IsDBNull(8) ? null : reader.GetString(8), reader.GetInt64(9) == 1);
        }
        return result;
    }
}
