using System.Security.Cryptography;
using System.Text;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace Judicial3.L0WordCheck;

public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        int failures = 0;

        string tmpDir = Path.Combine(Path.GetTempPath(), "judicial3-l0-word-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        string docxPath = Path.Combine(tmpDir, "受理條陳_L0測試.docx");

        // --- 產生：含受理條陳槽位、案件基本資料、SHA-256 的 .docx ---
        using (var document = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            main.Document = new Document();
            var body = main.Document.AppendChild(new Body());

            body.AppendChild(new Paragraph(new Run(new Text("司法案件受理條陳（L0 驗證測試文件）"))));

            var slot = new SdtBlock(
                new SdtProperties(
                    new Tag { Val = "case-id" },
                    new SdtId { Val = 1 }
                ),
                new SdtContentBlock(new Paragraph(new Run(new Text("CASE-L0-0001"))))
            );
            body.AppendChild(slot);

            body.AppendChild(new Paragraph(new Run(new Text("案件名稱：虛構詐欺案（陳大明 / 林○華）"))));
            body.AppendChild(new Paragraph(new Run(new Text("來源紀錄：僅供 L0 驗證使用之虛構來源內容。"))));
            body.AppendChild(new Paragraph(new Run(new Text("文件 SHA-256：待計算"))));
        }

        // --- 讀取驗證：結構有效、槽位存在、SHA-256 可計算 ---
        string sha;
        using (var input = File.OpenRead(docxPath)) sha = Convert.ToHexString(SHA256.HashData(input));
        Console.WriteLine($"[產生] .docx 大小={new FileInfo(docxPath).Length} 位元組，SHA-256={sha}");

        using var document2 = WordprocessingDocument.Open(docxPath, false);
        var main2 = document2.MainDocumentPart ?? throw new InvalidDataException("missing main document part");
        var doc2 = main2.Document;

        bool structureOk = doc2 is not null && doc2.Body is not null;
        Console.WriteLine($"[讀取] 結構有效={structureOk}");

        var tags = doc2?.Descendants<SdtElement>()
            .Select(s => s.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value)
            .Where(v => v is not null)
            .ToArray() ?? Array.Empty<string>();
        bool hasCaseIdSlot = tags.Contains("case-id");
        Console.WriteLine($"[讀取] 包含 case-id 槽位={hasCaseIdSlot}，槽位標籤={string.Join(",", tags)}");

        if (!structureOk || !hasCaseIdSlot)
        {
            failures++;
            Console.WriteLine("[FAIL] Word 文件產生/讀取驗證失敗。");
        }
        else
        {
            Console.WriteLine("[PASS] Word 文件產生與讀取驗證通過。");
        }

        Directory.Delete(tmpDir, true);
        return failures > 0 ? 1 : 0;
    }
}
