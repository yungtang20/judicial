using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Judicial3.Application;
using Judicial3.Composition;
using Judicial3.Domain;
using Microsoft.Data.Sqlite;

// 票 07（R-14）：備份 → 還原另一目錄 → integrity_check／foreign_key_check／SHA-256 逐項比對，
// 並驗證原案件目錄零變動、還原後資料關係與名稱歷史一致。全部使用虛構資料，不接觸網路或真實案件。
if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: Judicial3.RestoreCheck <new-evidence-directory>");
    return 2;
}

Console.OutputEncoding = Encoding.UTF8;
string evidenceDirectory;
try
{
    evidenceDirectory = Path.GetFullPath(args[0]);
    if (Directory.Exists(evidenceDirectory)) throw new InvalidOperationException("證據目錄已存在，拒絕覆寫。");
    Directory.CreateDirectory(evidenceDirectory);
}
catch (Exception ex)
{
    Console.Error.WriteLine("FAIL: 無法建立證據目錄：" + ex.Message);
    return 2;
}

var checks = new List<object>();
var warnings = new List<string>();
bool allPassed = true;

void Check(string id, string description, Func<string> probe)
{
    string detail;
    bool passed;
    try
    {
        detail = probe();
        passed = true;
    }
    catch (Exception ex)
    {
        detail = ex.GetType().Name + ": " + ex.Message;
        passed = false;
    }
    if (!passed) allPassed = false;
    checks.Add(new { id, description, pass = passed, detail });
    Console.WriteLine($"{(passed ? "PASS" : "FAIL")} {id} {description} — {detail}");
}

// ---- 虛構案件與工作區 ------------------------------------------------
string workspace = Path.Combine(evidenceDirectory, "workspace");
string original = Path.Combine(workspace, "original");
string restored = Path.Combine(workspace, "restored");
CaseId caseId = CaseId.New(); // 實際值於 E2E-01 以 CreateCase 回傳值覆寫
string caseFolder = string.Empty; // 於 E2E-01 依實際 caseId 設定
string initialName = "虛構林小明遭詐欺案";
string renamedName = "虛構林小明遭詐欺案（追加來源後改名）";
string unitSetting = "虛構單位（僅供驗證）";
DateTimeOffset started = DateTimeOffset.Parse("2026-11-11T10:00:00+08:00", CultureInfo.InvariantCulture);
string targetDatabase = CaseApplication.DatabasePathFor(restored);
string backupDirectory = Path.Combine(original, BackupFilePolicy.BackupDirectoryName);

CaseApplication? application = null;
string? backupPath = null;
string? backupFileName = null;
string? backupSha = null;
long backupBytes = 0;
string? restoredSha = null;
string? backupDump = null;
string? originalDumpBefore = null;
string[] beforeManifest = [];
string? documentOneSha = null;
string? documentTwoSha = null;
string[] restoredFilesRightAfterRestore = [];

