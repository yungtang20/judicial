using System.Text;
using Judicial3.Domain;
using Judicial3.Storage;
using Microsoft.Data.Sqlite;

Console.OutputEncoding = Encoding.UTF8;

string outputPath = args.Length > 0
    ? Path.GetFullPath(args[0])
    : Path.Combine(AppContext.BaseDirectory, "probe-console.txt");
Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
var reportWriter = new StreamWriter(outputPath, false, new UTF8Encoding(false));
Console.SetOut(reportWriter);

var rows = new List<(string Id, string Expected, string Actual, bool Pass)>();
string Describe(Exception ex) => "REJECT: " + ex.Message.Replace("\r", " ").Replace("\n", " ");
string Try(Action action)
{
    try { action(); return "ALLOW"; }
    catch (Exception ex) { return Describe(ex); }
}

void Case(string id, string expected, string actual, bool pass) => rows.Add((id, expected, actual, pass));

string tempRoot = Path.Combine(Path.GetTempPath(), "j3-v3-probe-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempRoot);
string dbPath = Path.Combine(tempRoot, "probe.db");

Console.WriteLine("=== A. 問句 STALE 矩陣（現行 schema v8，隔離檔案資料庫） ===");
Console.WriteLine($"temp db: {dbPath}");

var store = SourceStore.CreateNew(dbPath);
var caseId = CaseId.New();
store.CreateCase(caseId, "V3 虛構案件");
var s1 = store.AppendSource(caseId, 0, "虛構來源：甲於晚間交付包裹，乙在場。", DateTimeOffset.Parse("2026-01-01T10:00:00+08:00"));
var participant = store.AddParticipant(caseId, "甲", ParticipantRole.Witness, Array.Empty<string>());
var sourceRef = new SourceReference[] { new(s1.Id, s1.Revision, 0, 3) };

var qAnswered = store.AddQuestion(caseId, participant.Id, "你是否在場？", "釐清在場", sourceRef);
store.ReviewQuestion(caseId, qAnswered.Id, true);
store.RecordAnswer(caseId, qAnswered.Id, "否認在場。", DateTimeOffset.Parse("2026-01-01T11:00:00+08:00"));

var qConfirmed = store.AddQuestion(caseId, participant.Id, "你與乙的關係？", "釐清關係", sourceRef);
store.ReviewQuestion(caseId, qConfirmed.Id, true);

var qDraft = store.AddQuestion(caseId, participant.Id, "包裹內容物為何？", "釐清標的", sourceRef);

var qRejected = store.AddQuestion(caseId, participant.Id, "你是否說謊？", "測試拒絕", sourceRef);
store.ReviewQuestion(caseId, qRejected.Id, false);

var qUnlinked = store.AddQuestion(caseId, participant.Id, "有無補充意見？", "程序收尾", Array.Empty<SourceReference>());
store.ReviewQuestion(caseId, qUnlinked.Id, true);

var analysis = store.AddAnalysisDraft(caseId, "虛構分析草稿", s1.Revision);
store.ReviewAnalysis(caseId, analysis.Id, true);

store.AppendSource(caseId, s1.Revision, "虛構來源修訂：甲改稱當時在場。", DateTimeOffset.Parse("2026-01-02T09:00:00+08:00"));

var questionsAfter = store.ListQuestions(caseId);
string QState(string label) => questionsAfter.Single(q => q.Text == label).Review.ToString();

string answeredState = QState("你是否在場？");
string confirmedState = QState("你與乙的關係？");
string draftState = QState("包裹內容物為何？");
string rejectedState = QState("你是否說謊？");
string unlinkedState = QState("有無補充意見？");

Console.WriteLine($"[A1] 人工建立＋已確認＋有回答  EXPECTED=Stale  ACTUAL={answeredState}  {(answeredState == "Stale" ? "PASS" : "FAIL")}");
Case("A1", "Stale", answeredState, answeredState == "Stale");
Console.WriteLine($"[A2] 人工建立＋已確認＋無回答  EXPECTED=Stale  ACTUAL={confirmedState}  {(confirmedState == "Stale" ? "PASS" : "FAIL")}");
Case("A2", "Stale", confirmedState, confirmedState == "Stale");
Console.WriteLine($"[A3] 人工建立＋草稿          EXPECTED=Stale  ACTUAL={draftState}  {(draftState == "Stale" ? "PASS" : "FAIL")}");
Case("A3", "Stale", draftState, draftState == "Stale");
Console.WriteLine($"[A4] 人工建立＋已拒絕        EXPECTED=Rejected  ACTUAL={rejectedState}  {(rejectedState == "Rejected" ? "PASS" : "FAIL")}");
Case("A4", "Rejected", rejectedState, rejectedState == "Rejected");
Console.WriteLine($"[A10] 人工建立＋已確認＋無來源連結 EXPECTED=Confirmed（不受影響） ACTUAL={unlinkedState}  {(unlinkedState == "Confirmed" ? "PASS" : "FAIL")}");
Case("A10", "Confirmed", unlinkedState, unlinkedState == "Confirmed");

var draftsAfter = store.ReadAnalysisDrafts(caseId);
Console.WriteLine($"[A5] 對照：已確認分析草稿     EXPECTED=Stale  ACTUAL={draftsAfter.Single().State}  {(draftsAfter.Single().State == DraftState.Stale ? "PASS" : "FAIL")}");
Case("A5", "Stale", draftsAfter.Single().State.ToString(), draftsAfter.Single().State == DraftState.Stale);

using (var direct = new SqliteConnection($"Data Source={dbPath}"))
{
    direct.Open();
    string Force(string questionId, string label)
    {
        using var cmd = direct.CreateCommand();
        cmd.CommandText = "UPDATE question SET review = 'Stale' WHERE id = $id";
        cmd.Parameters.AddWithValue("$id", questionId);
        return Try(() => cmd.ExecuteNonQuery());
    }
    string tryConfirmed = Force(qConfirmed.Id.Value.ToString("D"), "confirmed");
    Console.WriteLine($"[A6] 直接 SQL：Confirmed→Stale  EXPECTED=REJECT  ACTUAL={tryConfirmed}  {(tryConfirmed.StartsWith("REJECT") ? "PASS" : "FAIL")}");
    Case("A6", "REJECT", tryConfirmed, tryConfirmed.StartsWith("REJECT"));

    string tryDraft = Force(qDraft.Id.Value.ToString("D"), "draft");
    Console.WriteLine($"[A7] 直接 SQL：Draft→Stale       EXPECTED=ALLOW   ACTUAL={tryDraft}  {(tryDraft == "ALLOW" ? "PASS" : "FAIL")}");
    Case("A7", "ALLOW", tryDraft, tryDraft == "ALLOW");

    using var info = direct.CreateCommand();
    info.CommandText = "PRAGMA table_info(question)";
    using var reader = info.ExecuteReader();
    var columns = new List<string>();
    while (reader.Read()) columns.Add(reader.GetString(1));
    bool hasOrigin = columns.Any(c => c.Contains("origin", StringComparison.OrdinalIgnoreCase) || c.Contains("generated", StringComparison.OrdinalIgnoreCase) || c.Contains("ai_", StringComparison.OrdinalIgnoreCase));
    Console.WriteLine($"[A8] 是否有 AI／人工來源欄位  EXPECTED=有  ACTUAL={(hasOrigin ? "有" : "無")}（欄位：{string.Join(",", columns)}）");
    Case("A8", "有", hasOrigin ? "有" : "無", hasOrigin);
}
var reusedDraft = questionsAfter.Single(q => q.Text == "包裹內容物為何？");
Console.WriteLine($"[A9] 直接 SQL 改 Draft 後重讀  ACTUAL={reusedDraft.Review}（未重新讀取，僅示意 trigger 已接受）");

Console.WriteLine();
Console.WriteLine("=== B. 範本欄位授權：NULL 語意與封閉式授權（記憶體 SQLite） ===");
using var mem = new SqliteConnection("Data Source=:memory:");
mem.Open();
void Exec(string sql)
{
    using var cmd = mem.CreateCommand();
    cmd.CommandText = sql;
    cmd.ExecuteNonQuery();
}
Exec("""
    CREATE TABLE template_field (
        template_id TEXT NOT NULL,
        version TEXT NOT NULL,
        field_id TEXT NOT NULL,
        approved INTEGER NOT NULL CHECK(approved IN (0,1)),
        PRIMARY KEY(template_id, version, field_id)
    );
    CREATE TABLE template_field_value (
        template_id TEXT NOT NULL,
        template_version TEXT NOT NULL,
        field_id TEXT,
        value TEXT NOT NULL
    );
    CREATE TRIGGER naive_insert BEFORE INSERT ON template_field_value
    WHEN (SELECT approved FROM template_field
          WHERE template_id = NEW.template_id
            AND version = NEW.template_version
            AND field_id = NEW.field_id) != 1
    BEGIN SELECT RAISE(ABORT, 'naive: field not approved'); END;
    """);
Exec("""
    INSERT INTO template_field(template_id, version, field_id, approved) VALUES
      ('T1','v1','F_OK',1),
      ('T1','v1','F_NO',0),
      ('T1','v2','F_OK',1);
    """);

string InsertNaive(string templateId, string version, object? fieldId, string value)
{
    using var cmd = mem.CreateCommand();
    cmd.CommandText = "INSERT INTO template_field_value(template_id, template_version, field_id, value) VALUES ($t,$v,$f,$x)";
    cmd.Parameters.AddWithValue("$t", templateId);
    cmd.Parameters.AddWithValue("$v", version);
    cmd.Parameters.AddWithValue("$f", fieldId ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$x", value);
    return Try(() => cmd.ExecuteNonQuery());
}

var b1 = InsertNaive("T1", "v1", "F_OK", "值1");
Console.WriteLine($"[B1] 存在且 approved=1     EXPECTED=ALLOW   ACTUAL={b1}  {(b1 == "ALLOW" ? "PASS" : "FAIL")}");
Console.WriteLine($"[B2] 存在但 approved=0     EXPECTED=REJECT  ACTUAL={InsertNaive("T1", "v1", "F_NO", "值2")}");
Console.WriteLine($"[B3] 欄位不存在（naive）    EXPECTED=REJECT  ACTUAL={InsertNaive("T1", "v1", "F_MISSING", "值3")}  <-- NULL 繞過");
Console.WriteLine($"[B4] template_id 不符（naive） EXPECTED=REJECT  ACTUAL={InsertNaive("T9", "v1", "F_OK", "值4")}  <-- NULL 繞過");
string b5 = InsertNaive("T1", "v1", null, "值5");
Console.WriteLine($"[B5] field_id 為 NULL（naive） EXPECTED=REJECT  ACTUAL={b5}  <-- NULL 繞過");Console.WriteLine($"[B6] 舊版本映射（naive）     EXPECTED=REJECT  ACTUAL={InsertNaive("T1", "v0", "F_OK", "值6")}  <-- NULL 繞過");

Exec("""
    DROP TRIGGER naive_insert;
    CREATE TRIGGER closed_insert BEFORE INSERT ON template_field_value
    WHEN NOT EXISTS (
        SELECT 1 FROM template_field
        WHERE template_id = NEW.template_id
          AND version = NEW.template_version
          AND field_id = NEW.field_id
          AND approved = 1)
    BEGIN SELECT RAISE(ABORT, 'closed: field must exist, match template/version, and be approved'); END;
    CREATE TRIGGER closed_update BEFORE UPDATE ON template_field_value
    WHEN NOT EXISTS (
        SELECT 1 FROM template_field
        WHERE template_id = NEW.template_id
          AND version = NEW.template_version
          AND field_id = NEW.field_id
          AND approved = 1)
    BEGIN SELECT RAISE(ABORT, 'closed: update target must be an approved field of this template version'); END;
    """);

string InsertClosed(string templateId, string version, object? fieldId, string value)
{
    using var cmd = mem.CreateCommand();
    cmd.CommandText = "INSERT INTO template_field_value(template_id, template_version, field_id, value) VALUES ($t,$v,$f,$x)";
    cmd.Parameters.AddWithValue("$t", templateId);
    cmd.Parameters.AddWithValue("$v", version);
    cmd.Parameters.AddWithValue("$f", fieldId ?? DBNull.Value);
    cmd.Parameters.AddWithValue("$x", value);
    return Try(() => cmd.ExecuteNonQuery());
}

var c1 = InsertClosed("T1", "v1", "F_OK", "封閉值1");
Console.WriteLine($"[B7] 存在且 approved=1（封閉）  EXPECTED=ALLOW   ACTUAL={c1}  {(c1 == "ALLOW" ? "PASS" : "FAIL")}");
Console.WriteLine($"[B8] 存在但 approved=0（封閉）  EXPECTED=REJECT  ACTUAL={InsertClosed("T1", "v1", "F_NO", "封閉值2")}");
Console.WriteLine($"[B9] 欄位不存在（封閉）        EXPECTED=REJECT  ACTUAL={InsertClosed("T1", "v1", "F_MISSING", "封閉值3")}");
Console.WriteLine($"[B10] template_id 不符（封閉）  EXPECTED=REJECT  ACTUAL={InsertClosed("T9", "v1", "F_OK", "封閉值4")}");
string b11 = InsertClosed("T1", "v1", null, "封閉值5");
Console.WriteLine($"[B11] field_id 為 NULL（封閉）  EXPECTED=REJECT  ACTUAL={b11}");
Console.WriteLine($"[B12] 舊版本映射（封閉）        EXPECTED=REJECT  ACTUAL={InsertClosed("T1", "v0", "F_OK", "封閉值6")}");

Exec("UPDATE template_field SET approved = 0 WHERE template_id='T1' AND version='v1' AND field_id='F_OK'");
Console.WriteLine($"[B13] 撤銷核准後新填（封閉）    EXPECTED=REJECT  ACTUAL={InsertClosed("T1", "v1", "F_OK", "撤銷後")}");

string UpdateClosed(string templateId, string version, string fieldId, string value)
{
    using var cmd = mem.CreateCommand();
    cmd.CommandText = "UPDATE template_field_value SET template_id=$t, template_version=$v, field_id=$f, value=$x WHERE rowid=1";
    cmd.Parameters.AddWithValue("$t", templateId);
    cmd.Parameters.AddWithValue("$v", version);
    cmd.Parameters.AddWithValue("$f", fieldId);
    cmd.Parameters.AddWithValue("$x", value);
    return Try(() => cmd.ExecuteNonQuery());
}
Console.WriteLine($"[B14] 改寫成未核准欄位（封閉）  EXPECTED=REJECT  ACTUAL={UpdateClosed("T1", "v1", "F_NO", "改寫")}");
Console.WriteLine($"[B15] 改寫成不存在欄位（封閉）  EXPECTED=REJECT  ACTUAL={UpdateClosed("T1", "v1", "F_MISSING", "改寫")}");

Console.WriteLine();
Console.WriteLine("=== C. 法源 Verified：CHECK 不足與驗證事件契約（記憶體 SQLite） ===");
using var legal = new SqliteConnection("Data Source=:memory:");
legal.Open();
void LExec(string sql)
{
    using var cmd = legal.CreateCommand();
    cmd.CommandText = sql;
    cmd.ExecuteNonQuery();
}
LExec("""
    CREATE TABLE legal_source (
        id TEXT PRIMARY KEY,
        name TEXT NOT NULL,
        version TEXT NOT NULL,
        sha256 TEXT NOT NULL,
        source_status TEXT NOT NULL CHECK(source_status IN
            ('SourceMissing','UnverifiedTranscript','RetrievedUnreviewed','Verified','Superseded')),
        effective_date TEXT NULL,
        verified_at TEXT NULL,
        verified_by TEXT NULL
    );
    INSERT INTO legal_source(id,name,version,sha256,source_status,effective_date,verified_at,verified_by)
    VALUES ('LS-113','警署刑偵字第1130013461號函','113-10-11','aaaa','UnverifiedTranscript',NULL,NULL,NULL);
    """);
string LUpdate(string sql)
{
    using var cmd = legal.CreateCommand();
    cmd.CommandText = sql;
    return Try(() => cmd.ExecuteNonQuery());
}
string c2 = LUpdate("UPDATE legal_source SET source_status='Verified' WHERE id='LS-113'");
Console.WriteLine($"[C1] 僅靠 CHECK：二手轉錄→Verified  EXPECTED=REJECT  ACTUAL={c2}  <-- CHECK 無法阻止");
Console.WriteLine($"[C2] 重設為 UnverifiedTranscript");
LExec("UPDATE legal_source SET source_status='UnverifiedTranscript' WHERE id='LS-113'");

LExec("""
    CREATE TABLE legal_source_verification (
        source_id TEXT NOT NULL REFERENCES legal_source(id),
        sha256 TEXT NOT NULL,
        source_version TEXT NOT NULL,
        verified_at TEXT NOT NULL,
        verified_by TEXT NOT NULL CHECK(length(trim(verified_by)) > 0),
        method TEXT NOT NULL CHECK(length(trim(method)) > 0),
        PRIMARY KEY(source_id, sha256, source_version)
    );
    CREATE TRIGGER legal_verified_insert BEFORE INSERT ON legal_source
    WHEN NEW.source_status = 'Verified' AND NOT EXISTS (
        SELECT 1 FROM legal_source_verification v
        WHERE v.source_id = NEW.id AND v.sha256 = NEW.sha256 AND v.source_version = NEW.version)
    BEGIN SELECT RAISE(ABORT, 'Verified requires a matching authorized verification record'); END;
    CREATE TRIGGER legal_verified_update BEFORE UPDATE OF source_status ON legal_source
    WHEN NEW.source_status = 'Verified' AND NOT EXISTS (
        SELECT 1 FROM legal_source_verification v
        WHERE v.source_id = NEW.id AND v.sha256 = NEW.sha256 AND v.source_version = NEW.version)
    BEGIN SELECT RAISE(ABORT, 'Verified requires a matching authorized verification record'); END;
    CREATE TRIGGER legal_verified_frozen BEFORE UPDATE OF sha256, version ON legal_source
    WHEN OLD.source_status = 'Verified'
    BEGIN SELECT RAISE(ABORT, 'Verified source cannot change sha256/version without re-verification'); END;
    """);

string c3 = LUpdate("UPDATE legal_source SET source_status='Verified' WHERE id='LS-113'");
Console.WriteLine($"[C3] 無驗證紀錄→Verified       EXPECTED=REJECT  ACTUAL={c3}  {(c3.StartsWith("REJECT") ? "PASS" : "FAIL")}");

string c4 = LUpdate("INSERT INTO legal_source(id,name,version,sha256,source_status) VALUES ('LS-NEW','虛構法源','v1','bbbb','Verified')");
Console.WriteLine($"[C4] 直接 INSERT Verified       EXPECTED=REJECT  ACTUAL={c4}  {(c4.StartsWith("REJECT") ? "PASS" : "FAIL")}");

LExec("INSERT INTO legal_source_verification(source_id,sha256,source_version,verified_at,verified_by,method) VALUES ('LS-113','WRONG','113-10-11','2026-02-01T00:00:00+08:00','審查員甲','正本核對')");
string c5 = LUpdate("UPDATE legal_source SET source_status='Verified' WHERE id='LS-113'");
Console.WriteLine($"[C5] 驗證紀錄 SHA 不符        EXPECTED=REJECT  ACTUAL={c5}  {(c5.StartsWith("REJECT") ? "PASS" : "FAIL")}");

LExec("DELETE FROM legal_source_verification");
LExec("INSERT INTO legal_source_verification(source_id,sha256,source_version,verified_at,verified_by,method) VALUES ('LS-113','aaaa','113-10-11','2026-02-01T00:00:00+08:00','審查員甲','正本核對')");
string c6 = LUpdate("UPDATE legal_source SET source_status='Verified', verified_at='2026-02-01T00:00:00+08:00', verified_by='審查員甲' WHERE id='LS-113'");
Console.WriteLine($"[C6] 相符驗證紀錄→Verified     EXPECTED=ALLOW   ACTUAL={c6}  {(c6 == "ALLOW" ? "PASS" : "FAIL")}");

string c7 = LUpdate("UPDATE legal_source SET sha256='cccc' WHERE id='LS-113'");
Console.WriteLine($"[C7] Verified 後換 SHA         EXPECTED=REJECT  ACTUAL={c7}  {(c7.StartsWith("REJECT") ? "PASS" : "FAIL")}");

string c8 = LUpdate("UPDATE legal_source SET source_status='Verified' WHERE id='LS-113'");
Console.WriteLine($"[C8] 已 Verified 重複更新       EXPECTED=ALLOW   ACTUAL={c8}  (驗證紀錄仍相符)");

LExec("DELETE FROM legal_source_verification");
string c9 = LUpdate("UPDATE legal_source SET source_status='Superseded' WHERE id='LS-113'");
Console.WriteLine($"[C9] 標記 Superseded            EXPECTED=ALLOW   ACTUAL={c9}");

Console.WriteLine();
Console.WriteLine("=== D. 程式實際行為補充 ===");
Console.WriteLine("D1: 問句無 source_revision／origin 欄位，來源修訂後不會自動 STALE。");
Console.WriteLine("D2: question_review_transition 只允許 Draft→Confirmed/Rejected/Stale，Confirmed 不可再轉 Stale。");
Console.WriteLine("D3: SourceStore.AppendSource 只 UPDATE analysis_draft 與 brief，未 UPDATE question。");

Console.WriteLine();
int pass = rows.Count(r => r.Pass);
var knownGapIds = new HashSet<string> { "A1", "A2", "A3", "A8" };
Console.WriteLine($"=== SUMMARY: {pass}/{rows.Count} PASS ===");
foreach (var r in rows.Where(r => !r.Pass))
{
    string kind = knownGapIds.Contains(r.Id) ? "KNOWN-GAP" : "UNEXPECTED";
    Console.WriteLine($"{kind} {r.Id}: EXPECTED={r.Expected} ACTUAL={r.Actual}");
}

// A1／A2 的 FAIL 是本輪要記錄的已知缺口，不是探針執行失敗；探針一律以 0 結束。
reportWriter.Flush();
reportWriter.Dispose();
Environment.ExitCode = 0;
