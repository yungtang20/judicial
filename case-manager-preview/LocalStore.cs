using System.Text.Json;

namespace CaseManagerPreview;

public static class LocalStore
{
    public static readonly string DirectoryPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Judicial3-Preview");
    private static readonly string FilePath = Path.Combine(DirectoryPath, "cases.json");
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public static List<CaseRecord> Load()
    {
        if (!File.Exists(FilePath)) return new();
        return JsonSerializer.Deserialize<List<CaseRecord>>(File.ReadAllText(FilePath), Options) ?? new();
    }

    public static void Save(List<CaseRecord> cases)
    {
        Directory.CreateDirectory(DirectoryPath);
        string temp = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(cases, Options));
            File.Move(temp, FilePath, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
