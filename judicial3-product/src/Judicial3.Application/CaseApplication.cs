using System.Globalization;
using System.Security.Cryptography;
using Judicial3.Domain;

namespace Judicial3.Application;

public sealed record CaseSummary(CaseId Id, string InitialName, long Revision);

public interface ICaseStore
{
    void CreateCase(CaseId id, string initialName);
    IReadOnlyList<CaseSummary> ListCases();
    void RenameCase(CaseId id, string newName);
    IReadOnlyList<(string Name, DateTimeOffset RecordedAt)> ReadCaseNameHistory(CaseId id);
    SourceRecord AppendSource(CaseId id, long expectedRevision, string content, DateTimeOffset recordedAt);
    IReadOnlyList<SourceRecord> ReadSources(CaseId id);
    AnalysisDraft AddAnalysisDraft(CaseId id, string content, long sourceRevision);
    void ReviewAnalysis(CaseId id, Guid draftId, bool approve);
    IReadOnlyList<AnalysisDraft> ReadAnalysisDrafts(CaseId id);
    string VerifySourceQuote(CaseId id, SourceId sourceId, long revision, int start, int length);
    Participant AddParticipant(CaseId id, string name, ParticipantRole role, IReadOnlyList<string> aliases);
    IReadOnlyList<Participant> ListParticipants(CaseId id);
    FactRecord AddFact(CaseId id, string text, FactConfidence confidence, IReadOnlyList<SourceReference> sources);
    IReadOnlyList<FactRecord> ListFacts(CaseId id);
    QuestionRecord AddQuestion(CaseId id, ParticipantId target, string text, string purpose, IReadOnlyList<SourceReference> sources);
    void ReviewQuestion(CaseId id, QuestionId questionId, bool approve);
    IReadOnlyList<QuestionRecord> ListQuestions(CaseId id);
    AnswerRecord RecordAnswer(CaseId id, QuestionId questionId, string text, DateTimeOffset recordedAt);
    IReadOnlyList<AnswerRecord> ListAnswers(CaseId id);
    Brief AddBrief(CaseId id, DocumentSlot slot, long sourceRevision, IReadOnlyList<BriefSection> sections);
    void ReviewBrief(CaseId id, BriefId briefId, DraftState state);
    IReadOnlyList<Brief> ListBriefs(CaseId id);
    DocumentVersion AddDocumentVersion(CaseId id, DocumentSlot slot, string fileName, string sha256, long bytes);
    void ActivateDocumentVersion(CaseId id, DocumentVersionId versionId);
    IReadOnlyList<DocumentVersion> ListDocumentVersions(CaseId id);
    string BackupSqliteToNewFile(string destinationPath);
    IReadOnlyList<SystemSetting> ListSystemSettings();
    SystemSetting GetSystemSetting(string key);
    void SetSystemSetting(string key, string value);
}

/// <summary>
/// 應用層開啟案件資料庫的契約；由儲存基礎設施實作，讓呼叫端不必認識具體儲存型別。
/// </summary>
public interface ICaseStoreFactory
{
    ICaseStore CreateNew(string databasePath);
    ICaseStore OpenExisting(string databasePath);
}

public sealed class CaseApplication(ICaseStore store, ICaseStoreFactory factory, string databasePath)
{
    private const string DatabaseFileName = "development.sqlite3";

    /// <summary>
    /// 開啟 <paramref name="dataDirectory"/> 內的案件資料庫，不存在時建立。儲存初始化一律由此進入。
    /// </summary>
    public static CaseApplication OpenOrCreate(ICaseStoreFactory factory, string dataDirectory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        Directory.CreateDirectory(dataDirectory);
        string path = DatabasePathFor(dataDirectory);
        ICaseStore store = File.Exists(path) ? factory.OpenExisting(path) : factory.CreateNew(path);
        return new CaseApplication(store, factory, path);
    }