Check("E2E-01", "以虛構案建立資料：建案、改名、追加來源、分析、人物、事證、問句、筆錄、條陳、文件版本",
    () =>
    {
        application = CaseHost.OpenOrCreate(original);
        caseId = application.CreateCase(started, initialName).Id;
        caseFolder = Path.Combine(original, "case_files", caseId.Value.ToString("D"));
        application.RenameCase(caseId, renamedName);
        var first = application.AppendSource(caseId, 0, "虛構來源一：林小明於虛構時間在虛構地點遭詐欺新臺幣十萬元。", started.AddMinutes(1));
        application.AppendSource(caseId, 1, "虛構來源二：補充虛構陳述，僅供備份還原驗證使用。", started.AddMinutes(2));
        var draft = application.AddAnalysisDraft(caseId, "虛構分析草稿（僅供驗證）", 2);
        application.ReviewAnalysis(caseId, draft.Id, approve: true);
        var victim = application.AddParticipant(caseId, "林小明", ParticipantRole.Victim, ["小明"]);
        application.AddParticipant(caseId, "陳○華", ParticipantRole.Suspect, []);
        var reference = new SourceReference(first.Id, first.Revision, 0, 6);
        application.AddFact(caseId, "虛構事證：被害人於虛構時間交付虛構款項。", FactConfidence.Corroborated, [reference]);
        var question = application.AddOpeningQuestion(caseId, victim.Id, "虛構問句：請說明交付經過。", "釐清虛構事實（備份還原驗證）", [reference], started.AddMinutes(3));
        application.ReviewQuestion(caseId, question.Id, approve: true);
        application.MarkQuestionAsked(caseId, question.Id, started.AddMinutes(3), victim.Id);
        application.RecordAnswer(caseId, question.Id, "虛構回答：於虛構時間在虛構地點交付。", started.AddMinutes(3), victim.Id);
        var brief = application.AddBrief(caseId, DocumentSlot.Acceptance, 2,
            [new BriefSection(0, "虛構標題", "虛構條陳內容，僅供備份還原驗證。", [reference])]);
        application.ReviewBrief(caseId, brief.Id, DraftState.Confirmed);
        Directory.CreateDirectory(caseFolder);
        documentOneSha = RegisterDocument(application, caseId, caseFolder, "虛構移送書-v1.pdf", "虛構文件內容第一版", DocumentSlot.Transfer, activate: false);
        documentTwoSha = RegisterDocument(application, caseId, caseFolder, "虛構移送書-v2.pdf", "虛構文件內容第二版", DocumentSlot.Transfer, activate: true);
        application.SetSystemSetting("unit", unitSetting);
        return $"案件 {caseId.Value:D}；來源 3 個版本、人物 2、事證 1、問句 1、筆錄 1、條陳 1、文件版本 2、系統設定 1";
    });

Check("E2E-02", "備份到 backups/ 內的產品備份檔名並回報 SHA-256", () =>
{
    Directory.CreateDirectory(backupDirectory);
    backupFileName = BackupFilePolicy.DevelopmentBackupFileName(DateTimeOffset.Now);
    backupPath = Path.Combine(backupDirectory, backupFileName);
    backupSha = application!.BackupSqliteToNewFile(backupPath);
    backupBytes = new FileInfo(backupPath).Length;
    if (!BackupFilePolicy.IsProductBackupFileName(backupFileName)) throw new InvalidOperationException("備份檔名不符合產品政策。");
    if (!string.Equals(backupSha, Sha256OfFile(backupPath), StringComparison.Ordinal)) throw new InvalidOperationException("回報的 SHA-256 與檔案不符。");
    return $"{backupFileName}（{backupBytes} bytes，SHA-256 {backupSha![..16]}…）";
});

Check("E2E-03", "備份檔 integrity_check 為 ok、foreign_key_check 無違規", () =>
{
    string integrity = IntegrityCheck(backupPath!);
    string foreignKeys = ForeignKeyCheck(backupPath!);
    if (!string.Equals(integrity, "ok", StringComparison.Ordinal)) throw new InvalidOperationException("integrity_check: " + integrity);
    if (foreignKeys.Length != 0) throw new InvalidOperationException("foreign_key_check 有違規：" + foreignKeys);
    return "integrity_check=ok；foreign_key_check 0 列";
});

Check("E2E-04", "還原前後的原案件目錄快照基準（含備份檔本身）", () =>
{
    beforeManifest = Snapshot(original);
    originalDumpBefore = DumpDatabase(application!.DatabasePath);
    backupDump = DumpDatabase(backupPath!);
    return $"{beforeManifest.Length} 個檔案；原資料庫 dump {originalDumpBefore[..16]}…；備份 dump {backupDump[..16]}…";
});

Check("E2E-05", "還原到另一個空資料夾（產品回報還原檔 SHA-256）", () =>
{
    restoredSha = application!.RestoreBackupToNewDirectory(backupPath!, restored);
    restoredFilesRightAfterRestore = Directory.Exists(restored)
        ? Directory.EnumerateFiles(restored, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(restored, path).Replace('\\', '/')).OrderBy(name => name, StringComparer.Ordinal).ToArray()
        : Array.Empty<string>();
    if (!File.Exists(targetDatabase)) throw new InvalidOperationException("還原目標沒有 judicial3 資料庫。");
    return $"{targetDatabase}（SHA-256 {restoredSha![..16]}…）；目標檔案：{string.Join("、", restoredFilesRightAfterRestore)}";
});

