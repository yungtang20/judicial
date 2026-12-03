using System.Text.Json;

namespace Judicial3.Application;

/// <summary>
/// 相片紀錄（case:&lt;id&gt;:photos）的文字契約：欄位為 fileName／time／place／description，
/// fileName 必須是檔名而非路徑，否則拒絕（v8 §8.1 路徑穿越）。
/// </summary>
public static class CasePhotoRecords
{
    public static IReadOnlyList<Dictionary<string, string>> Parse(string? stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return [];
        List<Dictionary<string, string>> entries;
        try
        {
            entries = JsonSerializer.Deserialize<List<Dictionary<string, string>>>(stored) ?? [];
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException("相片紀錄資料無法解析。", exception);
        }
        foreach (var entry in entries)
            if (!WebMessageTrustBoundary.IsPlainFileName(entry.GetValueOrDefault("fileName")))
                throw new InvalidDataException("相片紀錄含不安全的檔名。");
        return entries;
    }
}
