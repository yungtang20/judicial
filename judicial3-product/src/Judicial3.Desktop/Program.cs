using System.Globalization;
using System.Text.Json;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Judicial3.Ai;
using Judicial3.Application;
using Judicial3.Composition;
using Judicial3.Domain;
using Judicial3.Privacy;
using SourceReference = Judicial3.Domain.SourceReference;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Judicial3.Desktop;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, @"Local\Judicial3.Development", out bool first);
        if (!first) { MessageBox.Show("程式已開啟。", "Judicial3 開發測試版"); return; }
        ApplicationConfiguration.Initialize();
        System.Windows.Forms.Application.Run(new Workbench());
    }
}

internal sealed class Workbench : Form
{
    private const string Origin = WebMessageTrustBoundary.Origin;
    private readonly WebView2 web = new() { Dock = DockStyle.Fill };
    private readonly HashSet<Guid> requestIds = [];
    private readonly string dataDirectory = Environment.GetEnvironmentVariable("JUDICIAL3_DEV_DATA_DIRECTORY") is { Length: > 0 } path
        ? Path.GetFullPath(path)
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Judicial3-Development");
    private string webviewFolder = string.Empty;
    private CaseApplication? cases;

    private static readonly string[] AcceptanceKeywords = ["受理", "遭詐欺", "Acceptance"];
    private static readonly string[] SolvedKeywords = ["查獲", "破獲", "涉嫌", "Solved"];
    private static readonly string[] TransferKeywords = ["移送", "Transfer"];
    private static readonly string[] SettingKeys = ["unit", "phone", "fax", "address", "officer", "email", "ai_provider", "ai_model"];
    private static readonly string[] LongSettingKeys = ["brief_tpl_acceptance", "brief_tpl_solved_victim", "brief_tpl_solved_novictim"];
    private static readonly string[] CaseFieldKeys = ["accept_date", "offense", "handler", "archived", "photos"];

    public Workbench()
    {
        Text = "司法案件工作台";
        Width = 1200;
        Height = 820;
        MinimumSize = new Size(900, 600);
        StartPosition = FormStartPosition.CenterScreen;
        Controls.Add(web);
        Load += async (_, _) => await Initialize();
        FormClosing += (_, _) =>
        {
            web.Dispose();
        };
        FormClosed += (_, _) =>
        {
            if (webviewFolder.Length == 0) return;
            try
            {
                for (int attempt = 0; attempt < 20 && Directory.Exists(webviewFolder); attempt++)
                {
                    try { Directory.Delete(webviewFolder, recursive: true); }
                    catch { System.Threading.Thread.Sleep(200); }
                }
            }
            catch { }
        };
    }

