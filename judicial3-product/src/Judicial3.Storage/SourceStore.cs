using System.Globalization;
using System.Security.Cryptography;
using Judicial3.Application;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

namespace Judicial3.Storage;

public sealed partial class SourceStore : ICaseStore
{
    private const int ApplicationId = 1244877363;
    private const int SchemaVersion = 21;

    private const string ContentSchemaV1 = """
        CREATE TABLE IF NOT EXISTS case_record (
            id TEXT PRIMARY KEY NOT NULL,
            initial_name TEXT NOT NULL CHECK(length(trim(initial_name)) > 0),
            revision INTEGER NOT NULL DEFAULT 0 CHECK(revision >= 0)
        );
        CREATE TABLE IF NOT EXISTS source_record (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            revision INTEGER NOT NULL CHECK(revision > 0),
            content TEXT NOT NULL CHECK(length(trim(content)) > 0),
            recorded_at TEXT NOT NULL,
            UNIQUE(case_id, revision)
        );
        CREATE TABLE IF NOT EXISTS analysis_draft (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            source_revision INTEGER NOT NULL CHECK(source_revision > 0),
            content TEXT NOT NULL CHECK(length(trim(content)) > 0),
            state TEXT NOT NULL CHECK(state IN ('Draft', 'Confirmed', 'Rejected', 'Stale'))
        );
        CREATE TRIGGER IF NOT EXISTS case_no_id_update BEFORE UPDATE OF id ON case_record BEGIN SELECT RAISE(ABORT, 'case id is immutable'); END;
        CREATE TRIGGER IF NOT EXISTS case_no_delete BEFORE DELETE ON case_record BEGIN SELECT RAISE(ABORT, 'case deletion is disabled'); END;
        CREATE TRIGGER IF NOT EXISTS case_revision_only_increment BEFORE UPDATE OF revision ON case_record
        WHEN NEW.revision <> OLD.revision + 1
        BEGIN SELECT RAISE(ABORT, 'case revision may only increment by one'); END;
        CREATE TRIGGER IF NOT EXISTS source_no_update BEFORE UPDATE ON source_record BEGIN SELECT RAISE(ABORT, 'source is append only'); END;
        CREATE TRIGGER IF NOT EXISTS source_no_delete BEFORE DELETE ON source_record BEGIN SELECT RAISE(ABORT, 'source is append only'); END;
        """;
    private const string ContentSchemaV4 = """
        CREATE TABLE IF NOT EXISTS participant (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            name TEXT NOT NULL CHECK(length(trim(name)) > 0),
            role TEXT NOT NULL CHECK(role IN ('Victim', 'Suspect', 'Witness', 'Other')),
            aliases TEXT NOT NULL DEFAULT '[]'
        );
        CREATE TABLE IF NOT EXISTS fact (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            content TEXT NOT NULL CHECK(length(trim(content)) > 0),
            confidence TEXT NOT NULL CHECK(confidence IN ('Asserted', 'Corroborated', 'Disputed', 'Unknown'))
        );
        CREATE TABLE IF NOT EXISTS fact_source (
            fact_id TEXT NOT NULL REFERENCES fact(id),
            source_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision > 0),
            start INTEGER NOT NULL CHECK(start >= 0),
            length INTEGER NOT NULL CHECK(length > 0),
            PRIMARY KEY (fact_id, source_id, revision, start, length)
        );
        CREATE TABLE IF NOT EXISTS question (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            participant_id TEXT NOT NULL REFERENCES participant(id),
            content TEXT NOT NULL CHECK(length(trim(content)) > 0),
            purpose TEXT NOT NULL CHECK(length(trim(purpose)) > 0),
            review TEXT NOT NULL DEFAULT 'Draft' CHECK(review IN ('Draft', 'Confirmed', 'Rejected', 'Stale'))
        );
        CREATE TABLE IF NOT EXISTS question_source (
            question_id TEXT NOT NULL REFERENCES question(id),
            source_id TEXT NOT NULL,
            revision INTEGER NOT NULL CHECK(revision > 0),
            start INTEGER NOT NULL CHECK(start >= 0),
            length INTEGER NOT NULL CHECK(length > 0),
            PRIMARY KEY (question_id, source_id, revision, start, length)
        );
        CREATE TABLE IF NOT EXISTS answer_record (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            question_id TEXT NOT NULL REFERENCES question(id),
            content TEXT NOT NULL CHECK(length(trim(content)) > 0),
            recorded_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS question_no_delete BEFORE DELETE ON question BEGIN SELECT RAISE(ABORT, 'question is append only'); END;
        CREATE TRIGGER IF NOT EXISTS question_no_rewrite BEFORE UPDATE OF id, case_id, participant_id, content, purpose ON question BEGIN SELECT RAISE(ABORT, 'question content is append only'); END;
        CREATE TRIGGER IF NOT EXISTS question_review_transition BEFORE UPDATE OF review ON question
        WHEN NOT (
            (OLD.review = 'Draft' AND NEW.review IN ('Confirmed', 'Rejected', 'Stale'))
            OR (OLD.review = 'Confirmed' AND NEW.review = 'Stale')
        )
        BEGIN SELECT RAISE(ABORT, 'invalid question review transition'); END;
        CREATE TRIGGER IF NOT EXISTS question_same_case_participant BEFORE INSERT ON question
        WHEN (SELECT case_id FROM participant WHERE id = NEW.participant_id) IS NULL
          OR (SELECT case_id FROM participant WHERE id = NEW.participant_id) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'question participant must belong to the same case'); END;
        CREATE TRIGGER IF NOT EXISTS fact_source_same_case BEFORE INSERT ON fact_source
        WHEN (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) IS NULL
          OR (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) <> (SELECT case_id FROM fact WHERE id = NEW.fact_id)
        BEGIN SELECT RAISE(ABORT, 'fact source must belong to the same case'); END;
        CREATE TRIGGER IF NOT EXISTS question_source_same_case BEFORE INSERT ON question_source
        WHEN (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) IS NULL
          OR (SELECT case_id FROM source_record WHERE id = NEW.source_id AND revision = NEW.revision) <> (SELECT case_id FROM question WHERE id = NEW.question_id)
        BEGIN SELECT RAISE(ABORT, 'question source must belong to the same case'); END;
        CREATE TRIGGER IF NOT EXISTS answer_same_case BEFORE INSERT ON answer_record
        WHEN (SELECT case_id FROM question WHERE id = NEW.question_id) IS NULL
          OR (SELECT case_id FROM question WHERE id = NEW.question_id) <> NEW.case_id
        BEGIN SELECT RAISE(ABORT, 'answer must belong to the same case as its question'); END;
        CREATE TRIGGER IF NOT EXISTS answer_no_update BEFORE UPDATE ON answer_record BEGIN SELECT RAISE(ABORT, 'answer is append only'); END;
        CREATE TRIGGER IF NOT EXISTS answer_no_delete BEFORE DELETE ON answer_record BEGIN SELECT RAISE(ABORT, 'answer is append only'); END;
        """;
    private const string ContentSchemaV6 = """
        CREATE TABLE IF NOT EXISTS system_setting (
            key TEXT PRIMARY KEY NOT NULL CHECK(length(trim(key)) > 0),
            value TEXT NOT NULL,
            updated_at TEXT NOT NULL
        );
        """;

