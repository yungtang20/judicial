using System.Text.Json;
using System.Text.RegularExpressions;

namespace CaseManagerPreview;

/// <summary>Strict filename-bound, collision-safe case directory service; does not inspect PDFs.</summary>
public static class CaseFolderService
{
    private const string Marker = ".judicial3-case-id";
    private static readonly Regex OfficialFilename = new(
        @"^(?<date>[0-9]{6,8})(?<person>.+?)(?<action>遭|涉嫌)(?<crime>.+?)案(?:-[0-9]+)?（(?<officer>[^（）]+)）\.pdf$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string GetActiveRoot()
    {
        string config = Path.Combine(LocalStore.DirectoryPath, "settings.json");
        if (File.Exists(config))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(config));
            if (doc.RootElement.TryGetProperty("caseRoot", out var root) && root.ValueKind == JsonValueKind.String)
            {
                string? value = root.GetString();
                if (!string.IsNullOrWhiteSpace(value)) return Path.GetFullPath(value);
            }
        }
        return Path.Combine(LocalStore.DirectoryPath, "case-folders");
    }

    public static void SetActiveRoot(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("必須指定資料夾。");
        string root = Path.GetFullPath(path);
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(LocalStore.DirectoryPath);
        string config = Path.Combine(LocalStore.DirectoryPath, "settings.json");
        string temp = config + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(new { caseRoot = root }));
            File.Move(temp, config, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    public static string EnsureTemporaryFolder(CaseRecord c)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可變更資料夾。");
        if (c.Id == Guid.Empty) throw new InvalidOperationException("Case ID 不可空白。");
        if (!string.IsNullOrWhiteSpace(c.CaseFolder))
        {
            VerifyCaseDirectory(c.CaseFolder, c.Id);
            return c.CaseFolder;
        }
        string root = GetActiveRoot();
        Directory.CreateDirectory(root);
        string folder = Path.Combine(root, c.Id.ToString("D"));
        if (Directory.Exists(folder))
            VerifyCaseDirectory(folder, c.Id);
        else
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, Marker), c.Id.ToString("D"));
        }
        c.CaseFolder = folder;
        return folder;
    }

    public static void RelinkFolder(CaseRecord c, string existingFolder)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可變更資料夾。");
        VerifyCaseDirectory(existingFolder, c.Id);
        c.CaseFolder = Path.GetFullPath(existingFolder);
    }

    public static void VerifyCaseDirectory(string folder, Guid id)
    {
        if (!Directory.Exists(folder)) throw new DirectoryNotFoundException("案件資料夾已不存在或無法存取。");
        string file = Path.Combine(folder, Marker);
        if (!File.Exists(file) || !Guid.TryParse(File.ReadAllText(file).Trim(), out Guid found) || found != id)
            throw new InvalidOperationException("資料夾缺少相符的案件 CaseID 標記；拒絕連結，以避免誤併不同案件。");
    }

    public static string ImportOfficialPdf(CaseRecord c, string source, IReadOnlyList<CaseRecord> allCases)
    {
        if (c.IsArchived) throw new InvalidOperationException("封存案件不可匯入。");
        if (!File.Exists(source) || !string.Equals(Path.GetExtension(source), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("必須選取存在的 PDF。");
        string name = Path.GetFileName(source);
        Match m = OfficialFilename.Match(name);
        if (!m.Success) throw new InvalidOperationException("檔名不符合民國日期＋完整姓名＋遭／涉嫌＋罪名＋案＋（員警姓名）格式。");
        string person = m.Groups["person"].Value;
        string action = m.Groups["action"].Value;
        bool found = c.People.Any(p => string.Equals(p.Name.Trim(), person, StringComparison.Ordinal)
            && (action == "遭" ? p.Relationship.Contains("被害人", StringComparison.Ordinal)
                : p.Relationship.Contains("涉嫌人", StringComparison.Ordinal)));
        if (!found) throw new InvalidOperationException("PDF 檔名人物及身分不符本案的被害人或涉嫌人。");
        if (new FileInfo(source).Length == 0) throw new InvalidOperationException("PDF 檔案是空的。");

        string directory = EnsureTemporaryFolder(c);
        if (string.IsNullOrWhiteSpace(c.FirstOfficialPdfName))
        {
            string root = Directory.GetParent(directory)?.FullName ?? throw new InvalidOperationException("案件資料夾根目錄不明。");
            string basename = Path.GetFileNameWithoutExtension(name);
            string candidate = basename;
            string filename = name;
            for (int n = 0; Directory.Exists(Path.Combine(root, candidate)) ||
                 allCases.Any(x => x.Id != c.Id && string.Equals(x.Name, candidate, StringComparison.Ordinal)); n++)
            {
                if (n >= 10000) throw new IOException("案件檔名碰撞超過安全限額。");
                string suffix = "-" + (n + 1);
                candidate = Regex.Replace(basename, @"案(?:-[0-9]+)?（", "案" + suffix + "（", RegexOptions.None, TimeSpan.FromSeconds(1));
                filename = candidate + ".pdf";
            }
            string targetDir = Path.Combine(root, candidate);
            string target = Path.Combine(targetDir, filename);
            if (Path.GetFullPath(source).StartsWith(Path.GetFullPath(directory) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("首份 PDF 請先從案件資料夾外匯入，避免來源與改名目的地互相衝突。");
            Directory.Move(directory, targetDir);
            try { File.Copy(source, target, overwrite: false); }
            catch
            {
                Directory.Move(targetDir, directory);
                throw;
            }
            c.CaseFolder = targetDir;
            c.FirstOfficialPdfName = filename;
            c.Name = candidate;
            return target;
        }
        VerifyCaseDirectory(directory, c.Id);
        string output = Path.Combine(directory, name);
        if (File.Exists(output)) throw new IOException("本案資料夾已有同名 PDF，不允許覆寫。");
        File.Copy(source, output, overwrite: false);
        return output;
    }
}
