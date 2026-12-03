
using System.Text;
namespace CaseManagerPreview;

public sealed record ScanResult(string? ReceptionPdf, string? SolvedPdf, string Message);
public static class CaseFileScanner
{
    public static ScanResult Scan(CaseRecord c)
    {
        if (string.IsNullOrWhiteSpace(c.CaseFolder))
            return new(null, null, "本案尚未設定資料夾。");
        if (!Directory.Exists(c.CaseFolder))
            return new(null, null, "資料夾不存在或無法存取：" + c.CaseFolder);
        var report = new StringBuilder();
        string? reception = null, solved = null;
        try
        {
            foreach (string file in Directory.EnumerateFiles(c.CaseFolder, "*.pdf", SearchOption.TopDirectoryOnly))
            {
                string label = Path.GetFileNameWithoutExtension(file);
                string? match = c.People.Where(p => !string.IsNullOrWhiteSpace(p.Name))
                    .Select(p => p.Name.Trim()).FirstOrDefault(n => label.Contains(n, StringComparison.Ordinal));
                if (match is null) continue;
                bool isReception = label.Contains(match + "遭", StringComparison.Ordinal);
                bool isSolved = label.Contains(match + "涉嫌", StringComparison.Ordinal);
                if (!isReception && !isSolved) continue;
                try
                {
                    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    if (stream.Length == 0) { report.AppendLine("零位元組 PDF：" + Path.GetFileName(file)); continue; }
                    if (isReception && reception is null) reception = file;
                    if (isSolved && solved is null) solved = file;
                    report.AppendLine("可讀：" + Path.GetFileName(file));
                }
                catch (Exception ex)
                {
                    report.AppendLine("檔案無法讀取：" + Path.GetFileName(file) + "（" + ex.GetType().Name + "）");
                }
            }
            report.Insert(0, "受理 PDF：" + (reception is null ? "未找到符合本案人物姓名的檔案" : "找到") + Environment.NewLine +
                "破獲 PDF：" + (solved is null ? "未找到符合本案人物姓名的檔案" : "找到") + Environment.NewLine + Environment.NewLine);
            report.AppendLine("僅確認檔名及可讀性，未驗證 PDF 內文、簽章或實際案件關聯。");
            return new(reception, solved, report.ToString());
        }
        catch (Exception ex)
        {
            return new(reception, solved, "資料夾掃描失敗：" + ex.GetType().Name + "。未移動或刪除任何檔案。");
        }
    }
}