    /// <summary>v7：補 fact／fact_source 的 append-only 防線，並將 participant 定為 append-only（擋 DELETE）。</summary>
    private const string ContentSchemaV7 = """
        CREATE TRIGGER IF NOT EXISTS fact_no_rewrite BEFORE UPDATE ON fact BEGIN SELECT RAISE(ABORT, 'fact is append only'); END;
        CREATE TRIGGER IF NOT EXISTS fact_no_delete BEFORE DELETE ON fact BEGIN SELECT RAISE(ABORT, 'fact is append only'); END;
        CREATE TRIGGER IF NOT EXISTS fact_source_no_rewrite BEFORE UPDATE ON fact_source BEGIN SELECT RAISE(ABORT, 'fact source is append only'); END;
        CREATE TRIGGER IF NOT EXISTS fact_source_no_delete BEFORE DELETE ON fact_source BEGIN SELECT RAISE(ABORT, 'fact source is append only'); END;
        CREATE TRIGGER IF NOT EXISTS participant_no_delete BEFORE DELETE ON participant BEGIN SELECT RAISE(ABORT, 'participant is append only'); END;
        """;
    /// <summary>v8：case_name_history（R-09 F-04）——更名歷史持久化；僅追加，不得改寫或刪除。</summary>
    private const string ContentSchemaV8 = """
        CREATE TABLE IF NOT EXISTS case_name_history (
            id TEXT PRIMARY KEY NOT NULL,
            case_id TEXT NOT NULL REFERENCES case_record(id),
            name TEXT NOT NULL CHECK(length(trim(name)) > 0),
            recorded_at TEXT NOT NULL
        );
        CREATE TRIGGER IF NOT EXISTS case_name_history_no_rewrite BEFORE UPDATE ON case_name_history BEGIN SELECT RAISE(ABORT, 'case name history is append only'); END;
        CREATE TRIGGER IF NOT EXISTS case_name_history_no_delete BEFORE DELETE ON case_name_history BEGIN SELECT RAISE(ABORT, 'case name history is append only'); END;
        """;
    /// <summary>
    /// v9（票 03 F-03）：放寬問句 review 轉移，允許 Confirmed → Stale（不得 Stale → Confirmed）。
    /// 既有資料庫的 trigger 已存在，須 DROP 後重建；新建資料庫直接以 V1 的新定義生效。
    /// </summary>
    private const string ContentSchemaV9 = """
        DROP TRIGGER IF EXISTS question_review_transition;
        CREATE TRIGGER question_review_transition BEFORE UPDATE OF review ON question
        WHEN NOT (
            (OLD.review = 'Draft' AND NEW.review IN ('Confirmed', 'Rejected', 'Stale'))
            OR (OLD.review = 'Confirmed' AND NEW.review = 'Stale')
        )
        BEGIN SELECT RAISE(ABORT, 'invalid question review transition'); END;
        """;

