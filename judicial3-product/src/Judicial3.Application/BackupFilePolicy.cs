using System.Globalization;
using System.Text.RegularExpressions;

namespace Judicial3.Application;

/// <summary>
/// 備份檔名與路徑政策（票 07 定案）。產品只認自己產生的備份檔名，且一律解析到案件資料資料夾內的
/// <c>backups</c> 子目錄：訊息通道不得提供任意檔案路徑（v8 §3.4）。使用者若要還原外部帶來的備份檔，
/// 必須在桌面程式以檔案對話框親自挑選；還原目標資料夾同樣只由對話框選擇。
/// </summary>
public static partial class BackupFilePolicy
{
    /// <summary>備份資料夾名稱（相對於案件資料資料夾）。</summary>
    public const string BackupDirectoryName = "backups";

    [GeneratedRegex(@"^development-\d{8}-\d{6}\.sqlite3$", RegexOptions.CultureInvariant)]
    private static partial Regex DevelopmentBackupPattern();

    [GeneratedRegex(@"^case-archive-[0-9a-f]{8}-\d{8}-\d{6}\.sqlite3$", RegexOptions.CultureInvariant)]
    private static partial Regex CaseArchiveBackupPattern();

    /// <summary>「建立資料備份」指令產生的備份檔名（不含路徑）。</summary>
    public static string DevelopmentBackupFileName(DateTimeOffset now) =>
        "development-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".sqlite3";

    /// <summary>封存案件時產生的整案資料庫備份檔名（不含路徑）。</summary>
    public static string CaseArchiveBackupFileName(Guid caseId, DateTimeOffset now) =>
        "case-archive-" + caseId.ToString("N")[..8] + "-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".sqlite3";

    /// <summary>是否為產品自己產生的備份檔名；含目錄分隔或磁碟代號的名稱一律不是。</summary>
    public static bool IsProductBackupFileName(string? fileName) =>
        !string.IsNullOrWhiteSpace(fileName) &&
        (DevelopmentBackupPattern().IsMatch(fileName) || CaseArchiveBackupPattern().IsMatch(fileName));

    /// <summary>
    /// 把產品備份檔名解析成備份資料夾內的絕對路徑；非產品檔名、或解析後不在該資料夾內，一律拒絕。
    /// </summary>
    public static string ResolveProductBackupPath(string backupsDirectory, string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupsDirectory);
        if (!IsProductBackupFileName(fileName))
            throw new ArgumentException("只接受本程式產生的備份檔名。", nameof(fileName));
        string directory = Path.GetFullPath(backupsDirectory);
        string path = Path.GetFullPath(Path.Combine(directory, fileName));
        if (!string.Equals(Path.GetDirectoryName(path), directory, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("備份檔必須位於備份資料夾內。", nameof(fileName));
        if (!File.Exists(path))
            throw new FileNotFoundException("找不到備份檔。", path);
        return path;
    }
}