    /// <summary>資料夾內的案件資料庫路徑；檔名由應用層決定，呼叫端不自組檔名。</summary>
    public static string DatabasePathFor(string dataDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dataDirectory);
        return Path.Combine(dataDirectory, DatabaseFileName);
    }

    public string DatabasePath { get; } = databasePath;

    /// <summary>目前資料資料夾（資料庫檔所在目錄）。</summary>
    public string DataDirectory { get; } = Path.GetDirectoryName(databasePath) ?? databasePath;

    /// <summary>將目前資料庫備份到新檔案，回傳該檔案的 SHA-256（大寫十六進位）。</summary>
    public string BackupSqliteToNewFile(string destinationPath) => store.BackupSqliteToNewFile(destinationPath);

    /// <summary>
    /// 驗證既有資料庫檔可開啟（身分、schema 版本與遷移鏈），但不採用它；還原結果只進新目錄，
    /// 切換仍由人工確認。
    /// </summary>
    public void VerifyExistingDatabase(string databasePath) => factory.OpenExisting(databasePath);

    /// <summary>
    /// 把備份檔複製到另一個資料夾還原：目標不得是目前資料資料夾、必須是空的；複製後驗證資料庫身分與
    /// schema 版本，回傳還原檔案的 SHA-256（大寫十六進位）。原資料庫與原目錄在此過程中不被寫入。
    /// </summary>
    public string RestoreBackupToNewDirectory(string backupPath, string targetDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetDirectory);
        string backup = Path.GetFullPath(backupPath);
        string target = Path.GetFullPath(targetDirectory);
        if (!File.Exists(backup)) throw new FileNotFoundException("找不到備份檔。", backup);
        if (string.Equals(target, DataDirectory, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("還原目標不可為目前資料資料夾；請指定另一個空資料夾。");
        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
            throw new InvalidOperationException("還原目標資料夾必須為空。");
        Directory.CreateDirectory(target);
        string restoredDatabase = DatabasePathFor(target);
        File.Copy(backup, restoredDatabase, overwrite: true);
        try
        {
            VerifyExistingDatabase(restoredDatabase);
        }
        catch
        {
            // 驗證失敗不在目標留下半成品；原備份檔與原資料庫皆不受影響。
            File.Delete(restoredDatabase);
            throw;
        }
        return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(restoredDatabase)));
    }

    /// <summary>建立案件；未指定 <paramref name="name"/> 時以 <paramref name="now"/> 的時間戳命名。</summary>
    public CaseSummary CreateCase(DateTimeOffset now, string? name = null)
    {
        var id = CaseId.New();
        string initialName = name ?? now.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        store.CreateCase(id, initialName);
        return new CaseSummary(id, initialName, 0);
    }

    public IReadOnlyList<CaseSummary> ListCases() => store.ListCases();
    public void RenameCase(CaseId id, string newName) => store.RenameCase(id, newName);

    public IReadOnlyList<(string Name, DateTimeOffset RecordedAt)> ReadCaseNameHistory(CaseId id) => store.ReadCaseNameHistory(id);
    public IReadOnlyList<SourceRecord> ReadSources(CaseId id) => store.ReadSources(id);
    public SourceRecord AppendSource(CaseId id, long expectedRevision, string content, DateTimeOffset now) =>
        store.AppendSource(id, expectedRevision, content, now);
    public IReadOnlyList<AnalysisDraft> ReadAnalysisDrafts(CaseId id) => store.ReadAnalysisDrafts(id);
    public AnalysisDraft AddAnalysisDraft(CaseId id, string content, long sourceRevision) =>
        store.AddAnalysisDraft(id, content, sourceRevision);
    public void ReviewAnalysis(CaseId id, Guid draftId, bool approve) => store.ReviewAnalysis(id, draftId, approve);

    public string VerifySourceQuote(CaseId id, SourceId sourceId, long revision, int start, int length) =>
        store.VerifySourceQuote(id, sourceId, revision, start, length);
    public Participant AddParticipant(CaseId id, string name, ParticipantRole role, IReadOnlyList<string> aliases) =>
        store.AddParticipant(id, name, role, aliases);
    public IReadOnlyList<Participant> ListParticipants(CaseId id) => store.ListParticipants(id);
    public FactRecord AddFact(CaseId id, string text, FactConfidence confidence, IReadOnlyList<SourceReference> sources) =>
        store.AddFact(id, text, confidence, sources);
    public IReadOnlyList<FactRecord> ListFacts(CaseId id) => store.ListFacts(id);
    public QuestionRecord AddQuestion(CaseId id, ParticipantId target, string text, string purpose, IReadOnlyList<SourceReference> sources) =>
        store.AddQuestion(id, target, text, purpose, sources);
    public void ReviewQuestion(CaseId id, QuestionId questionId, bool approve) => store.ReviewQuestion(id, questionId, approve);
    public IReadOnlyList<QuestionRecord> ListQuestions(CaseId id) => store.ListQuestions(id);
    public AnswerRecord RecordAnswer(CaseId id, QuestionId questionId, string text, DateTimeOffset recordedAt) =>
        store.RecordAnswer(id, questionId, text, recordedAt);
    public IReadOnlyList<AnswerRecord> ListAnswers(CaseId id) => store.ListAnswers(id);
    public Brief AddBrief(CaseId id, DocumentSlot slot, long sourceRevision, IReadOnlyList<BriefSection> sections) =>
        store.AddBrief(id, slot, sourceRevision, sections);
    public void ReviewBrief(CaseId id, BriefId briefId, DraftState state) => store.ReviewBrief(id, briefId, state);
    public IReadOnlyList<Brief> ListBriefs(CaseId id) => store.ListBriefs(id);
    public DocumentVersion AddDocumentVersion(CaseId id, DocumentSlot slot, string fileName, string sha256, long bytes) =>
        store.AddDocumentVersion(id, slot, fileName, sha256, bytes);
    public void ActivateDocumentVersion(CaseId id, DocumentVersionId versionId) => store.ActivateDocumentVersion(id, versionId);
    public IReadOnlyList<DocumentVersion> ListDocumentVersions(CaseId id) => store.ListDocumentVersions(id);
    public IReadOnlyList<SystemSetting> ListSystemSettings() => store.ListSystemSettings();
    public SystemSetting GetSystemSetting(string key) => store.GetSystemSetting(key);
    public void SetSystemSetting(string key, string value) => store.SetSystemSetting(key, value);
}
