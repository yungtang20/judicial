using System.Globalization;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

/// <summary>
/// 票 Core 03（舊票 04）：開放式第一題、實際已提出狀態與「第一題一律開放式」的順序防線。
/// Schema v13 的 DDL、遷移與資料存取都在本檔。
///
/// 三個新欄位（v13）：
/// <list type="bullet">
/// <item><c>created_at</c>：問句建立時間。升級前既有問句留 NULL，不得回填；
/// 這個 NULL 同時是「該列沒有 v13 紀錄」的標記，用來區分未知與新資料的已知狀態。</item>
/// <item><c>asked_at</c>：實際向受詢人提出的時間。v13 之後建立的問句留 NULL 代表尚未提出；
/// 升級前既有問句（created_at IS NULL）留 NULL 代表提出狀態<b>未知</b>，
/// 不得因已有回答或已確認就推定為已提出，也不得回報成尚未提出。設定後不得改寫（append-only）。</item>
/// <item><c>is_opening</c>：是否為該受詢人的開放式第一題；每位受詢人至多一題，且只能人工建立。
/// 升級前既有問句一律 0，那是相容預設、代表順序角色<b>未知</b>，不得解讀為「不是第一題」。</item>
/// </list>
///
/// 順序防線（受詢角色層）：非開放式第一題的問句要標記已提出或記錄回答前，
/// 該受詢人的開放式第一題必須已存在且已提出，不因呼叫端省略目前受詢人而略過。
/// </summary>
public sealed partial class SourceStore
{
    /// <summary>v13（票 Core 03）：問句四欄 ALTER（非 re-entrant，只能空表跑一次）：created_at／asked_at／is_opening／created_by。</summary>
    private const string ContentSchemaV13QuestionColumns = """
        ALTER TABLE question ADD COLUMN created_at TEXT;
        ALTER TABLE question ADD COLUMN asked_at TEXT;
        ALTER TABLE question ADD COLUMN is_opening INTEGER NOT NULL DEFAULT 0 CHECK(is_opening IN (0, 1));
        ALTER TABLE question ADD COLUMN created_by TEXT REFERENCES participant(id);
        """;

    /// <summary>v13（票 Core 03）：answer_record respondent_id ALTER（非 re-entrant，只能空表跑一次）。</summary>
    private const string ContentSchemaV13AnswerColumns = """
        ALTER TABLE answer_record ADD COLUMN respondent_id TEXT REFERENCES participant(id);
        """;

    /// <summary>v13 的索引與觸發器（全部 IF NOT EXISTS，可重入）。</summary>
    private const string ContentSchemaV13Guards = """
        CREATE UNIQUE INDEX IF NOT EXISTS question_opening_unique_per_participant
            ON question(case_id, participant_id) WHERE is_opening = 1;
        CREATE TRIGGER IF NOT EXISTS question_created_at_immutable BEFORE UPDATE OF created_at ON question
        BEGIN SELECT RAISE(ABORT, 'question created_at is immutable'); END;
        CREATE TRIGGER IF NOT EXISTS question_is_opening_immutable BEFORE UPDATE OF is_opening ON question
        BEGIN SELECT RAISE(ABORT, 'question is_opening is immutable'); END;
        CREATE TRIGGER IF NOT EXISTS question_asked_state_append_only BEFORE UPDATE OF asked_at ON question
        WHEN OLD.asked_at IS NOT NULL AND NEW.asked_at IS NOT OLD.asked_at
        BEGIN SELECT RAISE(ABORT, 'question asked state cannot be rewritten'); END;
        CREATE TRIGGER IF NOT EXISTS question_asked_requires_confirmed BEFORE UPDATE OF asked_at ON question
        WHEN NEW.asked_at IS NOT NULL AND (SELECT review FROM question WHERE id = NEW.id) <> 'Confirmed'
        BEGIN SELECT RAISE(ABORT, 'question must be confirmed before being marked asked'); END;
        CREATE TRIGGER IF NOT EXISTS question_opening_requires_manual_origin BEFORE INSERT ON question
        WHEN NEW.is_opening = 1 AND NEW.origin <> 'Manual'
        BEGIN SELECT RAISE(ABORT, 'the opening question must be created manually'); END;
        """;

    /// <summary>新資料庫兩段都要跑；升版時依欄位存在數決定是否執行 ALTER 段。</summary>
    private const string ContentSchemaV13 = ContentSchemaV13QuestionColumns + ContentSchemaV13AnswerColumns + ContentSchemaV13Guards;

