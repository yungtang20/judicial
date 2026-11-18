using System.IO.Compression;
using System.Security;
using System.Text;
using System.Xml.Linq;

namespace CaseManagerPreview;

/// <summary>Export an editable, plainly labeled unofficial Q/A drafting document. Not a police interview form.</summary>
public static class DraftWordExporter
{
    public static string Export(CaseRecord c, InterviewSession session, string output)
    {
        if (File.Exists(output)) throw new IOException("已有同名 Word，不允許覆寫。");
        PersonRecord person = c.People.FirstOrDefault(x => x.Id == session.PersonId)
            ?? throw new InvalidOperationException("找不到筆錄人物。");
        if (string.IsNullOrWhiteSpace(person.Name) || string.IsNullOrWhiteSpace(session.Role))
            throw new InvalidOperationException("請先確認姓名及筆錄角色。");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output))!);
        using var zip = ZipFile.Open(output, ZipArchiveMode.Create);
        Write(zip, "[Content_Types].xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
            "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
            "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
            "<Override PartName=\"/word/document.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml\"/>" +
            "</Types>");
        Write(zip, "_rels/.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"word/document.xml\"/>" +
            "</Relationships>");
        var sb = new StringBuilder();
        sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
        sb.Append("<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body>");
        Para(sb, "案件管理系統｜問答編輯草稿（非正式警詢筆錄）", true);
        Para(sb, "本文件僅供虛構資料測試與問句編輯；不包含正式警詢筆錄的法定告知、格式及簽章，不得作為正式筆錄。", true);
        Para(sb, "案件：" + c.Name);
        Para(sb, "姓名：" + person.Name + "　角色：" + session.Role);
        Para(sb, "筆錄日期：" + session.InterviewDate + "　場次：" + session.SessionNumber);
        Para(sb, "狀態：" + session.Status);
        foreach (InterviewQA qa in session.Questions)
        {
            Para(sb, "罪名／要件：" + qa.Offense + "／" + qa.LegalElement);
            Para(sb, "建議原因（非正式筆錄內容）：" + qa.Reason);
            Para(sb, "問：" + qa.Question);
            Para(sb, "答：" + qa.Answer);
            Para(sb, "分類：" + qa.CaseRelevance + "　實際提問：" + (qa.ActuallyAsked ? "是" : "否"));
            Para(sb, "────────────────────");
        }
        Para(sb, "草稿結束｜未產製正式警詢筆錄");
        sb.Append("<w:sectPr><w:pgSz w:w=\"11906\" w:h=\"16838\"/><w:pgMar w:top=\"1134\" w:right=\"1134\" w:bottom=\"1134\" w:left=\"1134\"/></w:sectPr></w:body></w:document>");
        Write(zip, "word/document.xml", sb.ToString());
        return output;
    }

    private static void Para(StringBuilder sb, string text, bool bold = false)
    {
        // Preserve hard line breaks as separate Word paragraphs.
        foreach (string line in (text ?? "").Split('\n'))
        {
            sb.Append("<w:p><w:pPr><w:spacing w:after=\"140\"/></w:pPr><w:r>");
            if (bold) sb.Append("<w:rPr><w:b/></w:rPr>");
            sb.Append("<w:t xml:space=\"preserve\">");
            sb.Append(SecurityElement.Escape(line.TrimEnd('\r')) ?? "");
            sb.Append("</w:t></w:r></w:p>");
        }
    }

    private static void Write(ZipArchive zip, string name, string text)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using StreamWriter writer = new(entry.Open(), new UTF8Encoding(false));
        writer.Write(text);
    }
}