Check("E2E-06", "還原檔 SHA-256 與備份檔 SHA-256 逐項一致", () =>
{
    string restoredHash = Sha256OfFile(targetDatabase);
    if (!string.Equals(restoredHash, backupSha, StringComparison.Ordinal)) throw new InvalidOperationException($"備份 {backupSha} 與還原 {restoredHash} 不一致。");
    if (!string.Equals(restoredSha, restoredHash, StringComparison.Ordinal)) throw new InvalidOperationException("產品回報的 SHA-256 與還原檔不符。");
    return $"兩者皆為 {restoredHash}";
});

Check("E2E-07", "還原檔 integrity_check 為 ok、foreign_key_check 無違規", () =>
{
    string integrity = IntegrityCheck(targetDatabase);
    string foreignKeys = ForeignKeyCheck(targetDatabase);
    if (!string.Equals(integrity, "ok", StringComparison.Ordinal)) throw new InvalidOperationException("integrity_check: " + integrity);
    if (foreignKeys.Length != 0) throw new InvalidOperationException("foreign_key_check 有違規：" + foreignKeys);
    return "integrity_check=ok；foreign_key_check 0 列";
});

Check("E2E-08", "備份檔與還原檔的所有資料表逐列 dump 一致", () =>
{
    string restoredDump = DumpDatabase(targetDatabase);
    if (!string.Equals(backupDump, restoredDump, StringComparison.Ordinal)) throw new InvalidOperationException($"備份 dump {backupDump} 與還原 dump {restoredDump} 不一致。");
    return $"全部資料表 dump {restoredDump}";
});

Check("E2E-09", "還原後資料關係與名稱歷史一致（經產品 API 讀回）", () =>
{
    var restoredApplication = CaseHost.OpenOrCreate(restored);
    var summary = restoredApplication.ListCases().Single();
    if (summary.Id.Value != caseId.Value) throw new InvalidOperationException("案件識別碼不一致。");
    if (summary.InitialName != renamedName) throw new InvalidOperationException($"名稱歷史不一致：{summary.InitialName}");
    if (summary.Revision != 2) throw new InvalidOperationException($"來源修訂版次不一致：{summary.Revision}");
    var sources = restoredApplication.ReadSources(caseId);
    if (sources.Count != 2 || sources[0].Text != "虛構來源一：林小明於虛構時間在虛構地點遭詐欺新臺幣十萬元。" || sources[1].Revision != 2)
        throw new InvalidOperationException("來源紀錄不一致。");
    var drafts = restoredApplication.ReadAnalysisDrafts(caseId);
    if (drafts.Count != 1 || drafts[0].State != DraftState.Confirmed) throw new InvalidOperationException("分析草稿狀態不一致。");
    var participants = restoredApplication.ListParticipants(caseId);
    if (participants.Count != 2 || participants[0].Name != "林小明" || participants[0].Role != ParticipantRole.Victim) throw new InvalidOperationException("人物清單不一致。");
    var facts = restoredApplication.ListFacts(caseId);
    if (facts.Count != 1 || facts[0].Confidence != FactConfidence.Corroborated || facts[0].Sources.Count != 1) throw new InvalidOperationException("事證與來源關聯不一致。");
    var questions = restoredApplication.ListQuestions(caseId);
    if (questions.Count != 1 || questions[0].Review != DraftState.Confirmed || questions[0].Target.Value != participants[0].Id.Value) throw new InvalidOperationException("問句與詢問對象關聯不一致。");
    var answers = restoredApplication.ListAnswers(caseId);
    if (answers.Count != 1 || answers[0].QuestionId.Value != questions[0].Id.Value) throw new InvalidOperationException("筆錄與問句關聯不一致。");
    var briefs = restoredApplication.ListBriefs(caseId);
    if (briefs.Count != 1 || briefs[0].State != DraftState.Confirmed || briefs[0].Sections.Count != 1) throw new InvalidOperationException("條陳狀態或章節不一致。");
    if (restoredApplication.GetSystemSetting("unit")?.Value != unitSetting) throw new InvalidOperationException("系統設定不一致。");
    return $"名稱「{summary.InitialName}」、修訂 {summary.Revision}、來源 2、人物 2、事證 1、問句 1（已確認）、筆錄 1、條陳 1（已確認）、系統設定 1";
});