    /// <summary>
    /// v12 → v13（票 Core 03）。
    /// 只有部分欄位時拒收（不補做、不覆寫），避免以不完整 schema 繼續運作。
    /// 既有 question 列一律不新增 created_at／asked_at，也不改 is_opening 預設 0：
    /// 升級前問答的「已實際提出」狀態是未知，不得回填猜測。
    /// </summary>
    private partial void Migrate12To13()
    {
        string backup = databasePath + ".migrate-v12-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        long questionPresent, answerPresent;
        using (var count = connection.CreateCommand())
        {
            count.Transaction = transaction;
            count.CommandText = "SELECT COUNT(1) FROM pragma_table_info('question') WHERE name IN ('created_at', 'asked_at', 'is_opening', 'created_by')";
            questionPresent = (long)(count.ExecuteScalar() ?? 0L);
        }
        using (var count = connection.CreateCommand())
        {
            count.Transaction = transaction;
            count.CommandText = "SELECT COUNT(1) FROM pragma_table_info('answer_record') WHERE name = 'respondent_id'";
            answerPresent = (long)(count.ExecuteScalar() ?? 0L);
        }
        // 只有部分欄位時拒收（不補做、不覆寫），避免以不完整 schema 繼續運作。
        if (questionPresent is not (0 or 4) || answerPresent is not (0 or 1))
            throw new InvalidDataException("Partial v13 schema detected; abort migration to avoid partial schema.");
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        string alterSql = "";
        if (questionPresent == 0) alterSql += ContentSchemaV13QuestionColumns;
        if (answerPresent == 0) alterSql += ContentSchemaV13AnswerColumns;
        command.CommandText = alterSql + ContentSchemaV13Guards + "PRAGMA user_version = 13;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>以受詢人為單位，檢查該受詢人是否已有一題被標記為開放式第一題。</summary>
    private bool HasOpeningQuestion(SqliteConnection connection, CaseId id, ParticipantId target, SqliteTransaction transaction)
    {
        using var duplicate = connection.CreateCommand();
        duplicate.Transaction = transaction;
        duplicate.CommandText = "SELECT COUNT(1) FROM question WHERE case_id = $case AND participant_id = $p AND is_opening = 1";
        duplicate.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        duplicate.Parameters.AddWithValue("$p", target.Value.ToString("D"));
        return (long)(duplicate.ExecuteScalar() ?? 0L) != 0;
    }

    /// <summary>人工建立受詢人的開放式第一題。</summary>
    public QuestionRecord AddOpeningQuestion(CaseId id, ParticipantId target, string text, string purpose, IReadOnlyList<SourceReference> sources, DateTimeOffset recordedAt, ParticipantId? createdBy = null)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (target.Value == Guid.Empty) throw new ArgumentException("Participant ID is required.", nameof(target));
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        ArgumentException.ThrowIfNullOrWhiteSpace(purpose);
        ArgumentNullException.ThrowIfNull(sources);
        foreach (var reference in sources) VerifySourceQuote(id, reference.SourceId, reference.Revision, reference.Start, reference.Length);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        if (HasOpeningQuestion(connection, id, target, transaction))
            throw new InvalidOperationException("該受詢人已有開放式第一題，不得重複建立。");
        if (createdBy is { } creator)
        {
            using var creatorCheck = connection.CreateCommand();
            creatorCheck.Transaction = transaction;
            creatorCheck.CommandText = "SELECT COUNT(1) FROM participant WHERE id = $p AND case_id = $case";
            creatorCheck.Parameters.AddWithValue("$p", creator.Value.ToString("D"));
            creatorCheck.Parameters.AddWithValue("$case", id.Value.ToString("D"));
            if ((long)(creatorCheck.ExecuteScalar() ?? 0L) != 1)
                throw new InvalidOperationException("Question creator is not a participant of this case.");
        }
        string questionId = Guid.NewGuid().ToString("D");
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = """
            INSERT INTO question(id, case_id, participant_id, content, purpose, review, origin, created_at, is_opening, created_by)
            VALUES ($id, $case, $participant, $content, $purpose, 'Draft', 'Manual', $created, 1, $createdBy)
            """;
        insert.Parameters.AddWithValue("$id", questionId);
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$participant", target.Value.ToString("D"));
        insert.Parameters.AddWithValue("$content", text);
        insert.Parameters.AddWithValue("$purpose", purpose);
        insert.Parameters.AddWithValue("$created", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        insert.Parameters.AddWithValue("$createdBy", createdBy is { } cb ? cb.Value.ToString("D") : DBNull.Value);
        insert.ExecuteNonQuery();
        foreach (var reference in sources)
        {
            using var link = connection.CreateCommand();
            link.Transaction = transaction;
            link.CommandText = "INSERT INTO question_source(question_id, source_id, revision, start, length) VALUES ($q, $source, $revision, $start, $length)";
            link.Parameters.AddWithValue("$q", questionId);
            link.Parameters.AddWithValue("$source", reference.SourceId.Value.ToString("D"));
            link.Parameters.AddWithValue("$revision", reference.Revision);
            link.Parameters.AddWithValue("$start", reference.Start);
            link.Parameters.AddWithValue("$length", reference.Length);
            link.ExecuteNonQuery();
        }
        transaction.Commit();
        return new QuestionRecord(new QuestionId(Guid.Parse(questionId)), id, target, createdBy, text, purpose, sources, DraftState.Draft);
    }

    /// <summary>標記問句已向受詢人實際提出。</summary>
    public QuestionTraceRecord MarkQuestionAsked(CaseId id, QuestionId questionId, DateTimeOffset askedAt, ParticipantId? expectedTarget = null)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (questionId.Value == Guid.Empty) throw new ArgumentException("Question ID is required.", nameof(questionId));
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var check = connection.CreateCommand();
        check.Transaction = transaction;
        check.CommandText = "SELECT review, participant_id, asked_at FROM question WHERE id = $q AND case_id = $case";
        check.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        check.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        string? review = null;
        ParticipantId target = default!;
        DateTimeOffset? existingAskedAt = null;
        using (var reader = check.ExecuteReader())
        {
            if (!reader.Read()) throw new KeyNotFoundException("Question not found in this case.");
            review = reader.GetString(0);
            target = new ParticipantId(Guid.Parse(reader.GetString(1)));
            if (!reader.IsDBNull(2)) existingAskedAt = DateTimeOffset.ParseExact(reader.GetString(2), "O", CultureInfo.InvariantCulture);
        }
        if (review != "Confirmed") throw new InvalidOperationException("問句需先人工確認，才可標記為已提出。");

        if (expectedTarget is { } declared && declared.Value != target.Value)
            throw new InvalidOperationException("問句受詢人與預期對象不符。");

        // 已提出的問句可重入標記，但不改寫原提出時間（觸發器已防止 SQL 層改寫）。
        if (existingAskedAt is { } existing)
            return new QuestionTraceRecord(questionId, id, target, string.Empty, string.Empty, DraftState.Draft, QuestionOrigin.Legacy, false, null, existing, []);

        // 順序防線：非開放式第一題的問句要標記已提出前，
        // 該受詢人的開放式第一題必須已提出。
        using var openingCheck = connection.CreateCommand();
        openingCheck.Transaction = transaction;
        openingCheck.CommandText = "SELECT is_opening FROM question WHERE id = $q AND case_id = $case";
        openingCheck.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        openingCheck.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        bool isOpening = (long)(openingCheck.ExecuteScalar() ?? 0L) != 0;
        if (!isOpening)
        {
            using var askedCheck = connection.CreateCommand();
            askedCheck.Transaction = transaction;
            askedCheck.CommandText = "SELECT COUNT(1) FROM question WHERE case_id = $case AND participant_id = $p AND is_opening = 1 AND asked_at IS NOT NULL";
            askedCheck.Parameters.AddWithValue("$case", id.Value.ToString("D"));
            askedCheck.Parameters.AddWithValue("$p", target.Value.ToString("D"));
            long askedOpenings = (long)(askedCheck.ExecuteScalar() ?? 0L);
            if (askedOpenings == 0)
                throw new InvalidOperationException("該受詢人尚未提出開放式第一題，不得標記其他問句為已提出。");
        }
        using var mark = connection.CreateCommand();
        mark.Transaction = transaction;
        mark.CommandText = "UPDATE question SET asked_at = $at WHERE id = $q AND case_id = $case";
        mark.Parameters.AddWithValue("$at", askedAt.ToString("O", CultureInfo.InvariantCulture));
        mark.Parameters.AddWithValue("$q", questionId.Value.ToString("D"));
        mark.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        mark.ExecuteNonQuery();
        transaction.Commit();
        return new QuestionTraceRecord(questionId, id, target, string.Empty, string.Empty, DraftState.Draft, QuestionOrigin.Legacy, false, null, askedAt, []);
    }