    private readonly string databasePath;

    private SourceStore(string databasePath) => this.databasePath = Path.GetFullPath(databasePath);

    public static SourceStore CreateNew(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var store = new SourceStore(databasePath);
        bool walExisted = File.Exists(store.databasePath + "-wal");
        bool shmExisted = File.Exists(store.databasePath + "-shm");
        try
        {
            using (new FileStream(store.databasePath, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        }
        catch
        {
            throw;
        }
        try
        {
            using var connection = store.Connect();
            using (var journal = connection.CreateCommand())
            {
                journal.CommandText = "PRAGMA journal_mode = WAL";
                if (!string.Equals(journal.ExecuteScalar() as string, "wal", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("WAL mode could not be enabled.");
            }
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                PRAGMA application_id = 1244877363;
                """ + ContentSchemaV1 + ContentSchemaV4 + ContentSchemaV5 + ContentSchemaV6 + ContentSchemaV7 + ContentSchemaV8 + ContentSchemaV9 + ContentSchemaV10 + ContentSchemaV11 + ContentSchemaV12 + ContentSchemaV13 + ContentSchemaV14 + ContentSchemaV15 + ContentSchemaV16 + ContentSchemaV17 + ContentSchemaV18 + ContentSchemaV19 + ContentSchemaV20 + ContentSchemaV21 + """
                PRAGMA user_version = 21;
                """;
            command.ExecuteNonQuery();
            transaction.Commit();
            return store;
        }
        catch
        {
            TryDelete(store.databasePath);
            if (!walExisted) TryDelete(store.databasePath + "-wal");
            if (!shmExisted) TryDelete(store.databasePath + "-shm");
            throw;
        }
    }

    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    public static SourceStore OpenExisting(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        var store = new SourceStore(databasePath);
        using (var connection = store.Connect())
        {
            if (GetPragma(connection, "application_id") != ApplicationId)
                throw new InvalidDataException("Database is not a judicial3 source store.");
            long version = GetPragma(connection, "user_version");
            while (version < SchemaVersion)
            {
                if (version == 2) { store.Migrate2To3(); version = 3; }
                else if (version == 3) { store.Migrate3To4(); version = 4; }
                else if (version == 4) { store.Migrate4To5(); version = 5; }
                else if (version == 5) { store.Migrate5To6(); version = 6; }
                else if (version == 6) { store.Migrate6To7(); version = 7; }
                else if (version == 7) { store.Migrate7To8(); version = 8; }
                else if (version == 8) { store.Migrate8To9(); version = 9; }
                else if (version == 9) { store.Migrate9To10(); version = 10; }
                else if (version == 10) { store.Migrate10To11(); version = 11; }
                else if (version == 11) { store.Migrate11To12(); version = 12; }
                else if (version == 12) { store.Migrate12To13(); version = 13; }
                else if (version == 13) { store.Migrate13To14(); version = 14; }
                else if (version == 14) { store.Migrate14To15(); version = 15; }
                else if (version == 15) { store.Migrate15To16(); version = 16; }
                else if (version == 16) { store.Migrate16To17(); version = 17; }
                else if (version == 17) { store.Migrate17To18(); version = 18; }
                else if (version == 18) { store.Migrate18To19(); version = 19; }
                else if (version == 19) { store.Migrate19To20(); version = 20; }
                else if (version == 20) { store.Migrate20To21(); version = 21; }
                else throw new InvalidDataException($"Unsupported schema version {version}.");
            }
            if (version != SchemaVersion) throw new InvalidDataException($"Unsupported schema version {version}.");
            using var checkpoint = connection.CreateCommand();
            checkpoint.CommandText = "PRAGMA wal_checkpoint(FULL)";
            checkpoint.ExecuteNonQuery();
        }
        return store;
    }

    private void Migrate2To3()
    {
        string backup = databasePath + ".migrate-v2-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            CREATE TRIGGER IF NOT EXISTS case_revision_only_increment BEFORE UPDATE OF revision ON case_record
            WHEN NEW.revision <> OLD.revision + 1
            BEGIN SELECT RAISE(ABORT, 'case revision may only increment by one'); END;
            PRAGMA user_version = 3;
            """;
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private void Migrate5To6()
    {
        string backup = databasePath + ".migrate-v5-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV6 + "PRAGMA user_version = 6;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>
    /// v6 → v7：補 fact／fact_source 的 append-only 觸發器與 participant 的刪除防線。
    /// 沿既有遷移鏈慣例：先寫一份遷移前備份，DDL 與 <c>PRAGMA user_version</c> 收在同一個交易內；
    /// 任一步失敗則交易回復，資料庫維持 v6 且可由備份還原。
    /// </summary>
    /// <remarks>
    /// participant 政策（v7 定案）：append-only，直接 <c>DELETE</c> 由觸發器擋下。
    /// 姓名／別名／角色的更正不走直接改寫資料庫，而是經應用層命令（同 <c>case.rename</c> 的模式）
    /// 追加歷史後才生效；該命令尚未實作，本版不新增 participant 的 UPDATE 防線，
    /// 以免先行封死後續帶歷史的更正流程。
    /// </remarks>
    private void Migrate6To7()
    {
        string backup = databasePath + ".migrate-v6-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV7 + "PRAGMA user_version = 7;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    private void Migrate7To8()
    {
        string backup = databasePath + ".migrate-v7-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV8 + "PRAGMA user_version = 8;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>
    /// v8 → v9（票 03 F-03）：放寬問句 review 轉移為允許 Confirmed → Stale。
    /// 沿既有遷移鏈慣例：先寫遷移前備份，DDL 與 <c>PRAGMA user_version</c> 收在同一交易內；
    /// 失敗則回復，資料庫維持 v8。可重入：trigger 以 DROP＋CREATE 重建。
    /// </summary>
    private void Migrate8To9()
    {
        string backup = databasePath + ".migrate-v8-" + DateTimeOffset.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
        BackupSqliteToNewFile(backup);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = ContentSchemaV9 + "PRAGMA user_version = 9;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>v9 → v10（票 01）：ai_operation 稽核表與 legal_source 驗證契約；實作在 SourceStore.LegalSources.cs。</summary>
    private partial void Migrate9To10();

    /// <summary>v10 → v11（票 03）：程序身分／詢問場次／問句計畫；實作在 SourceStore.Inquiry.cs。</summary>
    private partial void Migrate10To11();
    /// <summary>v11 → v12（票 02）：元素級構成要件分析落庫；實作在 SourceStore.Analysis.cs。</summary>
    private partial void Migrate11To12();
    /// <summary>
    /// v12 → v13（票 Core 03）：開放式第一題、建立時間與「已實際提出」狀態；
    /// 實作在 SourceStore.OpenQuestion.cs（先備份、單一交易 expand、舊問句不猜已提出狀態）。
    /// </summary>
    private partial void Migrate12To13();
    /// <summary>
    /// v13 → v14（T01）：事實分類、來源種類、候選罪名（含來源軌跡與決策歷史）、報案人主張罪名。
    /// 實作在 SourceStore.CandidateOffense.cs（先備份、單一交易、可重入）。
    /// v14 為本階段的中繼版本；CreateNew 併入 ContentSchemaV14 後再由 ContentSchemaV15 補齊。
    /// </summary>
    private partial void Migrate13To14();
    /// <summary>
    /// v14 → v15（T02）：要件法源鍵／版本／核驗狀態與要件↔事實連結。
    /// 實作在 SourceStore.Analysis.cs（先備份、單一交易、可重入）。
    /// </summary>
    private partial void Migrate14To15();
    /// <summary>
    /// v15 → v16（智慧問句單元）：問句狀態、構成要件、待查明事實、法條依據、輪次。
    /// 實作在 SourceStore.Inquiry.cs（question_meta 表，可重入）。
    /// </summary>
    private partial void Migrate15To16();
    /// <summary>
    /// v16 → v17（T04）：analysis_element 核驗狀態擴充 FAILED／OUTDATED。
    /// 實作在 SourceStore.Analysis.cs（rename→add→copy→drop 保留既有值，I-07；
    /// 舊版已遷移 DB 的歷史 VERIFIED 不可還原，註記見該檔常數摘要）。
    /// </summary>
    private partial void Migrate16To17();
    /// <summary>
    /// v17 → v18（FOLLOWUP-UI-001）：動態追問工作階段、要件快照、草稿、回答與事件。
    /// 實作在 SourceStore.FollowUp.cs（只追加；草稿僅人工審查可改處置與文字）。
    /// </summary>
    private partial void Migrate17To18();
    /// <summary>
    /// v18 → v19（G5 第 4 階段）：核心爭點與證據缺口持久化。
    /// 實作在 SourceStore.CoreIssue.cs（先備份、單一交易、可重入）。
    /// </summary>
    private partial void Migrate18To19();
    /// <summary>
    /// v19 → v20（GAP-031）：附加證據事件與局部影響表。
    /// 實作在 SourceStore.Evidence.cs（先備份、單一交易、可重入）。
    /// </summary>
    private partial void Migrate19To20();
    /// <summary>
    /// v20 → v21（效能＋I-10）：分析路徑常用查詢鍵索引，及 analysis_draft 狀態轉移 trigger。
    /// 實作在 SourceStore.Performance.cs（先備份、單一交易、IF NOT EXISTS 可重入）。
    /// </summary>
    private partial void Migrate20To21();

    public void CreateCase(CaseId id, string initialName)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(initialName);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = "INSERT INTO case_record(id, initial_name) VALUES ($id, $name)";
        command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$name", initialName);
        command.ExecuteNonQuery();
        InsertNameHistory(command, id, initialName, DateTimeOffset.Now);
        transaction.Commit();
    }

    private static void InsertNameHistory(SqliteCommand command, CaseId id, string name, DateTimeOffset recordedAt)
    {
        command.CommandText = """
            INSERT INTO case_name_history(id, case_id, name, recorded_at) VALUES ($hid, $hcase, $hname, $hat)
            """;
        command.Parameters.AddWithValue("$hid", Guid.NewGuid().ToString("D"));
        command.Parameters.AddWithValue("$hcase", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$hname", name);
        command.Parameters.AddWithValue("$hat", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        command.ExecuteNonQuery();
        command.Parameters.Clear();
    }

    public IReadOnlyList<CaseSummary> ListCases()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, initial_name, revision FROM case_record ORDER BY rowid DESC";
        using var reader = command.ExecuteReader();
        var result = new List<CaseSummary>();
        while (reader.Read())
            result.Add(new CaseSummary(new CaseId(Guid.Parse(reader.GetString(0))), reader.GetString(1), reader.GetInt64(2)));
        return result.AsReadOnly();
    }

    public void RenameCase(CaseId id, string newName)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(newName);
        string trimmed = newName.Trim();
        if (trimmed.Length > 200) throw new ArgumentException("Case name must be at most 200 characters.", nameof(newName));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        DateTimeOffset now = DateTimeOffset.Now;
        using var transaction = connection.BeginTransaction();
        command.Transaction = transaction;
        command.CommandText = "UPDATE case_record SET initial_name = $name WHERE id = $id";
        command.Parameters.AddWithValue("$name", trimmed);
        command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Case not found.");
        InsertNameHistory(command, id, trimmed, now);
        transaction.Commit();
    }

    /// <summary>更名歷史（R-09 F-04）：建立時的首名與每次更名後的名稱，按時間序返回。</summary>
    public IReadOnlyList<(string Name, DateTimeOffset RecordedAt)> ReadCaseNameHistory(CaseId id)
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT name, recorded_at FROM case_name_history WHERE case_id = $id ORDER BY recorded_at, rowid";
        command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<(string, DateTimeOffset)>();
        while (reader.Read())
            result.Add((reader.GetString(0), DateTimeOffset.Parse(reader.GetString(1), CultureInfo.InvariantCulture)));
        return result;
    }

    public SourceRecord AppendSource(CaseId id, long expectedRevision, string content, DateTimeOffset recordedAt)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (expectedRevision < 0 || expectedRevision == long.MaxValue) throw new ArgumentOutOfRangeException(nameof(expectedRevision));
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var update = connection.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = "UPDATE case_record SET revision = revision + 1 WHERE id = $id AND revision = $revision";
        update.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        update.Parameters.AddWithValue("$revision", expectedRevision);
        if (update.ExecuteNonQuery() != 1) throw new InvalidOperationException("Case missing or source revision has changed.");
        var source = new SourceRecord(SourceId.New(), content, expectedRevision + 1, recordedAt);
        using var insert = connection.CreateCommand();
        insert.Transaction = transaction;
        insert.CommandText = "INSERT INTO source_record(id, case_id, revision, content, recorded_at) VALUES ($source, $case, $revision, $content, $at)";
        insert.Parameters.AddWithValue("$source", source.Id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        insert.Parameters.AddWithValue("$revision", source.Revision);
        insert.Parameters.AddWithValue("$content", source.Text);
        insert.Parameters.AddWithValue("$at", source.RecordedAt.ToString("O", CultureInfo.InvariantCulture));
        insert.ExecuteNonQuery();
        using var stale = connection.CreateCommand();
        stale.Transaction = transaction;
        stale.CommandText = "UPDATE analysis_draft SET state = 'Stale' WHERE case_id = $case AND state IN ('Draft', 'Confirmed')";
        stale.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        stale.ExecuteNonQuery();
        // R-12（票 07 F-03）：來源修訂後，依賴舊來源的已確認條陳轉 Stale；
        // brief 的 source_revision 落後於案件 revision 即視為過期（Confirmed → Stale）。
        using var staleBrief = connection.CreateCommand();
        staleBrief.Transaction = transaction;
        staleBrief.CommandText = """
            UPDATE brief SET state = 'Stale'
            WHERE case_id = $case AND state = 'Confirmed'
              AND source_revision < (SELECT revision FROM case_record WHERE id = $case)
            """;
        staleBrief.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        staleBrief.ExecuteNonQuery();
        // 票 03 F-03：來源修訂後，有來源連結且連結 revision 落後的 Draft／Confirmed 問句轉 Stale；
        // 無來源連結的手動問句不受影響；既有回答保留（answer_record 不動）。
        using var staleQuestion = connection.CreateCommand();
        staleQuestion.Transaction = transaction;
        staleQuestion.CommandText = """
            UPDATE question SET review = 'Stale'
            WHERE case_id = $case AND review IN ('Draft', 'Confirmed')
              AND EXISTS (
                SELECT 1 FROM question_source s
                WHERE s.question_id = question.id AND s.revision < (SELECT revision FROM case_record WHERE id = $case)
              )
            """;
        staleQuestion.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        staleQuestion.ExecuteNonQuery();
        // T05：來源推進時，source_revision 落後的 pending ai_operation 轉 Superseded；
        // 晚到的 AI 回應在 Complete 時因狀態非 Pending 被拒，舊產物不得誤入新資料。
        using var staleAiOperation = connection.CreateCommand();
        staleAiOperation.Transaction = transaction;
        staleAiOperation.CommandText = """
            UPDATE ai_operation SET status = 'Superseded', discarded_reason = 'Source advanced', completed_at = $at
            WHERE case_id = $case AND status = 'Pending'
              AND source_revision < (SELECT revision FROM case_record WHERE id = $case)
            """;
        staleAiOperation.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        staleAiOperation.Parameters.AddWithValue("$at", recordedAt.ToString("O", CultureInfo.InvariantCulture));
        staleAiOperation.ExecuteNonQuery();
        transaction.Commit();
        return source;
    }

    public AnalysisDraft AddAnalysisDraft(CaseId id, string content, long sourceRevision)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        ArgumentException.ThrowIfNullOrWhiteSpace(content);
        if (sourceRevision <= 0) throw new ArgumentOutOfRangeException(nameof(sourceRevision));
        var draft = new AnalysisDraft(Guid.NewGuid(), content, sourceRevision, DraftState.Draft);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO analysis_draft(id, case_id, source_revision, content, state)
            SELECT $draft, id, revision, $content, 'Draft' FROM case_record
            WHERE id = $case AND revision = $revision
            """;
        command.Parameters.AddWithValue("$draft", draft.Id.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$revision", sourceRevision);
        command.Parameters.AddWithValue("$content", draft.Text);
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Case missing or source revision has changed.");
        return draft;
    }

    public void ReviewAnalysis(CaseId id, Guid draftId, bool approve)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (draftId == Guid.Empty) throw new ArgumentException("Draft ID is required.", nameof(draftId));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE analysis_draft SET state = $state
            WHERE id = $draft AND case_id = $case AND state = 'Draft'
            AND source_revision = (SELECT revision FROM case_record WHERE id = $case)
            """;
        command.Parameters.AddWithValue("$state", approve ? "Confirmed" : "Rejected");
        command.Parameters.AddWithValue("$draft", draftId.ToString("D"));
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        if (command.ExecuteNonQuery() != 1) throw new InvalidOperationException("Draft missing, stale or already reviewed.");
    }

    public IReadOnlyList<AnalysisDraft> ReadAnalysisDrafts(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, content, source_revision, state FROM analysis_draft WHERE case_id = $case ORDER BY rowid";
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<AnalysisDraft>();
        while (reader.Read())
            result.Add(new AnalysisDraft(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetInt64(2), Enum.Parse<DraftState>(reader.GetString(3))));
        return result.AsReadOnly();
    }

    public IReadOnlyList<SourceRecord> ReadSources(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT id, content, revision, recorded_at, kind FROM source_record WHERE case_id = $id ORDER BY revision";
        command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        var result = new List<SourceRecord>();
        while (reader.Read())
            result.Add(new SourceRecord(new SourceId(Guid.Parse(reader.GetString(0))), reader.GetString(1), reader.GetInt64(2),
                DateTimeOffset.ParseExact(reader.GetString(3), "O", CultureInfo.InvariantCulture), Enum.Parse<SourceKind>(reader.GetString(4))));
        return result.AsReadOnly();
    }

    /// <summary>案件最後來源時間（MAX 投影，取代全量載入來源只為取最大值）。</summary>
    public DateTimeOffset? GetCaseLastSourceRecordedAt(CaseId id)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MAX(recorded_at) FROM source_record WHERE case_id = $id";
        command.Parameters.AddWithValue("$id", id.Value.ToString("D"));
        return command.ExecuteScalar() is string text
            ? DateTimeOffset.ParseExact(text, "O", CultureInfo.InvariantCulture)
            : null;
    }

    public string BackupSqliteToNewFile(string destinationPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);
        string path = Path.GetFullPath(destinationPath);
        foreach (string suffix in new[] { "-wal", "-shm", "-journal" })
            if (File.Exists(path + suffix)) throw new IOException("A destination sidecar already exists.");

        using var source = Connect();
        // 先把來源 WAL 完整合併進主檔，使備份檔位元組與「開啟後」狀態一致
        //（RestoreBackupToNewDirectory 驗證時 OpenExisting 的 checkpoint 不再改變位元組）。
        using (var preCheckpoint = source.CreateCommand())
        {
            preCheckpoint.CommandText = "PRAGMA wal_checkpoint(FULL)";
            preCheckpoint.ExecuteNonQuery();
        }
        long sourceVersion = GetPragma(source, "user_version");
        if (GetPragma(source, "application_id") != ApplicationId || sourceVersion < 1 || sourceVersion > SchemaVersion)
            throw new InvalidDataException("Source database has an unsupported identity or version.");
        bool created = false;
        try
        {
            using (new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            created = true;
            using (var target = new SqliteConnection(new SqliteConnectionStringBuilder
                { DataSource = path, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString()))
            {
                target.Open();
                source.BackupDatabase(target);
                if (GetPragma(target, "application_id") != ApplicationId || GetPragma(target, "user_version") != sourceVersion)
                    throw new InvalidDataException("Backup identity or version does not match.");
                using var check = target.CreateCommand();
                check.CommandText = "PRAGMA integrity_check";
                if (!string.Equals(check.ExecuteScalar() as string, "ok", StringComparison.Ordinal))
                    throw new InvalidDataException("Backup integrity check failed.");
                check.CommandText = "PRAGMA foreign_key_check";
                using var violations = check.ExecuteReader();
                if (violations.Read()) throw new InvalidDataException("Backup foreign key check failed.");
            }
            using var input = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(input));
        }
        catch
        {
            // I-06：備份失敗不得留下半成品檔（與其 sidecar）冒充可用備份。
            if (created)
            {
                foreach (string candidate in new[] { path, path + "-wal", path + "-shm", path + "-journal" })
                    if (File.Exists(candidate)) File.Delete(candidate);
            }
            throw;
        }
    }

    public string VerifySourceQuote(CaseId id, SourceId sourceId, long revision, int start, int length)
    {
        if (id.Value == Guid.Empty) throw new ArgumentException("Case ID is required.", nameof(id));
        if (sourceId.Value == Guid.Empty) throw new ArgumentException("Source ID is required.", nameof(sourceId));
        if (start < 0) throw new ArgumentOutOfRangeException(nameof(start));
        if (length <= 0) throw new ArgumentOutOfRangeException(nameof(length));
        // 單查投影取代全量載入本案來源後線性尋找（語義不變：找不到回 KeyNotFound，revision 不符由 ExtractFrom 拒絕）。
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT content, revision, recorded_at, kind FROM source_record
            WHERE case_id = $case AND id = $source
            """;
        command.Parameters.AddWithValue("$case", id.Value.ToString("D"));
        command.Parameters.AddWithValue("$source", sourceId.Value.ToString("D"));
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new KeyNotFoundException("Source record not found in this case.");
        var found = new SourceRecord(sourceId, reader.GetString(0), reader.GetInt64(1),
            DateTimeOffset.ParseExact(reader.GetString(2), "O", CultureInfo.InvariantCulture),
            Enum.Parse<SourceKind>(reader.GetString(3)));
        return new SourceReference(sourceId, revision, start, length).ExtractFrom(found);
    }

    private SqliteConnection Connect()
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadWrite, Pooling = false }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA foreign_keys = ON";
        command.ExecuteNonQuery();
        return connection;
    }

    private static long GetPragma(SqliteConnection connection, string name)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA " + name;
        return (long)(command.ExecuteScalar() ?? throw new InvalidDataException("Missing database metadata."));
    }

    public IReadOnlyList<SystemSetting> ListSystemSettings()
    {
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT key, value, updated_at FROM system_setting ORDER BY key";
        using var reader = command.ExecuteReader();
        var result = new List<SystemSetting>();
        while (reader.Read())
            result.Add(new SystemSetting(reader.GetString(0), reader.GetString(1), DateTimeOffset.ParseExact(reader.GetString(2), "O", CultureInfo.InvariantCulture)));
        return result.AsReadOnly();
    }

    public SystemSetting GetSystemSetting(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        using var connection = Connect();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT key, value, updated_at FROM system_setting WHERE key = $key";
        command.Parameters.AddWithValue("$key", key);
        using var reader = command.ExecuteReader();
        if (!reader.Read()) throw new KeyNotFoundException($"System setting '{key}' not found.");
        return new SystemSetting(reader.GetString(0), reader.GetString(1), DateTimeOffset.ParseExact(reader.GetString(2), "O", CultureInfo.InvariantCulture));
    }

    public void SetSystemSetting(string key, string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(value);
        using var connection = Connect();
        using var transaction = connection.BeginTransaction();
        using var upsert = connection.CreateCommand();
        upsert.Transaction = transaction;
        upsert.CommandText = """
            INSERT INTO system_setting(key, value, updated_at) VALUES ($key, $value, $at)
            ON CONFLICT(key) DO UPDATE SET value = $value, updated_at = $at
            """;
        upsert.Parameters.AddWithValue("$key", key);
        upsert.Parameters.AddWithValue("$value", value);
        upsert.Parameters.AddWithValue("$at", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        upsert.ExecuteNonQuery();
        transaction.Commit();
    }
}