    private async Task Initialize()
    {
        try
        {
            cases = CaseHost.OpenOrCreate(dataDirectory);
            webviewFolder = Path.Combine(dataDirectory, "webview-" + Environment.ProcessId);
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: webviewFolder);
            await web.EnsureCoreWebView2Async(environment);
            web.CoreWebView2.Settings.AreDevToolsEnabled = false;
            web.CoreWebView2.SetVirtualHostNameToFolderMapping("judicial3-dev.local", Path.Combine(AppContext.BaseDirectory, "ui"), CoreWebView2HostResourceAccessKind.DenyCors);
            web.CoreWebView2.NavigationStarting += (_, e) => { if (e.Uri != Origin + "index.html") e.Cancel = true; };
            web.CoreWebView2.NewWindowRequested += (_, e) => e.Handled = true;
            web.CoreWebView2.WebMessageReceived += Receive;
            web.Source = new Uri(Origin + "index.html");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"無法初始化測試資料庫或 WebView2：{ex.GetType().Name}。請勿使用正式案件資料。", "啟動失敗");
            Close();
        }
    }

    private void Receive(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!WebMessageTrustBoundary.IsExpectedSource(e.Source) || cases is null) return;
        WebMessageInspection inspection = WebMessageTrustBoundary.Inspect(e.WebMessageAsJson, requestIds);
        Guid requestId = inspection.RequestId;
        try
        {
            if (inspection.Request is null) throw new ArgumentException(inspection.Rejection.ToString());
            using var request = inspection.Request;
            var root = request.Root;
            object result = request.Action switch
            {
                "case.list" => ListCases(),
                "case.create" => CreateCase(request.Has("name") ? ReadText(root, "name", 200) : null),
                "case.scan_files" => ScanFiles(root),
                "case.open_folder" => OpenFolder(root),
                "case.rename" => RenameCase(root),
                "case.name_history" => ListCaseNameHistory(root),
                "case.archive" => ArchiveCase(root),
                "photo.scan" => ScanPhotos(root),
                "photo.export" => ExportPhotos(root),
                "source.list" => ListSources(root),
                "source.append" => AppendSource(root),
                "analysis.list" => ListAnalyses(root),
                "analysis.add" => AddAnalysis(root),
                "analysis.review" => ReviewAnalysis(root),
                "participant.list" => ListParticipants(root),
                "participant.add" => AddParticipant(root),
                "fact.list" => ListFacts(root),
                "fact.add" => AddFact(root),
                "question.list" => ListQuestions(root),
                "question.add" => AddQuestion(root),
                "question.review" => ReviewQuestion(root),
                "answer.list" => ListAnswers(root),
                "answer.add" => AddAnswer(root),
                "settings.get" => GetSetting(root),
                "case.field.get" => GetCaseField(root),
                "case.field.set" => SetCaseField(root),
                "settings.list" => ListSettings(),
                "settings.set" => SetSetting(root),
                "brief.list" => ListBriefs(root),
                "brief.add" => AddBrief(root),
                "brief.review" => ReviewBrief(root),
                "document.list" => ListDocumentVersions(root),
                "document.export" => ExportBrief(root),
                "backup.create" => CreateBackup(),
                "backup.list" => ListBackups(),
                "backup.restore" => RestoreProductBackup(root),
                "backup.restore_from_file" => RestoreBackupFromChosenFile(),
                "document.register_transfer" => RegisterTransferFile(root),
                "ai.get_settings" => GetAiSettings(),
                "ai.save_settings" => SaveAiSettings(root),
                "ai.clear_key" => ClearAiKey(),
                // 以下三個 AI 命令為 async；直接 GetResult() 會把 continuation 排回被佔用的
                // WinForms UI SynchronizationContext 造成死結（票 03 實測 300 秒無回應）。
                // Task.Run 讓整段在執行緒集區完成，回應再由 PostWebMessageAsJson 送回。
                "ai.test_connection" => Task.Run(() => TestAiConnectionAsync()).GetAwaiter().GetResult(),
                "analysis.generate" => Task.Run(() => GenerateAnalysisAsync(root)).GetAwaiter().GetResult(),
                "questions.generate" => Task.Run(() => GenerateQuestionsAsync(root)).GetAwaiter().GetResult(),
                _ => throw new ArgumentException()
            };
            Reply(new { requestId, ok = true, result });
        }
        catch (AiException ex)
        {
            // AI 失敗（含非 JSON 輸出重試 1 次後仍失敗、HTTP 失敗）必須回報可理解的訊息，不得只回通用錯誤。
            Reply(new { requestId, ok = false, error = ex.Message });
        }
        catch
        {
            Reply(new { requestId, ok = false, error = "命令無效、資料已變更或作業失敗；請重新載入後確認。" });
        }
    }

    private static string ReadText(JsonElement root, string key, int maxLength)
    {
        var element = root.GetProperty(key);
        if (element.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? value = element.GetString();
        if (string.IsNullOrWhiteSpace(value) || value.Length > maxLength) throw new ArgumentException();
        return value;
    }

    private object ListCases()
    {
        var archivedIds = cases!.ListSystemSettings()
            .Where(s => s.Key.StartsWith("case:", StringComparison.Ordinal) && s.Key.EndsWith(":archived", StringComparison.Ordinal))
            .Select(s => s.Key.Split(':')[1])
            .ToHashSet(StringComparer.Ordinal);
        return cases!.ListCases()
            .Where(c => !archivedIds.Contains(c.Id.Value.ToString("D")))
            .Select(c =>
        {
            string?[] matched = MatchSlots(c.Id);
            return new
            {
                caseId = c.Id.Value,
                name = c.InitialName,
                revision = c.Revision,
                stage = StageCode(matched),
                documentsFound = FoundCount(matched),
                documentsTotal = matched.Length,
                updatedAt = LastUpdated(c.Id, matched)
            };
        }).ToArray();
    }

    private object CreateCase(string? requestedName)
    {
        CaseSummary created = cases!.CreateCase(DateTimeOffset.Now, requestedName);
        Directory.CreateDirectory(CaseFolder(created.Id));
        return new
        {
            caseId = created.Id.Value,
            name = created.InitialName,
            revision = created.Revision,
            stage = "Created",
            documentsFound = 0,
            documentsTotal = 3,
            updatedAt = (DateTimeOffset?)null
        };
    }

    private object ScanFiles(JsonElement root)
    {
        var id = ReadCaseId(root);
        string folder = CaseFolder(id);
        Directory.CreateDirectory(folder);

        string?[] matched = MatchSlotFiles(Directory.GetFiles(folder));

        object ScanSlot(string slotName, int index, string defaultFileName)
        {
            string? match = matched[index];
            if (match == null)
            {
                return new
                {
                    slot = slotName,
                    status = "Missing",
                    fileName = defaultFileName,
                    meta = slotName + " • 尚未放入",
                    exists = false
                };
            }

            var fi = new FileInfo(match);
            if (fi.Length == 0)
            {
                return new
                {
                    slot = slotName,
                    status = "Corrupted",
                    fileName = fi.Name,
                    meta = "檔案無法開啟，請重新檢查",
                    exists = true
                };
            }

            string sizeText = (fi.Length / 1024) + " KB";
            string dateText = fi.LastWriteTime.ToString("yyyy/MM/dd HH:mm");
            return new
            {
                slot = slotName,
                status = "Found",
                fileName = fi.Name,
                meta = $"{slotName} • {dateText} • {sizeText}",
                exists = true,
                path = match
            };
        }

        var acceptance = ScanSlot("受理資料", 0, id.Value.ToString("D")[..8] + "陳○明遭詐欺案 (陳大明).pdf");
        var solved = ScanSlot("查獲資料", 1, id.Value.ToString("D")[..8] + "林○華涉嫌詐欺案 (陳大明).pdf");
        var transfer = ScanSlot("移送書", 2, id.Value.ToString("D")[..8] + "林○華涉嫌詐欺案 (陳大明) 移送書.pdf");

        return new
        {
            folderPath = "case_files/" + id.Value.ToString("D") + "/",
            fullFolderPath = folder,
            stage = StageCode(matched),
            documentsFound = FoundCount(matched),
            documentsTotal = matched.Length,
            slots = new[] { acceptance, solved, transfer }
        };
    }

    private string CaseFolder(CaseId id) => Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));

    private string?[] MatchSlots(CaseId id)
    {
        string folder = CaseFolder(id);
        if (!Directory.Exists(folder)) return [null, null, null];
        return MatchSlotFiles(Directory.GetFiles(folder));
    }

    private static string?[] MatchSlotFiles(string[] files) =>
    [
        MatchSlot(files, AcceptanceKeywords),
        MatchSlot(files, SolvedKeywords),
        MatchSlot(files, TransferKeywords),
    ];

    private static string? MatchSlot(string[] files, string[] keywords) =>
        files.FirstOrDefault(f => keywords.Any(k => Path.GetFileName(f).Contains(k, StringComparison.OrdinalIgnoreCase)));

    private static string StageCode(string?[] matched) =>
        matched[2] is not null ? "Transferred" :
        matched[1] is not null ? "Solved" :
        matched[0] is not null ? "Accepted" : "Created";

    private static int FoundCount(string?[] matched) => matched.Count(f => f is not null);

    private DateTimeOffset? LastUpdated(CaseId id, string?[] matched)
    {
        DateTimeOffset? updated = null;
        foreach (string? path in matched)
        {
            if (path is null) continue;
            var stamp = new DateTimeOffset(File.GetLastWriteTimeUtc(path));
            if (updated is null || stamp > updated) updated = stamp;
        }

        var sources = cases!.ReadSources(id);
        if (sources.Count > 0)
        {
            var latest = sources.Max(s => s.RecordedAt);
            if (updated is null || latest > updated) updated = latest;
        }
        return updated;
    }

    private object GetSetting(JsonElement root)
    {
        var key = root.GetProperty("key");
        if (key.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? settingKey = key.GetString();
        if (settingKey is null || (!SettingKeys.Contains(settingKey, StringComparer.Ordinal) && !LongSettingKeys.Contains(settingKey, StringComparer.Ordinal)))
            throw new ArgumentException();
        SystemSetting? setting = null;
        try { setting = cases!.GetSystemSetting(settingKey); }
        catch (KeyNotFoundException) { /* 未設定，回傳 null */ }
        return new { key = settingKey, value = setting?.Value };
    }

    private object ListSettings() => cases!.ListSystemSettings()
        .Select(s => new { key = s.Key, value = s.Value, updatedAt = s.UpdatedAt }).ToArray();

    private object SetSetting(JsonElement root)
    {
        var key = root.GetProperty("key");
        var value = root.GetProperty("value");
        if (key.ValueKind != JsonValueKind.String || value.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? settingKey = key.GetString();
        string? settingValue = value.GetString();
        if (settingKey is null || settingValue is null) throw new ArgumentException();
        int maxLength = LongSettingKeys.Contains(settingKey, StringComparer.Ordinal) ? 4000 : 200;
        if (!SettingKeys.Contains(settingKey, StringComparer.Ordinal) && !LongSettingKeys.Contains(settingKey, StringComparer.Ordinal))
            throw new ArgumentException();
        if (settingValue.Length > maxLength) throw new ArgumentException();
        cases!.SetSystemSetting(settingKey, settingValue);
        return new { key = settingKey, value = settingValue, saved = true };
    }

    private static string CaseFieldStorageKey(CaseId id, string field) => $"case:{id.Value.ToString("D")}:{field}";

    private object GetCaseField(JsonElement root)
    {
        var id = ReadCaseId(root);
        var fieldElement = root.GetProperty("field");
        if (fieldElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? field = fieldElement.GetString();
        if (field is null || !CaseFieldKeys.Contains(field, StringComparer.Ordinal)) throw new ArgumentException();
        SystemSetting? setting = null;
        try { setting = cases!.GetSystemSetting(CaseFieldStorageKey(id, field)); }
        catch (KeyNotFoundException) { /* 欄位未設定，回傳 null */ }
        return new { field, value = setting?.Value, updatedAt = setting?.UpdatedAt };
    }

    private object SetCaseField(JsonElement root)
    {
        var id = ReadCaseId(root);
        var fieldElement = root.GetProperty("field");
        var valueElement = root.GetProperty("value");
        if (fieldElement.ValueKind != JsonValueKind.String || valueElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? field = fieldElement.GetString();
        string? value = valueElement.GetString();
        if (field is null || !CaseFieldKeys.Contains(field, StringComparer.Ordinal)) throw new ArgumentException();
        if (field == "accept_date" && !System.Text.RegularExpressions.Regex.IsMatch(value ?? "", @"^\d{4}-\d{2}-\d{2}$"))
            throw new ArgumentException("accept_date must be yyyy-MM-dd.");
        if (string.IsNullOrWhiteSpace(value) || value.Length > 200) throw new ArgumentException();
        cases!.SetSystemSetting(CaseFieldStorageKey(id, field), value);
        return new { field, value, saved = true };
    }

    private object OpenFolder(JsonElement root)
    {
        var id = ReadCaseId(root);
        string folder = Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));
        Directory.CreateDirectory(folder);
        try
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", folder) { UseShellExecute = true });
        }
        catch { }
        return new { ok = true, folderPath = folder };
    }


    private string PhotosFolder(CaseId id) => Path.Combine(CaseFolder(id), "photos");
    private static readonly string[] PhotoExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp"];

    private object ScanPhotos(JsonElement root)
    {
        var id = ReadCaseId(root);
        string folder = PhotosFolder(id);
        Directory.CreateDirectory(folder);
        var files = Directory.EnumerateFiles(folder)
            .Where(f => PhotoExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
            .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
            .ToList();
        // 保留既有 metadata（依檔名對應），新照片補預設值
        List<Dictionary<string, string>> entries;
        try
        {
            entries = CasePhotoRecords.Parse(cases!.GetSystemSetting(CaseFieldStorageKey(id, "photos")).Value).ToList();
        }
        catch (KeyNotFoundException) { entries = []; }
        catch (InvalidDataException) { entries = []; }

        var byFile = entries.Where(e => e.ContainsKey("fileName")).ToDictionary(e => e["fileName"], e => e);
        var result = new List<Dictionary<string, string>>();
        foreach (var file in files)
        {
            string name = Path.GetFileName(file);
            if (byFile.TryGetValue(name, out var meta))
            {
                meta["fileName"] = name;
                result.Add(meta);
            }
            else
            {
                var stamp = File.GetLastWriteTime(file);
                result.Add(new Dictionary<string, string>
                {
                    ["fileName"] = name,
                    ["time"] = $"{stamp.Year - 1911}年{stamp.Month}月{stamp.Day}日",
                    ["place"] = "",
                    ["description"] = ""
                });
            }
        }
        cases!.SetSystemSetting(CaseFieldStorageKey(id, "photos"), System.Text.Json.JsonSerializer.Serialize(result));
        return new { count = result.Count, entries = result };
    }

    private object ExportPhotos(JsonElement root)
    {
        var id = ReadCaseId(root);
        List<Dictionary<string, string>> entries;
        try
        {
            entries = CasePhotoRecords.Parse(cases!.GetSystemSetting(CaseFieldStorageKey(id, "photos")).Value).ToList();
        }
        catch (KeyNotFoundException) { throw new InvalidOperationException("沒有相片紀錄可匯出；請先掃描照片。"); }
        catch (InvalidDataException) { throw new InvalidOperationException("相片紀錄資料無法解析；請重新掃描照片。"); }
        if (entries.Count == 0) throw new InvalidOperationException("沒有相片紀錄可匯出；請先掃描照片。");

        string folder = PhotosFolder(id);
        foreach (var entry in entries)
        {
            string path = Path.Combine(folder, entry.GetValueOrDefault("fileName", ""));
            if (!File.Exists(path)) throw new FileNotFoundException($"找不到照片檔：{entry.GetValueOrDefault("fileName")}；請重新掃描或移除該筆。", path);
        }

        string stamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string fileName = $"相片紀錄表-{stamp}.docx";
        string path_out = Path.Combine(CaseFolder(id), fileName);

        SystemSetting? unitSetting;
        try { unitSetting = cases!.GetSystemSetting("unit"); }
        catch (KeyNotFoundException) { unitSetting = null; } // 尚未設定（06-02 慣例：缺失鍵回預設）
        string unit = unitSetting is { } u ? u.Value : "○○分局○○所";
        using (var document = WordprocessingDocument.Create(path_out, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            var body = new Body();
            foreach (var (entry, idx) in entries.Select((e, i) => (e, i)))
            {
                body.Append(new Paragraph(
                    new ParagraphProperties(new Justification { Val = JustificationValues.Center }, new ParagraphMarkRunProperties(new Bold())),
                    new Run(new RunProperties(new Bold()), new Text($"{unit}現場相片紀錄表") { Space = SpaceProcessingModeValues.Preserve })));

                string photoPath = Path.Combine(folder, entry.GetValueOrDefault("fileName", ""));
                var imagePart = main.AddImagePart(ImagePartType.Jpeg);
                using (var stream = File.OpenRead(photoPath))
                {
                    if (Path.GetExtension(photoPath).Equals(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        main.DeletePart(imagePart);
                        var pngPart = main.AddImagePart(ImagePartType.Png);
                        pngPart.FeedData(stream);
                        imagePart = pngPart;
                    }
                    else
                    {
                        imagePart.FeedData(stream);
                    }
                }
                var relId = main.GetIdOfPart(imagePart);
                long widthEmu = 5_400_000; // 約 15cm
                long heightEmu = 3_600_000;
                var drawing = new Drawing(
                    new DocumentFormat.OpenXml.Drawing.Wordprocessing.Inline(
                        new DocumentFormat.OpenXml.Drawing.Wordprocessing.Extent { Cx = widthEmu, Cy = heightEmu },
                        new DocumentFormat.OpenXml.Drawing.Wordprocessing.EffectExtent { LeftEdge = 0L, TopEdge = 0L, RightEdge = 0L, BottomEdge = 0L },
                        new DocumentFormat.OpenXml.Drawing.Wordprocessing.DocProperties { Id = (UInt32Value)(uint)(idx + 1), Name = $"Photo{idx + 1}" },
                        new DocumentFormat.OpenXml.Drawing.Graphic(
                            new DocumentFormat.OpenXml.Drawing.GraphicData(
                                new DocumentFormat.OpenXml.Drawing.Pictures.Picture(
                                    new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualPictureProperties(
                                        new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualDrawingProperties { Id = (UInt32Value)(uint)(idx + 1), Name = $"Photo{idx + 1}.png" },
                                        new DocumentFormat.OpenXml.Drawing.Pictures.NonVisualPictureDrawingProperties()),
                                    new DocumentFormat.OpenXml.Drawing.Pictures.BlipFill(
                                        new DocumentFormat.OpenXml.Drawing.Blip { Embed = relId },
                                        new DocumentFormat.OpenXml.Drawing.Stretch(new DocumentFormat.OpenXml.Drawing.FillRectangle())),
                                    new DocumentFormat.OpenXml.Drawing.Pictures.ShapeProperties(
                                        new DocumentFormat.OpenXml.Drawing.Transform2D(
                                            new DocumentFormat.OpenXml.Drawing.Offset { X = 0, Y = 0 },
                                            new DocumentFormat.OpenXml.Drawing.Extents { Cx = widthEmu, Cy = heightEmu }),
                                        new DocumentFormat.OpenXml.Drawing.PresetGeometry(new DocumentFormat.OpenXml.Drawing.AdjustValueList()) { Preset = DocumentFormat.OpenXml.Drawing.ShapeTypeValues.Rectangle })))
                            { Uri = "http://schemas.openxmlformats.org/drawingml/2006/picture" })));
                body.Append(new Paragraph(new Run(drawing)));

                body.Append(BuildPhotosTable(entry, idx + 1));
                body.Append(new Paragraph(new Run(new Break { Type = BreakValues.Page })));
            }
            main.Document = new Document(body);
            main.Document.Save();
        }

        byte[] bytes = File.ReadAllBytes(path_out);
        string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        var version = cases!.AddDocumentVersion(id, DocumentSlot.Acceptance, fileName, sha256, bytes.Length);
        cases!.ActivateDocumentVersion(id, version.Id);
        return new { documentId = version.Id.Value, versionNumber = version.VersionNumber, fileName, sha256, bytes = bytes.Length };
    }

    private static Table BuildPhotosTable(Dictionary<string, string> entry, int number)
    {
        string time = entry.GetValueOrDefault("time", "");
        string place = entry.GetValueOrDefault("place", "");
        string desc = entry.GetValueOrDefault("description", "");

        static TableCell LabelCell(string text) => new(
            new TableCellProperties(new TableCellWidth { Width = "1200", Type = TableWidthUnitValues.Dxa }, new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
            new Paragraph(new Run(new RunProperties(new Bold()), new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

        static TableCell ValueCell(string text) => new(
            new TableCellProperties(new TableCellWidth { Width = "3200", Type = TableWidthUnitValues.Dxa }, new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
            new Paragraph(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

        static TableCell FullSpanCell(string text) => new(
            new TableCellProperties(new TableCellWidth { Width = "3800", Type = TableWidthUnitValues.Dxa }, new GridSpan { Val = 3 }, new TableCellVerticalAlignment { Val = TableVerticalAlignmentValues.Center }),
            new Paragraph(new Run(new Text(text) { Space = SpaceProcessingModeValues.Preserve })));

        static TableRow HeaderImageRow() => new(
            new TableCell(new TableCellProperties(new TableCellWidth { Width = "5000", Type = TableWidthUnitValues.Pct }, new GridSpan { Val = 4 }), new Paragraph(new Run(new Text("")))));

        var border = new TableBorders(
            new TopBorder { Val = BorderValues.Single, Size = 4 },
            new LeftBorder { Val = BorderValues.Single, Size = 4 },
            new BottomBorder { Val = BorderValues.Single, Size = 4 },
            new RightBorder { Val = BorderValues.Single, Size = 4 },
            new InsideHorizontalBorder { Val = BorderValues.Single, Size = 4 },
            new InsideVerticalBorder { Val = BorderValues.Single, Size = 4 });

        var table = new Table(
            new TableProperties(border, new TableWidth { Width = "5000", Type = TableWidthUnitValues.Pct }),
            HeaderImageRow(),
            new TableRow(LabelCell("時間地點"), ValueCell(time + place), LabelCell("照片編號"), ValueCell(number.ToString())),
            new TableRow(LabelCell("說明"), FullSpanCell(desc)));
        return table;
    }

    private object RenameCase(JsonElement root)
    {
        var name = ReadText(root, "name", 200);
        cases!.RenameCase(ReadCaseId(root), name);
        // v8 §4：單字／複姓／外文／原住民族姓名的遮蔽規則未核定前，顯示 NAME_PENDING 並要求人工確認。
        // 偵測：遮蔽名應為「漢字＋〇＋漢字」形（中間遮蔽）；名稱無此形（如單字姓名「陳涉嫌…」）即提示待確認。僅提示，不阻擋保存。
        bool namePending = !System.Text.RegularExpressions.Regex.IsMatch(name, "[\u4e00-\u9fff]〇[\u4e00-\u9fff]");
        return new { renamed = true, name, namePending };
    }

    private object ListCaseNameHistory(JsonElement root) => cases!.ReadCaseNameHistory(ReadCaseId(root))
        .Select(h => new { name = h.Name, recordedAt = h.RecordedAt }).ToArray();

    private object ArchiveCase(JsonElement root)
    {
        var id = ReadCaseId(root);
        // v8 規則：規則出現前不自動刪除任何案件證據；「刪除」＝先整案備份，再從清單封存（隱藏）
        DateTimeOffset now = DateTimeOffset.Now;
        string backupDir = BackupDirectory;
        Directory.CreateDirectory(backupDir);
        string stamp = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string dbBackup = Path.Combine(backupDir, BackupFilePolicy.CaseArchiveBackupFileName(id.Value, now));
        string dbSha256 = cases!.BackupSqliteToNewFile(dbBackup);
        string caseFolder = CaseFolder(id);
        string filesBackup = null;
        long filesBytes = 0;
        if (Directory.Exists(caseFolder))
        {
            filesBackup = Path.Combine(backupDir, $"case-files-{id.Value.ToString("N")[..8]}-{stamp}.zip");
            using var archive = System.IO.Compression.ZipFile.Open(filesBackup, System.IO.Compression.ZipArchiveMode.Create);
            foreach (var file in Directory.EnumerateFiles(caseFolder, "*", SearchOption.AllDirectories))
                System.IO.Compression.ZipFileExtensions.CreateEntryFromFile(archive, file, Path.GetRelativePath(caseFolder, file));
        }
        if (filesBackup is not null) filesBytes = new FileInfo(filesBackup).Length;
        cases!.SetSystemSetting(CaseFieldStorageKey(id, "archived"), DateTimeOffset.Now.ToString("O", CultureInfo.InvariantCulture));
        return new
        {
            archived = true,
            databaseBackup = dbBackup,
            databaseSha256 = dbSha256,
            filesBackup,
            filesBytes,
            note = "案件證據未刪除：已建立整案備份（資料庫＋檔案資料夾），並從案件清單隱藏。"
        };
    }

    private static CaseId ReadCaseId(JsonElement root)
    {
        var element = root.GetProperty("caseId");
        if (element.ValueKind != JsonValueKind.String || !Guid.TryParse(element.GetString(), out var id) || id == Guid.Empty)
            throw new ArgumentException();
        return new CaseId(id);
    }

    private object ListSources(JsonElement root) => cases!.ReadSources(ReadCaseId(root))
        .Select(s => new { id = s.Id.Value, revision = s.Revision, text = s.Text, recordedAt = s.RecordedAt }).ToArray();

    private object AppendSource(JsonElement root)
    {
        var id = ReadCaseId(root);
        var revision = root.GetProperty("revision");
        var text = root.GetProperty("text");
        if (!revision.TryGetInt64(out long rev) || text.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        var record = cases!.AppendSource(id, rev, content, DateTimeOffset.Now);
        return new { id = record.Id.Value, revision = record.Revision };
    }

    private object ListAnalyses(JsonElement root) => cases!.ReadAnalysisDrafts(ReadCaseId(root))
        .Select(a => new { id = a.Id, state = a.State.ToString(), sourceRevision = a.SourceRevision, text = a.Text }).ToArray();

    private object AddAnalysis(JsonElement root)
    {
        var id = ReadCaseId(root);
        var revision = root.GetProperty("revision");
        var text = root.GetProperty("text");
        if (!revision.TryGetInt64(out long rev) || text.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        var draft = cases!.AddAnalysisDraft(id, content, rev);
        return new { id = draft.Id, state = draft.State.ToString(), sourceRevision = draft.SourceRevision };
    }

    private object ReviewAnalysis(JsonElement root)
    {
        var id = ReadCaseId(root);
        var draft = root.GetProperty("draftId");
        var approve = root.GetProperty("approve");
        if (draft.ValueKind != JsonValueKind.String || !Guid.TryParse(draft.GetString(), out var draftId) || draftId == Guid.Empty ||
            approve.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        cases!.ReviewAnalysis(id, draftId, approve.GetBoolean());
        return new { reviewed = true };
    }

    private object ListParticipants(JsonElement root) => cases!.ListParticipants(ReadCaseId(root))
        .Select(p => new { id = p.Id.Value, name = p.Name, role = p.Role.ToString(), aliases = p.Aliases }).ToArray();

    private object AddParticipant(JsonElement root)
    {
        var id = ReadCaseId(root);
        var name = root.GetProperty("name");
        var role = root.GetProperty("role");
        var aliases = root.GetProperty("aliases");
        if (name.ValueKind != JsonValueKind.String || role.ValueKind != JsonValueKind.String || aliases.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        string? participantName = name.GetString();
        if (string.IsNullOrWhiteSpace(participantName) || participantName.Length > 200) throw new ArgumentException();
        if (!Enum.TryParse<ParticipantRole>(role.GetString(), out var participantRole)) throw new ArgumentException();
        var list = new List<string>();
        foreach (var item in aliases.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String) throw new ArgumentException();
            string? alias = item.GetString();
            if (string.IsNullOrWhiteSpace(alias) || alias.Length > 200) throw new ArgumentException();
            list.Add(alias);
        }
        var participant = cases!.AddParticipant(id, participantName, participantRole, list);
        return new { id = participant.Id.Value };
    }

    private object ListFacts(JsonElement root) => cases!.ListFacts(ReadCaseId(root))
        .Select(f => new
        {
            id = f.Id.Value,
            text = f.Text,
            confidence = f.Confidence.ToString(),
            sources = f.Sources.Select(s => new { id = s.SourceId.Value, revision = s.Revision, start = s.Start, length = s.Length }).ToArray()
        }).ToArray();

    private object AddFact(JsonElement root)
    {
        var text = root.GetProperty("text");
        var confidence = root.GetProperty("confidence");
        var sources = root.GetProperty("sources");
        if (text.ValueKind != JsonValueKind.String || confidence.ValueKind != JsonValueKind.String || sources.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        if (!Enum.TryParse<FactConfidence>(confidence.GetString(), out var factConfidence)) throw new ArgumentException();
        var references = new List<SourceReference>();
        foreach (var item in sources.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            var source = item.GetProperty("sourceId");
            var revision = item.GetProperty("revision");
            var start = item.GetProperty("start");
            var length = item.GetProperty("length");
            if (source.ValueKind != JsonValueKind.String || !Guid.TryParse(source.GetString(), out var sourceId) || sourceId == Guid.Empty ||
                !revision.TryGetInt64(out long rev) || !start.TryGetInt32(out int st) || !length.TryGetInt32(out int len))
                throw new ArgumentException();
            references.Add(new SourceReference(new SourceId(sourceId), rev, st, len));
        }
        var fact = cases!.AddFact(ReadCaseId(root), content, factConfidence, references);
        return new { id = fact.Id.Value };
    }

    private object ListQuestions(JsonElement root) => cases!.ListQuestions(ReadCaseId(root))
        .Select(q => new
        {
            id = q.Id.Value,
            targetId = q.Target.Value,
            text = q.Text,
            purpose = q.Purpose,
            review = q.Review.ToString(),
            sources = q.Sources.Select(s => new { id = s.SourceId.Value, revision = s.Revision, start = s.Start, length = s.Length }).ToArray()
        }).ToArray();

    private object AddQuestion(JsonElement root)
    {
        var target = root.GetProperty("targetId");
        var text = root.GetProperty("text");
        var purpose = root.GetProperty("purpose");
        var sources = root.GetProperty("sources");
        if (target.ValueKind != JsonValueKind.String || !Guid.TryParse(target.GetString(), out var targetId) || targetId == Guid.Empty ||
            text.ValueKind != JsonValueKind.String || purpose.ValueKind != JsonValueKind.String || sources.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        string? content = text.GetString();
        string? aim = purpose.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000 || string.IsNullOrWhiteSpace(aim) || aim.Length > 50_000)
            throw new ArgumentException();
        var references = new List<SourceReference>();
        foreach (var item in sources.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            var source = item.GetProperty("sourceId");
            var revision = item.GetProperty("revision");
            var start = item.GetProperty("start");
            var length = item.GetProperty("length");
            if (source.ValueKind != JsonValueKind.String || !Guid.TryParse(source.GetString(), out var sourceId) || sourceId == Guid.Empty ||
                !revision.TryGetInt64(out long rev) || !start.TryGetInt32(out int st) || !length.TryGetInt32(out int len))
                throw new ArgumentException();
            references.Add(new SourceReference(new SourceId(sourceId), rev, st, len));
        }
        var question = cases!.AddQuestion(ReadCaseId(root), new ParticipantId(targetId), content, aim, references);
        return new { id = question.Id.Value };
    }

    private object ReviewQuestion(JsonElement root)
    {
        var id = root.GetProperty("questionId");
        var approve = root.GetProperty("approve");
        if (id.ValueKind != JsonValueKind.String || !Guid.TryParse(id.GetString(), out var questionId) || questionId == Guid.Empty ||
            approve.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        cases!.ReviewQuestion(ReadCaseId(root), new QuestionId(questionId), approve.GetBoolean());
        return new { reviewed = true };
    }

    private object ListAnswers(JsonElement root) => cases!.ListAnswers(ReadCaseId(root))
        .Select(a => new { id = a.Id.Value, questionId = a.QuestionId.Value, text = a.Text, recordedAt = a.RecordedAt }).ToArray();

    private object AddAnswer(JsonElement root)
    {
        var question = root.GetProperty("questionId");
        var text = root.GetProperty("text");
        if (question.ValueKind != JsonValueKind.String || !Guid.TryParse(question.GetString(), out var questionId) || questionId == Guid.Empty ||
            text.ValueKind != JsonValueKind.String)
            throw new ArgumentException();
        string? content = text.GetString();
        if (string.IsNullOrWhiteSpace(content) || content.Length > 50_000) throw new ArgumentException();
        var answer = cases!.RecordAnswer(ReadCaseId(root), new QuestionId(questionId), content, DateTimeOffset.Now);
        return new { id = answer.Id.Value };
    }

    private static DocumentSlot ReadSlot(JsonElement root)
    {
        var element = root.GetProperty("slot");
        if (element.ValueKind != JsonValueKind.String) throw new ArgumentException();
        return element.GetString() switch
        {
            "Acceptance" => DocumentSlot.Acceptance,
            "Solved" => DocumentSlot.Solved,
            "Transfer" => DocumentSlot.Transfer,
            _ => throw new ArgumentException()
        };
    }

    private object ListBriefs(JsonElement root) => cases!.ListBriefs(ReadCaseId(root))
        .Select(b => new
        {
            id = b.Id.Value,
            slot = b.Slot.ToString(),
            state = b.State.ToString(),
            sourceRevision = b.SourceRevision,
            sections = b.Sections.Select(s => new { order = s.Order, heading = s.Heading, text = s.Text }).ToArray()
        }).ToArray();

    private object AddBrief(JsonElement root)
    {
        var id = ReadCaseId(root);
        var slot = ReadSlot(root);
        var revisionElement = root.GetProperty("revision");
        var sectionsElement = root.GetProperty("sections");
        if (!revisionElement.TryGetInt64(out long revision) || revision <= 0 || sectionsElement.ValueKind != JsonValueKind.Array)
            throw new ArgumentException();
        var sections = new List<BriefSection>();
        int order = 0;
        foreach (var item in sectionsElement.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) throw new ArgumentException();
            var heading = item.GetProperty("heading");
            var text = item.GetProperty("text");
            if (heading.ValueKind != JsonValueKind.String || text.ValueKind != JsonValueKind.String) throw new ArgumentException();
            string? headingText = heading.GetString();
            string? bodyText = text.GetString();
            if (string.IsNullOrWhiteSpace(headingText) || headingText.Length > 500 ||
                string.IsNullOrWhiteSpace(bodyText) || bodyText.Length > 100_000)
                throw new ArgumentException();
            sections.Add(new BriefSection(order++, headingText, bodyText, []));
        }
        if (sections.Count == 0) throw new ArgumentException();
        var brief = cases!.AddBrief(id, slot, revision, sections);
        return new { id = brief.Id.Value, state = brief.State.ToString() };
    }

    private object ReviewBrief(JsonElement root)
    {
        var briefElement = root.GetProperty("briefId");
        var approve = root.GetProperty("approve");
        if (briefElement.ValueKind != JsonValueKind.String || !Guid.TryParse(briefElement.GetString(), out var briefId) || briefId == Guid.Empty ||
            approve.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new ArgumentException();
        cases!.ReviewBrief(ReadCaseId(root), new BriefId(briefId), approve.GetBoolean() ? DraftState.Confirmed : DraftState.Rejected);
        return new { reviewed = true };
    }

    private object ListDocumentVersions(JsonElement root) => cases!.ListDocumentVersions(ReadCaseId(root))
        .Select(d => new
        {
            id = d.Id.Value,
            slot = d.Slot.ToString(),
            versionNumber = d.VersionNumber,
            fileName = d.FileName,
            sha256 = d.Sha256,
            bytes = d.Bytes,
            storedAt = d.StoredAt,
            isActive = d.IsActive
        }).ToArray();

    private object ExportBrief(JsonElement root)
    {
        var id = ReadCaseId(root);
        var slot = ReadSlot(root);
        var briefElement = root.GetProperty("briefId");
        if (briefElement.ValueKind != JsonValueKind.String || !Guid.TryParse(briefElement.GetString(), out var briefId) || briefId == Guid.Empty)
            throw new ArgumentException();
        var brief = (cases!.ListBriefs(id).FirstOrDefault(b => b.Id.Value == briefId)
            ?? throw new InvalidOperationException("找不到指定條陳草稿。")).RequireConfirmed();

        string folder = Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));
        Directory.CreateDirectory(folder);
        string stamp = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        string fileName = $"{stamp}-{slot}-v.docx";
        string path = Path.Combine(folder, fileName);

        using (var document = WordprocessingDocument.Create(path, WordprocessingDocumentType.Document))
        {
            var main = document.AddMainDocumentPart();
            var body = new Body();
            foreach (var section in brief.Sections.OrderBy(s => s.Order))
            {
                body.Append(new Paragraph(
                    new ParagraphProperties(new ParagraphStyleId { Val = "Heading1" }),
                    new Run(new Text(section.Heading) { Space = SpaceProcessingModeValues.Preserve })));
                body.Append(new Paragraph(new Run(new Text(section.Text) { Space = SpaceProcessingModeValues.Preserve })));
            }
            main.Document = new Document(body);
            main.Document.Save();
        }

        byte[] bytes = File.ReadAllBytes(path);
        string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        var version = cases!.AddDocumentVersion(id, slot, fileName, sha256, bytes.Length);
        cases!.ActivateDocumentVersion(id, version.Id);
        return new { documentId = version.Id.Value, versionNumber = version.VersionNumber, fileName, sha256, bytes = bytes.Length, path };
    }

    private void Reply(object result) => web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(result));

    private string BackupDirectory => Path.Combine(dataDirectory, BackupFilePolicy.BackupDirectoryName);

    private object CreateBackup()
    {
        var application = cases!;
        string db = application.DatabasePath;
        if (!File.Exists(db)) throw new InvalidOperationException("找不到資料庫檔案。");
        Directory.CreateDirectory(BackupDirectory);
        string backupPath = Path.Combine(BackupDirectory, BackupFilePolicy.DevelopmentBackupFileName(DateTimeOffset.Now));
        string sha256 = application.BackupSqliteToNewFile(backupPath);
        byte[] bytes = File.ReadAllBytes(backupPath);
        return new { fileName = Path.GetFileName(backupPath), backupPath, sha256, bytes = bytes.Length, createdAt = DateTimeOffset.Now };
    }

    private object ListBackups()
    {
        if (!Directory.Exists(BackupDirectory)) return Array.Empty<object>();
        return Directory.EnumerateFiles(BackupDirectory, "*.sqlite3", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .Where(info => BackupFilePolicy.IsProductBackupFileName(info.Name))
            .OrderByDescending(info => info.Name, StringComparer.Ordinal)
            .Select(info => (object)new
            {
                fileName = info.Name,
                sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(info.FullName))).ToLowerInvariant(),
                bytes = info.Length,
                createdAt = info.LastWriteTime
            })
            .ToArray();
    }

    /// <summary>
    /// 還原本程式產生的備份：訊息通道只提供檔名，路徑由這裡解析到 backups/ 內（v8 §3.4 不得實作任意檔案 IO）。
    /// </summary>
    private object RestoreProductBackup(JsonElement root)
    {
        string fileName = ReadText(root, "backupFile", WebMessageTrustBoundary.MaxFileNameLength);
        string backupPath = BackupFilePolicy.ResolveProductBackupPath(BackupDirectory, fileName);
        return RestoreBackupFromPath(backupPath);
    }

    /// <summary>
    /// 還原使用者以檔案對話框親自挑選的備份檔（例如別台電腦帶來的備份）；該路徑只由對話框提供，
    /// 不經訊息通道，且還原前仍由 Application 驗證資料庫身分與 schema。
    /// </summary>
    private object RestoreBackupFromChosenFile()
    {
        Directory.CreateDirectory(BackupDirectory);
        using var dialog = new OpenFileDialog
        {
            Title = "選擇 judicial3 備份檔",
            Filter = "judicial3 備份 (*.sqlite3)|*.sqlite3|所有檔案 (*.*)|*.*",
            InitialDirectory = BackupDirectory,
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(web) != DialogResult.OK) return new { cancelled = true };
        return RestoreBackupFromPath(dialog.FileName);
    }

    /// <summary>還原目標資料夾一律由對話框選擇；還原只寫入該資料夾，原資料庫與原目錄不被修改。</summary>
    private object RestoreBackupFromPath(string backupPath)
    {
        using var dialog = new FolderBrowserDialog
        {
            Description = "選擇還原目標資料夾（必須為空資料夾，原資料不會被覆蓋）",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true
        };
        if (dialog.ShowDialog(web) != DialogResult.OK) return new { cancelled = true };
        string targetDirectory = dialog.SelectedPath;
        string sha256 = cases!.RestoreBackupToNewDirectory(backupPath, targetDirectory);
        return new
        {
            targetDirectory,
            targetDb = CaseApplication.DatabasePathFor(targetDirectory),
            sha256,
            restoredAt = DateTimeOffset.Now,
            note = "還原只寫入此資料夾；原資料庫與原目錄未被修改。關閉程式後以 JUDICIAL3_DEV_DATA_DIRECTORY 指向此資料夾即可開啟。"
        };
    }

    private object RegisterTransferFile(JsonElement root)
    {
        var id = ReadCaseId(root);
        var nameElement = root.GetProperty("fileName");
        if (nameElement.ValueKind != JsonValueKind.String) throw new ArgumentException();
        string? fileName = nameElement.GetString();
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 200) throw new ArgumentException();
        string folder = Path.Combine(dataDirectory, "case_files", id.Value.ToString("D"));
        string candidate = Path.Combine(folder, fileName);
        if (!File.Exists(candidate)) throw new FileNotFoundException("案件資料夾內找不到此檔案；請先將移送書放入資料夾。", candidate);
        var info = new FileInfo(candidate);
        if (info.Length == 0) throw new InvalidDataException("檔案為空，不予登記。");
        string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(candidate))).ToLowerInvariant();
        var version = cases!.AddDocumentVersion(id, DocumentSlot.Transfer, fileName, sha256, info.Length);
        cases!.ActivateDocumentVersion(id, version.Id);
        return new { documentId = version.Id.Value, versionNumber = version.VersionNumber, fileName, sha256, bytes = info.Length };
    }

    private string SecretDirectory => Path.Combine(dataDirectory, "secrets");
    private string AiProvider
    {
        get
        {
            SystemSetting? s;
            try { s = cases!.GetSystemSetting("ai_provider"); }
            catch (KeyNotFoundException) { return "Gemini"; } // 尚未設定（06-02：缺失鍵不得遮蔽為通用錯誤）
            return s?.Value is string v && (v == "Gemini" || v == "NVIDIA") ? v : "Gemini";
        }
    }
    private string AiModel
    {
        get
        {
            SystemSetting? s;
            try { s = cases!.GetSystemSetting("ai_model"); }
            catch (KeyNotFoundException) { return AiProvider == "NVIDIA" ? "meta/llama-3.1-70b-instruct" : "gemini-2.5-flash"; }
            return s?.Value is string m && !string.IsNullOrWhiteSpace(m) ? m : (AiProvider == "NVIDIA" ? "meta/llama-3.1-70b-instruct" : "gemini-2.5-flash");
        }
    }

    private object GetAiSettings() => new
    {
        provider = AiProvider,
        model = AiModel,
        hasKey = new DpapiSecretStore(SecretDirectory).Load("ai-api-key") is not null
    };

    private object SaveAiSettings(JsonElement root)
    {
        var providerElement = root.GetProperty("provider");
        var modelElement = root.GetProperty("model");
        var keyElement = root.GetProperty("apiKey");
        if (providerElement.ValueKind != JsonValueKind.String || modelElement.ValueKind != JsonValueKind.String || keyElement.ValueKind != JsonValueKind.String)
            throw new ArgumentException();
        string? provider = providerElement.GetString();
        string? model = modelElement.GetString();
        string? apiKey = keyElement.GetString();
        if (provider is not ("Gemini" or "NVIDIA")) throw new ArgumentException("provider must be Gemini or NVIDIA.");
        if (string.IsNullOrWhiteSpace(model) || model.Length > 200) throw new ArgumentException();
        cases!.SetSystemSetting("ai_provider", provider);
        cases!.SetSystemSetting("ai_model", model.Trim());
        bool keySaved = false;
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            if (apiKey.Length > 500) throw new ArgumentException();
            new DpapiSecretStore(SecretDirectory).Save("ai-api-key", apiKey.Trim());
            keySaved = true;
        }
        return new { provider, model = model.Trim(), keySaved, hasKey = new DpapiSecretStore(SecretDirectory).Load("ai-api-key") is not null };
    }

    private object ClearAiKey()
    {
        bool removed = new DpapiSecretStore(SecretDirectory).Clear("ai-api-key");
        return new { removed, hasKey = false };
    }

    private async Task<object> TestAiConnectionAsync()
    {
        string provider = AiProvider;
        string model = AiModel;
        string? apiKey = new DpapiSecretStore(SecretDirectory).Load("ai-api-key");
        if (string.IsNullOrEmpty(apiKey)) throw new AiUnavailableException("尚未設定 API Key；請先在 AI 設定儲存 Key。");
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) }; // glm-5.3-flash reasoning 模型實測 30–120 秒（票 03）
        SanitizedPayload payload = new() { Text = "測試連線：虛構資料，無任何真實案件內容。", CaseId = Guid.Empty, Tokens = new Dictionary<string, TokenEntry>() };
        AiResult result = provider == "NVIDIA"
            ? await new NvidiaClient(http, () => apiKey).GenerateAnalysisAsync(model, payload, "回覆 JSON：{\"requiresHumanReview\":true,\"candidates\":[{\"offense\":\"test\",\"status\":\"unknown\",\"basisQuotes\":[\"測試連線\"]}],\"evidenceGaps\":[]}", CancellationToken.None)
            : await new GeminiClient(http, () => apiKey).GenerateAnalysisAsync(model, payload, "回覆 JSON：{\"requiresHumanReview\":true,\"candidates\":[{\"offense\":\"test\",\"status\":\"unknown\",\"basisQuotes\":[\"測試連線\"]}],\"evidenceGaps\":[]}", CancellationToken.None);
        return new { provider, model, ok = true, outputSha256 = result.OutputSha256 };
    }

    private async Task<object> GenerateAnalysisAsync(JsonElement root)
    {
        var id = ReadCaseId(root);
        var revisionElement = root.GetProperty("revision");
        var textElement = root.GetProperty("text");
        if (!revisionElement.TryGetInt64(out long revision) || revision <= 0 || textElement.ValueKind != JsonValueKind.String)
            throw new ArgumentException();
        string? rawText = textElement.GetString();
        if (string.IsNullOrWhiteSpace(rawText) || rawText.Length > 100_000) throw new ArgumentException();

        string provider = AiProvider;
        string model = AiModel;
        string? apiKey = new DpapiSecretStore(SecretDirectory).Load("ai-api-key");
        if (string.IsNullOrEmpty(apiKey)) throw new AiUnavailableException("尚未設定 API Key；請先在 AI 設定儲存 Key。");

        var pseudonymizer = new Pseudonymizer(id.Value);
        var spans = new List<SensitiveSpan>();
        foreach (var participant in cases!.ListParticipants(id))
            MarkParticipantSpans(rawText, participant.Name, participant.Role.ToString(), spans);
        SanitizedPayload payload = pseudonymizer.Sanitize(rawText, spans);

        PolicyDecision decision = PolicyEngine.Decide(null, isSynthetic: true, payload, DateOnly.FromDateTime(DateTimeOffset.Now.Date));
        if (decision is not (PolicyDecision.AllowSynthetic or PolicyDecision.AllowApproved))
            throw new AiUnavailableException("政策不允許出站。");

        // 分析 prompt 取自單一事實來源（Judicial3.Ai/Rules/analysis-prompt.txt），與評測管線共用同一份規則定義。
        string systemPrompt = AnalysisRuleSet.AnalysisSystemPrompt;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(300) }; // reasoning 模型長延遲（票 03：glm-5.3-flash GC-01 實測 54–117 秒）
        AiResult result = provider == "NVIDIA"
            ? await new NvidiaClient(http, () => apiKey).GenerateAnalysisAsync(model, payload, systemPrompt, CancellationToken.None)
            : await new GeminiClient(http, () => apiKey).GenerateAnalysisAsync(model, payload, systemPrompt, CancellationToken.None);

        var restored = pseudonymizer.Restore(result.DraftJson, payload);
        var draft = cases!.AddAnalysisDraft(id, restored, revision);
        return new { draftId = draft.Id, provider, model, inputSha256 = result.InputSha256, outputSha256 = result.OutputSha256, sanitizedPreview = payload.Text.Length <= 200 ? payload.Text : payload.Text[..200] };
    }

    private static void MarkParticipantSpans(string text, string name, string role, List<SensitiveSpan> spans)
    {
        if (string.IsNullOrWhiteSpace(name)) return;
        int index = 0;
        int ordinal = 0;
        while ((index = text.IndexOf(name, index, StringComparison.Ordinal)) >= 0)
        {
            spans.Add(new SensitiveSpan(index, name.Length, $"{role.ToLowerInvariant()}-{ordinal}"));
            index += name.Length;
            ordinal++;
        }
    }

    /// <summary>
    /// AI 問句建議：逐參與者身分產生中立問句草稿（Draft 狀態，須人工審閱）。
    /// 契約：q.targetId 必須是本案參與者；q.basisQuotes 必須逐字出現在輸入；不得預設犯罪成立。
    /// </summary>
    private async Task<object> GenerateQuestionsAsync(JsonElement root)
    {
        var id = ReadCaseId(root);
        var revisionElement = root.GetProperty("revision");
        var textElement = root.GetProperty("text");
        if (!revisionElement.TryGetInt64(out long revision) || revision <= 0 || textElement.ValueKind != JsonValueKind.String)
            throw new ArgumentException();
        string? rawText = textElement.GetString();
        if (string.IsNullOrWhiteSpace(rawText) || rawText.Length > 100_000) throw new ArgumentException();

        var participants = cases!.ListParticipants(id);
        if (participants.Count == 0) throw new InvalidOperationException("案件尚無參與者；請先建立參與者再產生問句。");

        string provider = AiProvider;
        string model = AiModel;
        string? apiKey = new DpapiSecretStore(SecretDirectory).Load("ai-api-key");
        if (string.IsNullOrEmpty(apiKey)) throw new AiUnavailableException("尚未設定 API Key；請先在 AI 設定儲存 Key。");

        var pseudonymizer = new Pseudonymizer(id.Value);
        var spans = new List<SensitiveSpan>();
        foreach (var participant in participants)
            MarkParticipantSpans(rawText, participant.Name, participant.Role.ToString(), spans);
        SanitizedPayload payload = pseudonymizer.Sanitize(rawText, spans);

        PolicyDecision decision = PolicyEngine.Decide(null, isSynthetic: true, payload, DateOnly.FromDateTime(DateTimeOffset.Now.Date));
        if (decision is not (PolicyDecision.AllowSynthetic or PolicyDecision.AllowApproved))
            throw new AiUnavailableException("政策不允許出站。");

        string roleLines = string.Join("\n", participants.Select(p =>
            $"- id: {p.Id.Value}, 身分: {p.Role}, 假名: {pseudonymizer.Sanitize(p.Name, new[] { new SensitiveSpan(0, p.Name.Length, $"{p.Role}-{p.Id.Value.ToString("N")[..4]}" )}).Text}"));
        string systemPrompt = $$$$"""
            你是協助台灣司法警察的詢問問句草稿助手。輸入是已假名化的案件來源文字（人名已替換為 [P-XXX] 記號）。
            本案參與者清單（id 與身分）：
            {{roleLines}}
            為上述【每一位】參與者，依其身分產生 2 至 4 題中立問句草稿：
            - 被害人（Victim）：釐清經歷、資訊來源、行為與損害；不得誘導指認特定人。
            - 涉嫌人（Suspect）：中立查證行程與解釋，不預設犯罪成立，保留反向可能。
            - 證人（Witness）：區分親眼看見、聽到與推測；查證在場與時序。
            - 其他（Other）：僅限事實與證據調查方向，不得生成對特定人之嫌疑問句。
            只根據輸入文字設計問句，不得引入輸入以外的事實、不得捏造案情。
            回覆 JSON：{"requiresHumanReview":true,"questions":[{"targetId":"參與者 id","text":"問句本文","purpose":"釐清事實|矛盾|反證|證據取得 之一","basisQuotes":["必須是輸入文字的逐字片段"]}]}
            basisQuotes 必須逐字複製輸入文字的連續片段（保留括號、標點、引號原樣），不得改寫；每題 1 至 3 個。全部問句合計最多 12 題。
            問句不得含未經證實的前提、暗示或誘導語句；不得在無涉嫌人身分時產生嫌疑問句。
            """;
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(300) }; // reasoning 模型長延遲（票 03：glm-5.3-flash GC-01 實測 54–117 秒）
        AiResult result = provider == "NVIDIA"
            ? await new NvidiaClient(http, () => apiKey).GenerateQuestionsAsync(model, payload, systemPrompt, CancellationToken.None)
            : await new GeminiClient(http, () => apiKey).GenerateQuestionsAsync(model, payload, systemPrompt, CancellationToken.None);

        string restored = pseudonymizer.Restore(result.DraftJson, payload);
        var participantIds = participants.Select(p => p.Id.Value.ToString("D")).ToHashSet(StringComparer.Ordinal);
        var (questions, contractErrors) = ParseQuestionDraft(restored, rawText, participantIds);
        if (contractErrors.Count > 0)
            throw new AiResponseInvalidException("問句輸出未通過契約驗證：" + string.Join("; ", contractErrors));

        var source = cases!.ReadSources(id).Where(s => s.Revision == revision).ToArray();
        var saved = new List<object>();
        foreach (var q in questions)
        {
            var target = new ParticipantId(Guid.ParseExact(q.TargetId, "D"));
            IReadOnlyList<SourceReference> refs = source.Length > 0
                ? new[] { new SourceReference(source[0].Id, revision, 0, Math.Min(source[0].Text.Length, 10_000)) }
                : Array.Empty<SourceReference>();
            var record = cases!.AddQuestion(id, target, q.Text, q.Purpose, refs);
            saved.Add(new { id = record.Id.Value, targetId = q.TargetId, text = q.Text, purpose = q.Purpose });
        }
        return new { count = saved.Count, provider, model, inputSha256 = result.InputSha256, outputSha256 = result.OutputSha256, questions = saved };
    }

    private sealed record QuestionDraft(string TargetId, string Text, string Purpose);

    private static (List<QuestionDraft>, List<string>) ParseQuestionDraft(string draftJson, string sanitizedInput, HashSet<string> validParticipantIds)
    {
        var errors = new List<string>();
        var questions = new List<QuestionDraft>();
        JsonDocument document;
        try { document = JsonDocument.Parse(draftJson); }
        catch (JsonException ex) { return (questions, new List<string> { "not valid JSON: " + ex.Message }); }
        using (document)
        {
            var rootEl = document.RootElement;
            if (rootEl.ValueKind != JsonValueKind.Object || !rootEl.TryGetProperty("requiresHumanReview", out var review) || review.ValueKind != JsonValueKind.True)
            { errors.Add("requiresHumanReview must be true."); return (questions, errors); }
            if (!rootEl.TryGetProperty("questions", out var qs) || qs.ValueKind != JsonValueKind.Array)
            { errors.Add("questions must be an array."); return (questions, errors); }
            if (qs.GetArrayLength() < 1 || qs.GetArrayLength() > 12) { errors.Add("questions must contain 1 to 12 entries."); return (questions, errors); }
            foreach (var q in qs.EnumerateArray())
            {
                if (!q.TryGetProperty("targetId", out var targetEl) || targetEl.ValueKind != JsonValueKind.String ||
                    !Guid.TryParse(targetEl.GetString(), out var targetGuid) || targetGuid == Guid.Empty)
                { errors.Add("question missing valid targetId."); continue; }
                string targetId = targetGuid.ToString("D");
                if (!validParticipantIds.Contains(targetId)) { errors.Add($"targetId {targetId[..8]}… is not a participant of this case."); continue; }
                if (!q.TryGetProperty("text", out var textEl) || textEl.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(textEl.GetString()))
                { errors.Add("question missing text."); continue; }
                string text = textEl.GetString()!.Trim();
                if (text.Length > 500) { errors.Add("question text exceeds 500 chars."); continue; }
                string purpose = q.TryGetProperty("purpose", out var purposeEl) && purposeEl.ValueKind == JsonValueKind.String ? purposeEl.GetString()! : "釐清事實";
                if (purpose is not ("釐清事實" or "矛盾" or "反證" or "證據取得")) { errors.Add($"invalid purpose: {purpose}"); continue; }
                if (!q.TryGetProperty("basisQuotes", out var quotesEl) || quotesEl.ValueKind != JsonValueKind.Array)
                { errors.Add("basisQuotes must be an array."); continue; }
                foreach (var quote in quotesEl.EnumerateArray())
                {
                    if (quote.ValueKind != JsonValueKind.String || quote.GetString() is not { Length: > 0 } value)
                    { errors.Add("basisQuote must be a non-empty string."); continue; }
                    if (!sanitizedInput.Contains(value, StringComparison.Ordinal))
                        errors.Add($"basisQuote is not a verbatim substring of the input: \"{value[..Math.Min(value.Length, 30)]}…\"");
                }
                questions.Add(new QuestionDraft(targetId, text, purpose));
            }
        }
        return (questions, errors);
    }
}