    /// <summary>讀取本案全部問句追蹤紀錄。</summary>
    public IReadOnlyList<QuestionTraceRecord> ListQuestionTraces(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT q.id, q.participant_id, q.content, q.purpose, q.review, COALESCE(q.generation_kind, q.origin), q.created_at, q.asked_at, q.is_opening,
                   s.source_id, s.revision, s.start, s.length
            FROM question q LEFT JOIN question_source s ON s.question_id = q.id
            WHERE q.case_id = $case ORDER BY q.rowid, s.rowid
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<QuestionTraceRecord>();
        while (reader.Read())
        {
            var questionId = new QuestionId(Guid.Parse(reader.GetString(0)));
            var sources = new List<SourceReference>();
            if (!reader.IsDBNull(9))
                sources.Add(new SourceReference(new SourceId(Guid.Parse(reader.GetString(9))), reader.GetInt64(10), reader.GetInt32(11), reader.GetInt32(12)));
            var existing = result.FindIndex(q => q.Id == questionId);
            if (existing < 0)
                result.Add(new QuestionTraceRecord(
                    questionId, id, new ParticipantId(Guid.Parse(reader.GetString(1))), reader.GetString(2), reader.GetString(3),
                    Enum.Parse<DraftState>(reader.GetString(4)), Enum.Parse<QuestionOrigin>(reader.GetString(5)),
                    reader.GetInt32(8) == 1,
                    reader.IsDBNull(6) ? null : DateTimeOffset.ParseExact(reader.GetString(6), "O", CultureInfo.InvariantCulture),
                    reader.IsDBNull(7) ? null : DateTimeOffset.ParseExact(reader.GetString(7), "O", CultureInfo.InvariantCulture),
                    sources));
            else
                result[existing] = result[existing] with { Sources = result[existing].Sources.Concat(sources).ToArray() };
        }
        return result.AsReadOnly();
    }
}