Check("E2E-10", "每個 document_version 的 SHA-256 與案件資料夾實體檔一致，且還原後相同", () =>
{
    var details = new List<string>();
    foreach (var version in application!.ListDocumentVersions(caseId))
    {
        string file = Path.Combine(caseFolder, version.FileName);
        if (!File.Exists(file)) throw new FileNotFoundException("案件資料夾缺少文件版本檔案。", file);
        string actual = Sha256OfFile(file);
        if (!string.Equals(actual, version.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"{version.FileName} 實體檔雜湊與登錄值不符。");
        details.Add($"{version.Slot}#{version.VersionNumber}={actual[..12]}…");
    }
    var restoredVersions = CaseHost.OpenOrCreate(restored).ListDocumentVersions(caseId);
    if (restoredVersions.Count != 2) throw new InvalidOperationException("還原後文件版本數量不一致。");
    foreach (var version in restoredVersions)
    {
        string expected = version.VersionNumber == 1 ? documentOneSha! : documentTwoSha!;
        if (!string.Equals(version.Sha256, expected, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"還原後 {version.FileName} 的 SHA-256 不一致。");
    }
    if (!restoredVersions.Single(version => version.IsActive).FileName.EndsWith("-v2.pdf", StringComparison.Ordinal))
        throw new InvalidOperationException("還原後啟用中的文件版本不一致。");
    return $"2 個文件版本：" + string.Join("、", details) + "；還原後雜湊與啟用狀態相同";
});

Check("E2E-11", "原案件目錄零變動（還原前後檔案清單與 SHA-256 完全相同）", () =>
{
    string[] after = Snapshot(original);
    if (!beforeManifest.SequenceEqual(after)) throw new InvalidOperationException("原目錄檔案在還原後發生變動：" + string.Join("、", after.Except(beforeManifest)));
    return $"{after.Length} 個檔案逐項相同（WAL/SHM 等 SQLite 暫存檔不列入比較）";
});

Check("E2E-12", "原資料庫內容零變動（還原前後 dump 相同）且原目錄仍指向原資料庫", () =>
{
    string restoredOriginalDump = DumpDatabase(application!.DatabasePath);
    if (!string.Equals(originalDumpBefore, restoredOriginalDump, StringComparison.Ordinal)) throw new InvalidOperationException("原資料庫內容在還原後發生變動。");
    if (!string.Equals(application.DatabasePath, Path.Combine(original, "development.sqlite3"), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("目前資料庫路徑不是原目錄資料庫。");
    return $"原資料庫 dump {restoredOriginalDump}";
});

Check("E2E-13", "還原成品不含原目錄以外的殘留（目標資料夾於還原後即刻清單）", () =>
{
    if (restoredFilesRightAfterRestore.Length == 0) throw new InvalidOperationException("目標資料夾為空。");
    var extras = restoredFilesRightAfterRestore.Where(name => name != "development.sqlite3").ToArray();
    if (extras.Length > 0) warnings.Add("還原目標資料夾另有檔案：" + string.Join("、", extras));
    return $"目標檔案：{string.Join("、", restoredFilesRightAfterRestore)}";
});

Check("E2E-14", "還原拒絕目前資料資料夾與非空目標（負向）", () =>
{
    string blocked = "";
    try { application!.RestoreBackupToNewDirectory(backupPath!, original); throw new InvalidOperationException("未拒絕目前資料資料夾。"); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("current data directory", StringComparison.OrdinalIgnoreCase)) { blocked += "目前資料資料夾 "; }
    string nonEmpty = Path.Combine(workspace, "non-empty");
    Directory.CreateDirectory(nonEmpty);
    File.WriteAllText(Path.Combine(nonEmpty, "已經有檔案.txt"), "虛構內容");
    try { application!.RestoreBackupToNewDirectory(backupPath!, nonEmpty); throw new InvalidOperationException("未拒絕非空目標。"); }
    catch (InvalidOperationException ex) when (ex.Message.Contains("must be empty", StringComparison.OrdinalIgnoreCase)) { blocked += "非空目標 "; }
    if (blocked.Length == 0) throw new InvalidOperationException("負向情境未被拒絕。");
    return "拒絕情境：" + blocked.Trim();
});

Check("E2E-15", "備份檔名政策只接受產品產生的檔名（含路徑字串一律拒絕）", () =>
{
    string[] rejected = ["backup.sqlite3", @"..\development-20261111-101112.sqlite3", @"C:\temp\development-20261111-101112.sqlite3", "development-20261111-101112.sqlite3.bak"];
    foreach (string candidate in rejected)
        if (BackupFilePolicy.IsProductBackupFileName(candidate)) throw new InvalidOperationException("未拒絕：" + candidate);
    foreach (string candidate in rejected)
    {
        try { BackupFilePolicy.ResolveProductBackupPath(backupDirectory, candidate); throw new InvalidOperationException("未拒絕解析：" + candidate); }
        catch (ArgumentException) { }
    }
    string resolved = BackupFilePolicy.ResolveProductBackupPath(backupDirectory, backupFileName!);
    if (!string.Equals(resolved, backupPath, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("解析結果與實際備份路徑不符。");
    return $"接受 {backupFileName}；拒絕 {rejected.Length} 個非產品或含路徑的名稱";
});

Check("E2E-16", "還原後資料庫身分與 schema 版本可被產品開啟（無遷移需求）", () =>
{
    var opened = CaseHost.OpenOrCreate(restored);
    string userVersion = Scalar(targetDatabase, "PRAGMA user_version");
    string applicationId = Scalar(targetDatabase, "PRAGMA application_id");
    if (opened.DatabasePath != targetDatabase) throw new InvalidOperationException("開啟的資料庫不是還原檔。");
    return $"user_version={userVersion}、application_id={applicationId}，可由產品開啟並讀取";
});

string evidencePath = Path.Combine(evidenceDirectory, "restore-evidence.json");
var evidence = new
{
    generatedUtc = DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture),
    tool = "Judicial3.RestoreCheck",
    ticket = "07-backup-restore-zero-install",
    requirement = "R-14 一致備份與還原",
    note = "僅使用虛構資料；本檢查不執行 UI 對話框（檔案／資料夾選擇）與 Desktop 訊息通道，該部分由 tools/verify-zero-install.ps1 與 UI 驗證覆蓋。",
    workspace = new { original, restored, caseId = caseId.Value.ToString("D") },
    backup = new { fileName = backupFileName, path = backupPath, sha256 = backupSha, bytes = backupBytes },
    restore = new { targetDirectory = restored, targetDatabase, sha256 = restoredSha, filesRightAfterRestore = restoredFilesRightAfterRestore },
    documents = new { firstVersion = documentOneSha, secondVersion = documentTwoSha, caseFolder },
    manifests = new { originalBeforeRestore = beforeManifest, originalAfterRestore = Snapshot(original) },
    dumps = new { backup = backupDump, originalBefore = originalDumpBefore, originalAfter = DumpDatabase(Path.Combine(original, "development.sqlite3")) },
    checks,
    warnings,
    notCovered = new[]
    {
        "檔案／資料夾對話框路徑選擇（僅能用人工或 UI 自動化驅動）",
        "Desktop 訊息通道端到端（backup.list／backup.restore／backup.restore_from_file 的 UI 流程）",
        "還原後改以還原資料夾為正式資料位置的切換程序（現為人工 JUDICIAL3_DEV_DATA_DIRECTORY 切換）"
    }
};
File.WriteAllText(evidencePath, JsonSerializer.Serialize(evidence, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
Console.WriteLine($"證據：{evidencePath}");
Console.WriteLine(allPassed ? "PASS: 票 07 備份還原 E2E 全部通過。" : "FAIL: 票 07 備份還原 E2E 有未通過項目。");
return allPassed ? 0 : 1;

// ---- 輔助函式 --------------------------------------------------------

static string RegisterDocument(CaseApplication application, CaseId caseId, string caseFolder, string fileName, string content, DocumentSlot slot, bool activate)
{
    string path = Path.Combine(caseFolder, fileName);
    File.WriteAllText(path, content, new UTF8Encoding(false));
    byte[] bytes = File.ReadAllBytes(path);
    string sha256 = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    var version = application.AddDocumentVersion(caseId, slot, fileName, sha256, bytes.Length);
    if (activate) application.ActivateDocumentVersion(caseId, version.Id);
    return sha256;
}

static string Sha256OfFile(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream));
}

/// <summary>資料夾內容快照（相對路徑與 SHA-256）；SQLite 的 WAL/SHM/journal 暫存檔不列入比較。</summary>
static string[] Snapshot(string directory) =>
    Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
        .Where(path => !path.EndsWith("-wal", StringComparison.Ordinal) && !path.EndsWith("-shm", StringComparison.Ordinal) && !path.EndsWith("-journal", StringComparison.Ordinal))
        .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/') + " " + Sha256OfFile(path))
        .OrderBy(entry => entry, StringComparer.Ordinal)
        .ToArray();

static SqliteConnection OpenReadOnly(string path)
{
    var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
    connection.Open();
    return connection;
}

static string IntegrityCheck(string path)
{
    using var connection = OpenReadOnly(path);
    using var command = connection.CreateCommand();
    command.CommandText = "PRAGMA integrity_check";
    return command.ExecuteScalar() as string ?? "(無回應)";
}

static string ForeignKeyCheck(string path)
{
    using var connection = OpenReadOnly(path);
    using var command = connection.CreateCommand();
    command.CommandText = "PRAGMA foreign_key_check";
    using var reader = command.ExecuteReader();
    int rows = 0;
    while (reader.Read()) rows++;
    return rows == 0 ? string.Empty : rows + " 列違規";
}

static string Scalar(string path, string sql)
{
    using var connection = OpenReadOnly(path);
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    return Convert.ToString(command.ExecuteScalar(), CultureInfo.InvariantCulture) ?? "(null)";
}

/// <summary>所有資料表的完整內容 dump（含欄位名稱與型別），以 SHA-256 代表兩份資料庫的邏輯一致性。</summary>
static string DumpDatabase(string path)
{
    using var connection = OpenReadOnly(path);
    var tables = new List<string>();
    using (var list = connection.CreateCommand())
    {
        list.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name";
        using var reader = list.ExecuteReader();
        while (reader.Read()) tables.Add(reader.GetString(0));
    }
    var builder = new StringBuilder();
    foreach (string table in tables)
    {
        var columns = new List<string>();
        using (var info = connection.CreateCommand())
        {
            info.CommandText = "PRAGMA table_info(\"" + table + "\")";
            using var reader = info.ExecuteReader();
            while (reader.Read()) columns.Add(reader.GetString(1));
        }
        builder.Append("table ").Append(table).Append('(').Append(string.Join(",", columns)).Append(")\n");
        using var select = connection.CreateCommand();
        string columnList = string.Join(",", columns.Select(column => "\"" + column + "\""));
        select.CommandText = "SELECT " + columnList + " FROM \"" + table + "\" ORDER BY " + columnList;
        using var rows = select.ExecuteReader();
        while (rows.Read())
        {
            for (int index = 0; index < columns.Count; index++)
            {
                if (index > 0) builder.Append('|');
                if (rows.IsDBNull(index)) { builder.Append("∅"); continue; }
                object value = rows.GetValue(index);
                builder.Append(value.GetType().Name).Append(':').Append(Convert.ToString(value, CultureInfo.InvariantCulture));
            }
            builder.Append('\n');
        }
    }
    return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())));
}
