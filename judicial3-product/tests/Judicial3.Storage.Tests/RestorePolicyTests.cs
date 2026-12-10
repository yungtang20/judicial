using System.Security.Cryptography;
using System.Text.Json;
using Judicial3.Application;
using Judicial3.Domain;
using Judicial3.Storage;
using Xunit;

namespace Judicial3.Storage.Tests;

/// <summary>
/// 票 07 備份還原政策（R-14）：產品只認自己產生的備份檔名，訊息通道不得傳任意檔案路徑；
/// 還原只寫入另一個空資料夾，原資料庫與原目錄不被修改。全部使用虛構資料。
/// </summary>
public sealed class RestorePolicyTests : IDisposable
{
    private const string BackupFile = "development-20261111-101112.sqlite3";

    private readonly string root = Path.Combine(Path.GetTempPath(), "Judicial3-RestorePolicy-" + Guid.NewGuid().ToString("N"));

    public RestorePolicyTests() => Directory.CreateDirectory(root);

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch { }
    }

    private sealed class Factory : ICaseStoreFactory
    {
        public ICaseStore CreateNew(string databasePath) => SourceStore.CreateNew(databasePath);
        public ICaseStore OpenExisting(string databasePath) => SourceStore.OpenExisting(databasePath);
    }

    [Theory]
    [InlineData("development-20261111-101112.sqlite3", true)]
    [InlineData("case-archive-0a1b2c3d-20261111-101112.sqlite3", true)]
    [InlineData("backup.sqlite3", false)]
    [InlineData("development-20261111-101112.sqlite3.bak", false)]
    [InlineData("development-2026-11-11-101112.sqlite3", false)]
    [InlineData("case-archive-0A1B2C3D-20261111-101112.sqlite3", false)]
    [InlineData(@"..\development-20261111-101112.sqlite3", false)]
    [InlineData(@"C:\temp\development-20261111-101112.sqlite3", false)]
    [InlineData("/tmp/development-20261111-101112.sqlite3", false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData(null, false)]
    public void OnlyProductGeneratedBackupFileNamesAreAccepted(string? fileName, bool expected) =>
        Assert.Equal(expected, BackupFilePolicy.IsProductBackupFileName(fileName));

    [Fact]
    public void GeneratedFileNamesAlwaysMatchThePolicy()
    {
        var now = DateTimeOffset.Parse("2026-11-11T10:11:12+08:00", System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal("development-20261111-101112.sqlite3", BackupFilePolicy.DevelopmentBackupFileName(now));
        Assert.True(BackupFilePolicy.IsProductBackupFileName(BackupFilePolicy.DevelopmentBackupFileName(now)));
        string archive = BackupFilePolicy.CaseArchiveBackupFileName(Guid.Parse("0a1b2c3d-0000-0000-0000-000000000000"), now);
        Assert.Equal("case-archive-0a1b2c3d-20261111-101112.sqlite3", archive);
        Assert.True(BackupFilePolicy.IsProductBackupFileName(archive));
    }

    [Fact]
    public void ResolutionRejectsNamesThatAreNotProductBackups()
    {
        string directory = Path.Combine(root, BackupFilePolicy.BackupDirectoryName);
        Directory.CreateDirectory(directory);
        Assert.Throws<ArgumentException>(() => BackupFilePolicy.ResolveProductBackupPath(directory, @"..\development-20261111-101112.sqlite3"));
        Assert.Throws<ArgumentException>(() => BackupFilePolicy.ResolveProductBackupPath(directory, "other.sqlite3"));
        Assert.Throws<FileNotFoundException>(() => BackupFilePolicy.ResolveProductBackupPath(directory, BackupFile));
    }

    [Fact]
    public void EscapeSequencesInTheMessageAreRejectedAsUnsafeValues()
    {
        string message = Envelope("backup.restore", ("backupFile", JsonSerializer.Serialize(@"..\development-20261111-101112.sqlite3")));
        Assert.Equal(WebMessageRejection.UnsafeFieldValue, Inspect(message));
        string absolute = Envelope("backup.restore", ("backupFile", JsonSerializer.Serialize(@"C:\temp\development-20261111-101112.sqlite3")));
        Assert.Equal(WebMessageRejection.UnsafeFieldValue, Inspect(absolute));
    }

    [Fact]
    public void RawBackupAndTargetPathsAreNoLongerPartOfTheContract()
    {
        // 票 08 觀察 3：舊契約以任意絕對路徑還原；新契約只接受產品備份檔名。
        string message = Envelope(
            "backup.restore",
            ("backupPath", JsonSerializer.Serialize(@"C:\temp\development-20261111-101112.sqlite3")),
            ("targetDirectory", JsonSerializer.Serialize(@"C:\temp\restored")));
        Assert.Equal(WebMessageRejection.UnexpectedFields, Inspect(message));

        string fileDialogCommand = Envelope("backup.restore_from_file", ("backupPath", JsonSerializer.Serialize(@"C:\temp\x.sqlite3")));
        Assert.Equal(WebMessageRejection.UnexpectedFields, Inspect(fileDialogCommand));

        string productName = Envelope("backup.restore", ("backupFile", JsonSerializer.Serialize(BackupFile)));
        Assert.Equal(WebMessageRejection.None, Inspect(productName));
    }

    [Fact]
    public void RestoreCopiesIntoTheSelectedFolderAndLeavesTheOriginalUntouched()
    {
        string original = Path.Combine(root, "original");
        string target = Path.Combine(root, "restored");
        var application = CaseApplication.OpenOrCreate(new Factory(), original);
        var caseId = application.CreateCase(DateTimeOffset.Parse("2026-11-11T09:00:00+08:00", System.Globalization.CultureInfo.InvariantCulture), "虛構還原案").Id;
        application.AppendSource(caseId, 0, "原始虛構來源", DateTimeOffset.Parse("2026-11-11T09:01:00+08:00", System.Globalization.CultureInfo.InvariantCulture));

        string backupDirectory = Path.Combine(original, BackupFilePolicy.BackupDirectoryName);
        Directory.CreateDirectory(backupDirectory);
        string backupPath = Path.Combine(backupDirectory, BackupFilePolicy.DevelopmentBackupFileName(DateTimeOffset.Now));
        string backupHash = application.BackupSqliteToNewFile(backupPath);

        string[] before = Snapshot(original);
        string restoredHash = application.RestoreBackupToNewDirectory(backupPath, target);

        // 原目錄（含備份檔本身）在位元組層級零變動：還原不得寫入原資料資料夾。
        Assert.Equal(before, Snapshot(original));
        Assert.Equal(backupHash, Sha256Of(backupPath));

        string restoredDatabase = CaseApplication.DatabasePathFor(target);
        Assert.Equal(Sha256Of(backupPath), Sha256Of(restoredDatabase));
        Assert.Equal(restoredHash, Sha256Of(restoredDatabase));

        var restored = CaseApplication.OpenOrCreate(new Factory(), target);
        Assert.Equal("虛構還原案", Assert.Single(restored.ListCases()).InitialName);
        Assert.Equal("原始虛構來源", Assert.Single(restored.ReadSources(caseId)).Text);
    }


    [Fact]
    public void RestoreRefusesTheLiveDataDirectoryAndNonEmptyTargets()
    {
        string original = Path.Combine(root, "original");
        var application = CaseApplication.OpenOrCreate(new Factory(), original);
        string backupDirectory = Path.Combine(original, BackupFilePolicy.BackupDirectoryName);
        Directory.CreateDirectory(backupDirectory);
        string backupPath = Path.Combine(backupDirectory, BackupFilePolicy.DevelopmentBackupFileName(DateTimeOffset.Now));
        application.BackupSqliteToNewFile(backupPath);

        Assert.Throws<InvalidOperationException>(() => application.RestoreBackupToNewDirectory(backupPath, original));

        string used = Path.Combine(root, "used");
        Directory.CreateDirectory(used);
        File.WriteAllText(Path.Combine(used, "development.sqlite3"), "不是 judicial3 資料庫");
        Assert.Throws<InvalidOperationException>(() => application.RestoreBackupToNewDirectory(backupPath, used));

        string empty = Path.Combine(root, "empty");
        Directory.CreateDirectory(empty);
        Assert.Throws<FileNotFoundException>(() => application.RestoreBackupToNewDirectory(backupPath + ".missing", empty));

        // 不是 judicial3 資料庫的檔案一律拒絕，且驗證失敗後目標不留半成品。
        string garbage = Path.Combine(root, "garbage.sqlite3");
        File.WriteAllText(garbage, "不是 judicial3 資料庫");
        string failedTarget = Path.Combine(root, "failed-target");
        Assert.ThrowsAny<Exception>(() => application.RestoreBackupToNewDirectory(garbage, failedTarget));
        Assert.False(File.Exists(CaseApplication.DatabasePathFor(failedTarget)));
        // I-06：驗證失敗不得留暫存檔或 -wal/-shm 殘檔，目標必須完全為空以利重試還原。
        Assert.Empty(Directory.EnumerateFileSystemEntries(failedTarget));
    }

    private static string Envelope(string command, params (string Key, string Json)[] fields)
    {
        var parts = new List<string>
        {
            "\"version\":1",
            "\"requestId\":\"" + Guid.NewGuid().ToString("D") + "\"",
            "\"command\":\"" + command + "\"",
        };
        parts.AddRange(fields.Select(field => "\"" + field.Key + "\":" + field.Json));
        return "{" + string.Join(",", parts) + "}";
    }

    private static WebMessageRejection Inspect(string json)
    {
        var inspection = WebMessageTrustBoundary.Inspect(json, new HashSet<Guid>());
        inspection.Request?.Dispose();
        return inspection.Rejection;
    }

    /// <summary>資料夾內容快照（相對路徑與 SHA-256）；WAL/SHM 等 SQLite 暫存檔不列入比較。</summary>
    private static string[] Snapshot(string directory) =>
        Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith("-wal", StringComparison.Ordinal) && !path.EndsWith("-shm", StringComparison.Ordinal) && !path.EndsWith("-journal", StringComparison.Ordinal))
            .Select(path => Path.GetRelativePath(directory, path).Replace('\\', '/') + " " + Sha256Of(path))
            .OrderBy(entry => entry, StringComparer.Ordinal)
            .ToArray();

    private static string Sha256Of(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
