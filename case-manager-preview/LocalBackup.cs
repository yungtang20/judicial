using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CaseManagerPreview;

/// <summary>
/// Offline, non-destructive verified backup of the local JSON DB and each registered case folder.
/// Never overwrites an existing restore location. Restricted to synthetic test data in this prototype.
/// </summary>
public static class LocalBackup
{
    public sealed record ManifestEntry(string Name, string Sha256, long Size);
    public sealed record BackupManifest(int Version, DateTime CreatedUtc, List<ManifestEntry> Entries);

    public static string CreateVerifiedBackup(IReadOnlyList<CaseRecord> cases, string destinationZip)
    {
        if (File.Exists(destinationZip)) throw new IOException("備份目標已存在，禁止覆寫。");
        string tmp = destinationZip + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string stage = Path.Combine(Path.GetTempPath(), "judicial3-stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stage);
        try
        {
            string db = Path.Combine(stage, "cases.json");
            File.WriteAllText(db, JsonSerializer.Serialize(cases, new JsonSerializerOptions { WriteIndented = true }));
            var entries = new List<ManifestEntry>();
            Add(stage, "cases.json", entries);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (CaseRecord c in cases)
            {
                if (string.IsNullOrWhiteSpace(c.CaseFolder)) continue;
                if (!Directory.Exists(c.CaseFolder)) throw new DirectoryNotFoundException("案件資料夾離線，不得產生不完整備份：" + c.Id);
                string root = Path.GetFullPath(c.CaseFolder).TrimEnd(Path.DirectorySeparatorChar);
                if (!seen.Add(root)) continue;
                foreach (string file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    string relative = Path.GetRelativePath(root, file).Replace('\\','/');
                    // Prefix by stable case ID, and avoid absolute path traversal.
                    string safe = "folders/" + c.Id.ToString("N") + "/" + relative;
                    string dest = Path.Combine(stage, safe.Replace('/', Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(file, dest, overwrite: false);
                    Add(stage, safe, entries);
                }
            }
            var manifest = new BackupManifest(1, DateTime.UtcNow, entries);
            File.WriteAllText(Path.Combine(stage, "manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            ZipFile.CreateFromDirectory(stage, tmp, CompressionLevel.Optimal, includeBaseDirectory: false);
            VerifyBackup(tmp);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destinationZip))!);
            File.Move(tmp, destinationZip, overwrite: false);
            return destinationZip;
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    public static BackupManifest VerifyBackup(string archive)
    {
        using ZipArchive zip = ZipFile.OpenRead(archive);
        ZipArchiveEntry entry = zip.GetEntry("manifest.json") ?? throw new InvalidDataException("備份缺少 manifest.json");
        BackupManifest? manifest;
        using (Stream input = entry.Open()) manifest = JsonSerializer.Deserialize<BackupManifest>(input);
        if (manifest is null || manifest.Version != 1 || manifest.Entries.Count == 0)
            throw new InvalidDataException("備份清單格式無效。");
        foreach (var e in manifest.Entries)
        {
            if (!SafeRelative(e.Name)) throw new InvalidDataException("備份有不安全的檔案路徑。");
            ZipArchiveEntry z = zip.GetEntry(e.Name) ?? throw new InvalidDataException("備份缺少：" + e.Name);
            using Stream input = z.Open();
            string hash = Convert.ToHexString(SHA256.HashData(input));
            if (z.Length != e.Size || !string.Equals(hash, e.Sha256, StringComparison.Ordinal))
                throw new InvalidDataException("備份雜湊或長度驗證失敗：" + e.Name);
        }
        if (manifest.Entries.GroupBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1))
            throw new InvalidDataException("備份清單重複路徑。");
        // Extract only a completely accounted-for ZIP; hidden or injected entries are forbidden.
        var declared = new HashSet<string>(manifest.Entries.Select(x => x.Name), StringComparer.OrdinalIgnoreCase)
            { "manifest.json" };
        var actual = zip.Entries.Where(x => !string.IsNullOrEmpty(x.Name)).ToList();
        if (actual.Any(x => !SafeRelative(x.FullName))
            || actual.GroupBy(x => x.FullName, StringComparer.OrdinalIgnoreCase).Any(g => g.Count() > 1)
            || actual.Count != declared.Count
            || actual.Any(x => !declared.Contains(x.FullName)))
            throw new InvalidDataException("備份含有未列入 SHA-256 清單、重複或不安全的檔案。");
        return manifest;
    }

    public static void RestoreToNewDirectory(string archive, string newDirectory)
    {
        VerifyBackup(archive);
        if (File.Exists(newDirectory) || Directory.Exists(newDirectory))
            throw new IOException("還原目標已存在，禁止覆寫現有案件。");
        string full = Path.GetFullPath(newDirectory);
        using ZipArchive zip = ZipFile.OpenRead(archive);
        Directory.CreateDirectory(full);
        try
        {
            foreach (ZipArchiveEntry e in zip.Entries)
            {
                if (string.IsNullOrEmpty(e.Name)) continue;
                if (!SafeRelative(e.FullName)) throw new InvalidDataException("ZIP 路徑穿越。");
                string dest = Path.GetFullPath(Path.Combine(full, e.FullName.Replace('/', Path.DirectorySeparatorChar)));
                if (!dest.StartsWith(full + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("ZIP 路徑穿越。");
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                e.ExtractToFile(dest, overwrite: false);
            }
            // Rewrite paths inside restored database so copies never point back at original evidence.
            string db = Path.Combine(full, "cases.json");
            var restoredCases = JsonSerializer.Deserialize<List<CaseRecord>>(File.ReadAllText(db)) ?? new();
            foreach (CaseRecord c in restoredCases)
            {
                if (string.IsNullOrWhiteSpace(c.CaseFolder)) continue;
                string restored = Path.Combine(full, "folders", c.Id.ToString("N"));
                if (!Directory.Exists(restored)) throw new InvalidDataException("還原缺少對應案件資料夾。");
                c.CaseFolder = restored;
            }
            File.WriteAllText(db, JsonSerializer.Serialize(restoredCases, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            if (Directory.Exists(full)) Directory.Delete(full, recursive: true);
            throw;
        }
    }

    private static void Add(string stage, string name, List<ManifestEntry> entries)
    {
        string path = Path.Combine(stage, name.Replace('/', Path.DirectorySeparatorChar));
        using FileStream stream = File.OpenRead(path);
        entries.Add(new(name, Convert.ToHexString(SHA256.HashData(stream)), stream.Length));
    }

    private static bool SafeRelative(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || Path.IsPathRooted(name) || name.Contains('\\') || name.StartsWith('/') || name.Contains(':')) return false;
        return name.Split('/').All(x => x != "." && x != ".." && x.Length > 0);
    }
}
